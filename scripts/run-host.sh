#!/usr/bin/env bash
# Starts the database of this folder and runs the host against it, at http://localhost:5080.
# The .env file chooses the database: without one, it is the developer's (compose.yml).
#
#   scripts/run-host.sh
#   Access__Disabled=false scripts/run-host.sh   settings come from the environment, as usual
set -euo pipefail

cd "$(dirname "$0")/.."

# A worktree belongs to an agent. Without .env it would open the developer's database, which holds real health data.
if [ ! -e .env ] && [ "$(git rev-parse --absolute-git-dir)" != "$(git rev-parse --path-format=absolute --git-common-dir)" ]; then
  echo "This worktree has no .env, so it would use the developer's database. Run scripts/prepare-implementer.sh first." >&2
  exit 1
fi

docker compose up --detach --wait
address=$(docker compose port postgres 5432)

export ConnectionStrings__Askesis="Host=localhost;Port=${address##*:};Database=askesis;Username=askesis"
exec dotnet run --project src/backend/Askesis.Host -- "$@"
