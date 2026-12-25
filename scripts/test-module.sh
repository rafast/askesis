#!/usr/bin/env bash
# Runs the tests of one project, for a quick answer while you work. scripts/verify.sh is still what finishes a change.
#
#   scripts/test-module.sh Prosoche
#   scripts/test-module.sh Prosoche --filter-not-trait Category=Integration   only what needs no Docker
#   scripts/test-module.sh Prosoche --filter-class '*CheckInApiTests'         one class
set -euo pipefail

# The SDK reads global.json, which also selects the test runner, from the working directory up.
cd "$(dirname "$0")/../src/backend"

projects=()
for folder in tests/Askesis.*.Tests; do
  project=${folder#tests/Askesis.}
  projects+=("${project%.Tests}")
done

fail() {
  {
    echo "$1"
    echo "Usage: scripts/test-module.sh <Module> [options of the test runner]"
    echo "With tests: ${projects[*]}"
  } >&2
  exit 2
}

[ "$#" -ge 1 ] || fail "Give the module to test."
module=$1
shift
[[ " ${projects[*]} " == *" $module "* ]] || fail "'$module' has no tests project."

dotnet test --project "tests/Askesis.$module.Tests" "$@"
