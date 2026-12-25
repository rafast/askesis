#!/usr/bin/env bash
# Tests the Kubernetes manifests in a throwaway k3s, with an image built before. Needs Docker and kubectl.
# It does not use your kubeconfig. Argo CD is not here, so the script applies its waves by hand.
#
#   scripts/test-manifests.sh askesis
set -euo pipefail
cd "$(dirname "$0")/.."

image=${1:?Usage: scripts/test-manifests.sh <image>}
k3s_image=rancher/k3s:v1.37.4-k3s1 # keep in step with the production cluster
name="askesis-manifests-test-$$"
work=$(mktemp -d)
k() { kubectl --kubeconfig "$work/kubeconfig" --namespace askesis "$@"; }

clean_up() {
  status=$?
  if [ "$status" -ne 0 ]; then
    if [ -s "$work/kubeconfig" ]; then
      {
        k get all,pvc -o wide
        k get events --sort-by=.lastTimestamp | tail -15
        for component in postgres migrations host; do
          k logs --selector "app.kubernetes.io/component=$component" --tail=15 --prefix
        done
      } >&2 || true
    fi
    echo "test-manifests: FAILED" >&2
  fi
  docker rm --force --volumes "$name" >/dev/null 2>&1 || true
  docker image rm "$name:test" >/dev/null 2>&1 || true
  rm -rf "$work"
}
trap clean_up EXIT

fail() {
  echo "$1" >&2
  exit 1
}

# Repeats a command until it works, for up to a minute.
wait_for() {
  for _ in $(seq 60); do
    "$@" >/dev/null 2>&1 && return
    sleep 1
  done
  fail "It did not happen in 60 seconds: $*"
}

echo "==> A cluster with the image"
docker tag "$image" "$name:test"
docker save --output "$work/image.tar" "$name:test" &
docker run --detach --name "$name" --privileged --tmpfs /run --tmpfs /var/run --publish 127.0.0.1::6443 \
  "$k3s_image" server --disable=traefik,servicelb,metrics-server >/dev/null
wait_for docker exec "$name" kubectl get --raw /readyz
port=$(docker port "$name" 6443/tcp | sed 's/.*://')
docker exec "$name" cat /etc/rancher/k3s/k3s.yaml | sed "s/127.0.0.1:6443/127.0.0.1:$port/" > "$work/kubeconfig"
wait
docker exec --interactive "$name" ctr --namespace k8s.io images import - < "$work/image.tar" >/dev/null

# The namespace refuses any pod that asks for more than the "restricted" profile allows.
kubectl --kubeconfig "$work/kubeconfig" create namespace askesis >/dev/null
k label namespace askesis pod-security.kubernetes.io/enforce=restricted >/dev/null
k create secret generic askesis-database --from-literal=postgres-password=admin \
  --from-literal=migrator-password=migrator --from-literal=host-password=host >/dev/null
k create configmap askesis-access --from-literal=Access__Audience=askesis-tests \
  --from-literal=Access__Issuer=https://id.askesis.test \
  --from-literal=Access__UserId=01900000-0000-7000-8000-000000000001 >/dev/null

kubectl kustomize infra/k8s | sed "s|image: ghcr.io/rafast/askesis:.*|image: docker.io/library/$name:test|" > "$work/manifests.yaml"
# One wave of Argo CD: the resources without the annotation are in wave 0.
wave() {
  awk -v wave="$1" 'BEGIN { RS = "---\n"; ORS = "---\n" }
    { of = 0; if (match($0, /sync-wave: "[0-9]+"/)) of = substr($0, RSTART + 12, RLENGTH - 13) }
    of == wave' "$work/manifests.yaml"
}

echo "==> The database starts, the migrations run and then the host is ready"
wave 0 | k apply --filename - >/dev/null
k rollout status statefulset/postgres --timeout=120s
wave 1 | k apply --filename - >/dev/null
k wait job/migrations --for=condition=Complete --timeout=60s
wave 2 | k apply --filename - >/dev/null
k rollout status deployment/askesis --timeout=60s

