#!/usr/bin/env bash
# Tests a container image of the host the way production runs it: read-only, without privileges,
# with the migrations applied by a separate container. Needs Docker.
#
#   scripts/test-image.sh askesis
set -euo pipefail

image=${1:?Usage: scripts/test-image.sh <image>}
name="askesis-image-test-$$"
connection="Host=$name-postgres;Database=askesis;Username=askesis"
locked=(--read-only --tmpfs /tmp --cap-drop ALL --security-opt no-new-privileges --network "$name")

clean_up() {
  status=$?
  if [ "$status" -ne 0 ]; then
    docker logs "$name-host" >&2 2>/dev/null || true
    echo "test-image: FAILED" >&2
  fi
  docker rm --force --volumes "$name-host" "$name-postgres" >/dev/null 2>&1 || true
  docker network rm "$name" >/dev/null 2>&1 || true
}
trap clean_up EXIT

fail() {
  echo "$1" >&2
  exit 1
}

# Starts the host with the given settings and waits until it is healthy.
start_host() {
  docker rm --force "$name-host" >/dev/null 2>&1 || true
  docker run --detach --name "$name-host" "${locked[@]}" --publish 127.0.0.1::8080 \
    --env "ConnectionStrings__Askesis=$connection" "$@" "$image" >/dev/null
  url="http://$(docker port "$name-host" 8080/tcp)"
  for _ in $(seq 30); do
    [ "$(status_of /health)" = 200 ] && return
    sleep 1
  done
  fail "The host did not become healthy."
}

# Runs a container that must exit by itself, with an error and the given message.
expect_failure() {
  local message=$1 attempt
  shift
  docker rm --force "$name-host" >/dev/null 2>&1 || true
  docker run --detach --name "$name-host" "${locked[@]}" "$@" >/dev/null
  for attempt in $(seq 15); do
    [ "$(docker inspect --format '{{.State.Running}}' "$name-host")" = false ] && break
    [ "$attempt" -lt 15 ] || fail "The container did not exit."
    sleep 1
  done
  [ "$(docker inspect --format '{{.State.ExitCode}}' "$name-host")" != 0 ] || fail "The container exited without an error."
  [[ "$(docker logs "$name-host" 2>&1)" == *"$message"* ]] || fail "The container failed for another reason."
}

status_of() {
  curl --silent --output /dev/null --max-time 5 --write-out '%{http_code}' "$url$1" || true
}

expect() {
  local status
  status=$(status_of "$1")
  [ "$status" = "$2" ] || fail "GET $1 answered $status instead of $2."
}

echo "==> The image does not run as root"
user=$(docker image inspect --format '{{.Config.User}}' "$image")
case "$user" in "" | 0 | 0:* | root | root:*) fail "The image runs as '${user:-root}'." ;; esac

docker network create "$name" >/dev/null
docker run --detach --name "$name-postgres" --network "$name" --env POSTGRES_DB=askesis \
  --env POSTGRES_USER=askesis --env POSTGRES_HOST_AUTH_METHOD=trust postgres:18-alpine >/dev/null
for attempt in $(seq 30); do
  # Over TCP: the temporary server of the first start listens only on the socket.
  docker exec "$name-postgres" pg_isready --quiet --host 127.0.0.1 --username askesis && break
  [ "$attempt" -lt 30 ] || fail "PostgreSQL did not start."
  sleep 1
done

echo "==> The migrations run, and running them again changes nothing"
for _ in 1 2; do
  docker run --rm "${locked[@]}" --env "ConnectionStrings__Askesis=$connection" "$image" migrate
done

echo "==> A migration that cannot run fails, so the new version does not start"
expect_failure "Failed to connect" --env "ConnectionStrings__Askesis=Host=127.0.0.1;Username=askesis" "$image" migrate

echo "==> Production refuses to start without Pocket ID"
expect_failure "Set Access:Issuer" --env "ConnectionStrings__Askesis=$connection" --env Access__Disabled=true "$image"

echo "==> Production is healthy and rejects a request without a token"
start_host --env Access__Issuer=https://id.askesis.test --env Access__Audience=askesis-tests \
  --env Access__UserId=01900000-0000-7000-8000-000000000001
expect /api/checkins/2026-01-01 401

echo "==> The host reads the migrated database"
start_host --env ASPNETCORE_ENVIRONMENT=Development --env Access__Disabled=true
expect /api/checkins/2026-01-01 404

echo "test-image: PASSED"
