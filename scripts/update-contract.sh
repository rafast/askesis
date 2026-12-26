#!/usr/bin/env bash
# Writes src/openapi.json from the API, then regenerates the Swift client.
#
#   scripts/update-contract.sh
set -euo pipefail

usage() {
  echo "Usage: scripts/update-contract.sh" >&2
  exit 2
}

[ "$#" -eq 0 ] || usage

# Resolve the repository from this script, so the update runs from any folder.
cd "$(dirname "$0")/.."

ASKESIS_UPDATE_CONTRACT="$PWD/src/openapi.json" \
  scripts/test-module.sh Host --filter-class '*ContractTests'
scripts/generate-swift-client.sh
