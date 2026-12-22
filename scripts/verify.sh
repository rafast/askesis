#!/usr/bin/env bash
# Verifies the repository. Agents, developers and CI run this same script (ADR-0017).
#
#   scripts/verify.sh --fast   build, formatting, architecture and unit tests; needs no Docker
#   scripts/verify.sh          everything: also the integration tests, which need Docker
set -euo pipefail

usage() {
  echo "Usage: scripts/verify.sh [--fast]" >&2
  exit 2
}

mode=full
case "${1:-}" in
  "") ;;
  --fast) mode=fast ;;
  *) usage ;;
esac
[ "$#" -le 1 ] || usage

# The SDK reads global.json, which also selects the test runner, from the working directory up.
cd "$(dirname "$0")/.."
solution=src/backend/Askesis.slnx

step=""
trap 'status=$?; [ "$status" -eq 0 ] || echo "verify ($mode): FAILED at: ${step:-setup}" >&2' EXIT

run() {
  step=$1
  shift
  printf '\n==> %s\n' "$step"
  "$@"
}

# A module reference that closes a cycle breaks the restore, before the architecture tests can explain it.
restore() {
  local output
  if output=$(dotnet restore "$solution" 2>&1); then
    printf '%s\n' "$output"
    return
  fi
  printf '%s\n' "$output"
  if [[ $output == *"circular dependency"* ]]; then
    cat >&2 <<'HINT'

A project reference creates a cycle. Dependencies flow HealthData and Prosoche -> Readiness -> Daimon,
and the SharedKernel uses no module. To fix it, remove the project reference that goes against this flow:
  - to react to something that happens in another module, handle a domain event it publishes;
  - to use its data, move the code to a module allowed to depend on both.
The rule itself changes only through a new ADR (ADR-0013).
HINT
  fi
  return 1
}

run "Restore" restore
run "Build with zero warnings" dotnet build "$solution" --configuration Release --no-restore
run "Formatting (fix with: dotnet format $solution)" dotnet format "$solution" --no-restore --verify-no-changes

tests=(dotnet test --solution "$solution" --configuration Release --no-build)
if [ "$mode" = fast ]; then
  run "Architecture and unit tests" "${tests[@]}" --filter-not-trait Category=Integration
else
  run "Architecture, unit and integration tests" "${tests[@]}"
fi

printf '\nverify (%s): PASSED\n' "$mode"
