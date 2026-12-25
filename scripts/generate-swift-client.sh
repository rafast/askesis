#!/usr/bin/env bash
# Generates the Swift API client from src/openapi.json.
#
#   scripts/generate-swift-client.sh
#   scripts/generate-swift-client.sh --check   fails when the committed client differs
set -euo pipefail

usage() {
  echo "Usage: scripts/generate-swift-client.sh [--check]" >&2
  exit 2
}

check=false
case "${1:-}" in
  "") ;;
  --check) check=true ;;
  *) usage ;;
esac
[ "$#" -le 1 ] || usage

# Resolve the repository from this script, so the generator runs from any folder.
cd "$(dirname "$0")/.."

generator=src/ios/OpenAPIGenerator
output=src/ios/Askesis/API/Generated
mismatch="The Swift client does not match src/openapi.json. Run scripts/update-contract.sh and commit what it changes."

swift build \
  --package-path "$generator" \
  -c debug \
  --only-use-versions-from-resolved-file \
  --product swift-openapi-generator

tmpdir=$(mktemp -d)
trap 'rm -rf "$tmpdir"' EXIT

"$generator/.build/debug/swift-openapi-generator" generate \
  --config "$generator/openapi-generator-config.yaml" \
  --output-directory "$tmpdir" \
  src/openapi.json

if $check; then
  if [ ! -d "$output" ] || ! diff -rq "$tmpdir" "$output" >/dev/null; then
    echo "$mismatch" >&2
    exit 1
  fi
  exit 0
fi

# Replace Generated only after generation succeeds, so a failure never leaves the app without its client.
replacement=$(mktemp -d)
cp "$tmpdir"/*.swift "$replacement"/
rm -rf "$output"
mkdir -p "$(dirname "$output")"
mv "$replacement" "$output"