# A client with the labels of the migrations, so the network policy lets it through.
k apply --filename - >/dev/null <<POD
apiVersion: v1
kind: Pod
metadata:
  name: client
  labels: { app.kubernetes.io/name: askesis, app.kubernetes.io/component: migrations }
spec:
  terminationGracePeriodSeconds: 0
  securityContext: { runAsNonRoot: true, runAsUser: 70, seccompProfile: { type: RuntimeDefault } }
  containers:
    - name: client
      image: $(awk '/image: postgres:/ { print $2 }' "$work/manifests.yaml")
      command: [sleep, infinity]
      securityContext: { allowPrivilegeEscalation: false, capabilities: { drop: [ALL] } }
POD
k wait pod/client --for=condition=Ready --timeout=60s >/dev/null

# Runs SQL as one of the two roles.
sql() {
  k exec client -- env "PGPASSWORD=$1" PGCONNECT_TIMEOUT=3 psql --host=postgres --username="askesis_$1" \
    --dbname=askesis --no-align --tuples-only --set=ON_ERROR_STOP=1 --command="$2" 2>&1
}
reaches_database() { k exec client -- pg_isready --host=postgres --timeout=2; }
answers() {
  status=$(k exec client -- wget --timeout=5 --server-response --output-document=/dev/null "http://askesis$1" 2>&1 |
    awk '$1 ~ /^HTTP/ { print $2; exit }') || true
  [ "$status" = "$2" ]
}
expect_status() { answers "$1" "$2" || fail "GET $1 answered '$status' instead of $2."; }
wait_for reaches_database

echo "==> The host rejects a request without a token"
expect_status /health 200
expect_status /api/checkins/2026-01-01 401

echo "==> The host's role reads and writes every table, and changes none"
tables="from pg_tables where schemaname not in ('pg_catalog', 'information_schema')"
[ "$(sql host "select count(*) > 0 $tables")" = t ] || fail "The host's role sees no table."
missing=$(sql host "select format('%I.%I', schemaname, tablename) $tables and not (
  has_schema_privilege(schemaname, 'usage')
  and has_table_privilege(format('%I.%I', schemaname, tablename), 'select')
  and has_table_privilege(format('%I.%I', schemaname, tablename), 'insert')
  and has_table_privilege(format('%I.%I', schemaname, tablename), 'update')
  and has_table_privilege(format('%I.%I', schemaname, tablename), 'delete'))")
[ -z "$missing" ] || fail "The host's role cannot read and write: $missing"
expect_denied() {
  local output
  if output=$(sql host "$1"); then fail "The host's role was allowed to run: $1"; fi
  [[ "$output" == *"permission denied"* || "$output" == *"must be owner"* ]] || fail "Failed for another reason: $output"
}
expect_denied "create schema test"
expect_denied "create table prosoche.test (id int)"
expect_denied "create table public.test (id int)"
expect_denied "alter table prosoche.check_ins add column test int"
expect_denied "drop table prosoche.check_ins"
expect_denied "truncate prosoche.check_ins"

echo "==> Only the host and the migrations reach the database"
k label pod client app.kubernetes.io/component- >/dev/null
is_refused() { ! reaches_database; }
wait_for is_refused
for _ in 1 2 3; do
  is_refused >/dev/null 2>&1 || fail "A stranger reached the database."
done
k label pod client app.kubernetes.io/component=migrations >/dev/null
wait_for reaches_database

echo "==> The data survives a new PostgreSQL pod, and the host finds it again"
sql migrator "create table public.kept as select 42 as value" >/dev/null
k delete pod postgres-0 >/dev/null
k rollout status statefulset/postgres --timeout=60s
wait_for reaches_database
kept=$(sql migrator "select value from public.kept") || true
[ "$kept" = 42 ] || fail "The data was lost: $kept"
# Without the token check, the answer depends on the database: 404 means it looked for the check-in.
k set env deployment/askesis ASPNETCORE_ENVIRONMENT=Development Access__Disabled=true Database__MigrateOnStartup=false >/dev/null
k rollout status deployment/askesis --timeout=60s
wait_for answers /api/checkins/2026-01-01 404

echo "test-manifests: PASSED"
