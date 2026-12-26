#!/usr/bin/env bash
# Verifies the iOS app. Agents and developers run this same script.
#
#   scripts/verify-ios.sh
set -euo pipefail

usage() {
  echo "Usage: scripts/verify-ios.sh" >&2
  exit 2
}

[ "$#" -eq 0 ] || usage

# Resolve the repository from this script, so the checks run from any folder.
cd "$(dirname "$0")/.."

step=""
trap 'status=$?; [ "$status" -eq 0 ] || echo "verify-ios: FAILED at: ${step:-setup}" >&2' EXIT

run() {
  step=$1
  shift
  printf '\n==> %s\n' "$step"
  "$@"
}

require_xcode_27() {
  if [ "$(uname -s)" != "Darwin" ]; then
    echo "verify-ios: this script needs macOS and Xcode 27." >&2
    return 1
  fi
  if ! command -v xcodebuild >/dev/null 2>&1; then
    echo "verify-ios: Xcode 27 is required, and xcodebuild was not found." >&2
    return 1
  fi
  local version major
  version=$(xcodebuild -version 2>/dev/null | awk 'NR==1 { print $2 }')
  major=${version%%.*}
  if [ -z "$version" ] || [ "$major" -lt 27 ]; then
    echo "verify-ios: Xcode 27 is required (found ${version:-none})." >&2
    return 1
  fi
}

lint() {
  if xcrun swift-format lint --strict --recursive \
    src/ios/Askesis src/ios/AskesisTests src/ios/AskesisUITests; then
    return
  fi
  cat >&2 <<'HINT'

Fix the formatting with:
  xcrun swift-format format --in-place --recursive src/ios/Askesis src/ios/AskesisTests src/ios/AskesisUITests
HINT
  return 1
}

test_app() {
  xcodebuild test \
    -project src/ios/Askesis.xcodeproj \
    -scheme Askesis \
    -destination 'platform=iOS Simulator,name=iPhone 18 Pro,OS=27.0' \
    -derivedDataPath src/ios/build \
    -onlyUsePackageVersionsFromResolvedFile \
    -collect-test-diagnostics never
}

run "Xcode 27" require_xcode_27
run "Formatting (fix with: xcrun swift-format format --in-place --recursive src/ios/Askesis src/ios/AskesisTests src/ios/AskesisUITests)" lint
run "API client matches src/openapi.json" scripts/generate-swift-client.sh --check
run "Build and tests" test_app

printf '\nverify-ios: PASSED\n'
