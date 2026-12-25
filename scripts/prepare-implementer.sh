#!/usr/bin/env bash
# Gives this folder the implementer's database instead of the developer's one, which holds real health data (ADR-0028).
# Run it once in the implementer's clone. Orca also runs it in every new worktree (orca.yaml).
#
#   scripts/prepare-implementer.sh
set -euo pipefail

cd "$(dirname "$0")/.."

settings='COMPOSE_PROJECT_NAME=askesis-implementer
ASKESIS_DATABASE_PORT=5433'

if [ -e .env ] && [ "$(cat .env)" != "$settings" ]; then
  {
    echo "$PWD/.env already exists with other content, so nothing was changed."
    echo "An implementer needs exactly these lines in it:"
    echo "$settings"
  } >&2
  exit 1
fi

printf '%s\n' "$settings" > .env
echo "Ready: $PWD uses the database of askesis-implementer, on port 5433."
