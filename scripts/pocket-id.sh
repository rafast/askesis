#!/usr/bin/env bash
# Starts the local Pocket ID used in development, configures it, and can print a token or a sign-in link.
# ACCESS_TOKEN_MINUTES sets the duration of the access token, 60 when it is absent.
#
#   scripts/pocket-id.sh
#   scripts/pocket-id.sh token [user]
#   scripts/pocket-id.sh link [user]
#   scripts/pocket-id.sh stop
set -euo pipefail

cd "$(dirname "$0")/.."

issuer=http://localhost:1411
admin_key=local-development-only
client_id=askesis-ios
audience=https://api.askesis.test
redirect_uri=askesis://sign-in
access_token_minutes=${ACCESS_TOKEN_MINUTES:-60}
tester_id=01900000-0000-7000-8000-000000000001
other_id=01900000-0000-7000-8000-000000000002

usage() {
  cat >&2 <<'EOF'
Usage:
  scripts/pocket-id.sh
  scripts/pocket-id.sh token [user]
  scripts/pocket-id.sh link [user]
  scripts/pocket-id.sh stop
EOF
  exit 2
}

fail() {
  echo "$1" >&2
  exit 1
}

compose() {
  docker compose --profile pocket-id "$@"
}

require_tools() {
  command -v curl >/dev/null 2>&1 || fail "curl is required."
  command -v jq >/dev/null 2>&1 || fail "jq is required."
  command -v openssl >/dev/null 2>&1 || fail "openssl is required."
  command -v docker >/dev/null 2>&1 || fail "docker is required."
}

tmpdir=""
cleanup() {
  if [ -n "$tmpdir" ] && [ -d "$tmpdir" ]; then
    rm -rf "$tmpdir"
  fi
}
trap cleanup EXIT

make_tmpdir() {
  tmpdir=$(mktemp -d "${TMPDIR:-/tmp}/askesis-pocket-id.XXXXXX")
}

require_running() {
  if ! compose exec -T pocket-id /app/pocket-id healthcheck >/dev/null 2>"$tmpdir/health.err"; then
    fail "Pocket ID is not running. Start it with scripts/pocket-id.sh."
  fi
}

# Writes the response body to $tmpdir/response and prints the HTTP status.
# A connection failure is reported here, so the caller never continues in silence.
request() {
  local method=$1
  local path=$2
  shift 2
  local status
  if ! status=$(curl -sS -o "$tmpdir/response" -w '%{http_code}' -X "$method" \
    -H "X-API-Key: $admin_key" \
    -H "Content-Type: application/json" \
    "$@" \
    "$issuer$path"); then
    fail "Pocket ID did not answer at $issuer."
  fi
  printf '%s' "$status"
}

expect_status() {
  local status=$1
  local expected=$2
  local message=$3
  if [ "$status" != "$expected" ]; then
    fail "$message (HTTP $status)."
  fi
}

upsert_user() {
  local id=$1
  local username=$2
  local first=$3
  local last=$4
  local email=$5
  local body
  if ! body=$(jq -n \
    --arg id "$id" \
    --arg username "$username" \
    --arg firstName "$first" \
    --arg lastName "$last" \
    --arg email "$email" \
    '{id:$id,username:$username,firstName:$firstName,lastName:$lastName,email:$email,emailVerified:true,isAdmin:false}'); then
    fail "Could not build the request for user $username."
  fi
  local status
  status=$(request PUT "/api/admin/users/$id" --data "$body") || exit 1
  if [ "$status" = 404 ]; then
    status=$(request POST /api/admin/users --data "$body") || exit 1
    expect_status "$status" 201 "Could not create user $username"
  else
    expect_status "$status" 200 "Could not update user $username"
  fi
}

upsert_client() {
  local body
  if ! body=$(jq -n \
    --arg id "$client_id" \
    --arg redirect "$redirect_uri" \
    --argjson accessTokenMinutes "$access_token_minutes" \
    '{
      id:$id,
      name:"Askesis",
      isPublic:true,
      pkceEnabled:true,
      skipConsent:true,
      deviceCodeEnabled:false,
      accessTokenDurationMinutes:$accessTokenMinutes,
      callbackURLs:[$redirect],
      logoutCallbackURLs:["askesis://signed-out"]
    }'); then
    fail "Could not build the request for client $client_id."
  fi
  local status
  status=$(request PUT "/api/admin/clients/$client_id" --data "$body") || exit 1
  if [ "$status" = 404 ]; then
    status=$(request POST /api/admin/clients --data "$body") || exit 1
    expect_status "$status" 201 "Could not create client $client_id"
  else
    expect_status "$status" 200 "Could not update client $client_id"
  fi
}

ensure_api() {
  local status
  status=$(request GET "/api/admin/apis?pagination%5Blimit%5D=100") || exit 1
  expect_status "$status" 200 "Could not list Pocket ID APIs"
  local api_id
  if ! api_id=$(jq -r --arg resource "$audience" '
    [.data[]? | select(.resource == $resource) | .id] | first // empty
  ' "$tmpdir/response"); then
    fail "Could not read the list of Pocket ID APIs."
  fi
  if [ -z "$api_id" ]; then
    local body
    if ! body=$(jq -n --arg name "Askesis API" --arg resource "$audience" '{name:$name,resource:$resource}'); then
      fail "Could not build the Askesis API request."
    fi
    status=$(request POST /api/admin/apis --data "$body") || exit 1
    expect_status "$status" 201 "Could not create the Askesis API"
    if ! api_id=$(jq -r '.id // empty' "$tmpdir/response"); then
      fail "Could not read the Askesis API id."
    fi
    if [ -z "$api_id" ]; then
      fail "Pocket ID created the Askesis API without an id."
    fi
  fi
  local access
  if ! access=$(jq -n '{userDelegatedAccess:true,clientAccess:false}'); then
    fail "Could not build the API access request."
  fi
  status=$(request PUT "/api/admin/apis/$api_id/clients/$client_id" --data "$access") || exit 1
  expect_status "$status" 200 "Could not give $client_id access to the Askesis API"
}

configure() {
  upsert_user "$tester_id" tester Test User tester@askesis.test
  upsert_user "$other_id" other Other User other@askesis.test
  upsert_client
  ensure_api
}

start() {
  require_tools
  make_tmpdir
  if ! compose up --detach --wait pocket-id; then
    fail "Pocket ID did not start. After a crash it can refuse to start for up to 90 seconds, because the last run still looks alive. Wait and try again."
  fi
  configure
  cat <<EOF
Pocket ID is at $issuer
Next:
  scripts/pocket-id.sh token
  scripts/pocket-id.sh link
  Access__Disabled=false scripts/run-host.sh
EOF
}

stop() {
  require_tools
  if ! compose stop pocket-id; then
    fail "Could not stop Pocket ID."
  fi
}

# The CLI prints a sentence and then the URL. The last path segment is the code.
one_time_link() {
  local user=$1
  local output
  if ! output=$(compose exec -T pocket-id /app/pocket-id one-time-access-token "$user" 2>"$tmpdir/token.err"); then
    fail "User $user does not exist, or Pocket ID could not create a sign-in link."
  fi
  local link=""
  local line
  while IFS= read -r line || [ -n "$line" ]; do
    case $line in
      *"$issuer"/*) link=${line##* } ;;
    esac
  done <<EOF
$output
EOF
  if [ -z "$link" ]; then
    fail "Pocket ID did not print a sign-in link for $user."
  fi
  printf '%s' "$link"
}

print_link() {
  local user=$1
  require_tools
  make_tmpdir
  require_running
  local link
  link=$(one_time_link "$user") || exit 1
  printf '%s\n' "$link"
}

base64url() {
  local value=$1
  value=${value//+/-}
  value=${value//\//_}
  value=${value//=/}
  printf '%s' "$value"
}

query_value() {
  local query=$1
  local name=$2
  local rest=$query
  local pair
  while [ -n "$rest" ]; do
    pair=${rest%%&*}
    case $pair in
      "$name"=*)
        printf '%s' "${pair#*=}"
        return 0
        ;;
    esac
    if [ "$rest" = "$pair" ]; then
      rest=""
    else
      rest=${rest#*&}
    fi
  done
  return 1
}

print_token() {
  local user=$1
  require_tools
  make_tmpdir
  require_running

  local link code
  link=$(one_time_link "$user") || exit 1
  code=${link##*/}
  if [ -z "$code" ] || [ "$code" = "$link" ]; then
    fail "The sign-in link for $user has no code."
  fi

  local status
  if ! status=$(curl -sS -o "$tmpdir/session.json" -w '%{http_code}' \
    -c "$tmpdir/cookies" -b "$tmpdir/cookies" \
    -H "Content-Type: application/json" \
    --data "$(jq -n --arg token "$code" '{token:$token}')" \
    "$issuer/api/one-time-access-token"); then
    fail "Pocket ID did not answer at $issuer."
  fi
  expect_status "$status" 200 "Could not exchange the sign-in code for a session"

  local verifier challenge state nonce encoded
  if ! verifier=$(openssl rand -hex 32); then
    fail "Could not build the PKCE verifier."
  fi
  printf '%s' "$verifier" > "$tmpdir/verifier"
  if ! openssl dgst -sha256 -binary "$tmpdir/verifier" > "$tmpdir/digest"; then
    fail "Could not build the PKCE challenge."
  fi
  if ! encoded=$(openssl base64 -A < "$tmpdir/digest"); then
    fail "Could not encode the PKCE challenge."
  fi
  challenge=$(base64url "$encoded")
  if ! state=$(openssl rand -hex 16); then
    fail "Could not build the authorization state."
  fi
  if ! nonce=$(openssl rand -hex 16); then
    fail "Could not build the authorization nonce."
  fi

  if ! status=$(curl -sS -o "$tmpdir/authorize.body" -D "$tmpdir/authorize.headers" -w '%{http_code}' \
    -b "$tmpdir/cookies" \
    --get \
    --data-urlencode "client_id=$client_id" \
    --data-urlencode "redirect_uri=$redirect_uri" \
    --data-urlencode "response_type=code" \
    --data-urlencode "scope=openid profile email offline_access" \
    --data-urlencode "resource=$audience" \
    --data-urlencode "state=$state" \
    --data-urlencode "nonce=$nonce" \
    --data-urlencode "code_challenge=$challenge" \
    --data-urlencode "code_challenge_method=S256" \
    "$issuer/authorize"); then
    fail "Pocket ID did not answer the authorization request."
  fi

  local location=""
  local header
  while IFS= read -r header || [ -n "$header" ]; do
    header=${header%$'\r'}
    case $header in
      [Ll]ocation:*) location=${header#*:} ;;
    esac
  done < "$tmpdir/authorize.headers"
  location=${location# }
  if [ -z "$location" ]; then
    fail "Pocket ID did not redirect the authorization request (HTTP $status)."
  fi

  local query=${location#*\?}
  local auth_code
  if ! auth_code=$(query_value "$query" code); then
    fail "The authorization redirect has no code."
  fi
  if [ -z "$auth_code" ]; then
    fail "The authorization redirect has no code."
  fi

  if ! status=$(curl -sS -o "$tmpdir/token.json" -w '%{http_code}' \
    -X POST \
    -H "Content-Type: application/x-www-form-urlencoded" \
    --data-urlencode "grant_type=authorization_code" \
    --data-urlencode "code=$auth_code" \
    --data-urlencode "redirect_uri=$redirect_uri" \
    --data-urlencode "client_id=$client_id" \
    --data-urlencode "code_verifier=$verifier" \
    "$issuer/api/oidc/token"); then
    fail "Pocket ID did not answer the token request."
  fi
  expect_status "$status" 200 "Could not exchange the authorization code for a token"

  local access_token
  if ! access_token=$(jq -r '.access_token // empty' "$tmpdir/token.json"); then
    fail "Could not read the access token from Pocket ID."
  fi
  if [ -z "$access_token" ]; then
    fail "Pocket ID did not return an access token."
  fi
  printf '%s\n' "$access_token"
}

case ${1:-} in
  "")
    [ "$#" -eq 0 ] || usage
    start
    ;;
  token)
    [ "$#" -le 2 ] || usage
    print_token "${2:-tester}"
    ;;
  link)
    [ "$#" -le 2 ] || usage
    print_link "${2:-tester}"
    ;;
  stop)
    [ "$#" -eq 1 ] || usage
    stop
    ;;
  *)
    usage
    ;;
esac
