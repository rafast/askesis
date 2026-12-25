#!/usr/bin/env bash
# Creates the EF Core migration for a change in a module's model. It needs no database.
#
#   scripts/add-migration.sh Prosoche AddSleepNote
set -euo pipefail

# The SDK reads global.json, and dotnet-ef its version, from the working directory up.
cd "$(dirname "$0")/../src/backend"

modules=()
for context in Modules/Askesis.*/Persistence/*DbContext.cs; do
  module=${context#Modules/Askesis.}
  modules+=("${module%%/*}")
done

fail() {
  {
    echo "$1"
    echo "Usage: scripts/add-migration.sh <Module> <Name>"
    echo "Modules with a database: ${modules[*]}"
  } >&2
  exit 2
}

[ "$#" -eq 2 ] || fail "Give the module and the name of the migration."
module=$1
name=$2
[[ " ${modules[*]} " == *" $module "* ]] || fail "'$module' is not a module with a database."
[[ $name =~ ^[A-Z][A-Za-z0-9]*$ ]] || fail "'$name' is not a valid name. Say what changes in PascalCase, such as AddSleepNote."

migrations=Modules/Askesis.$module/Persistence/Migrations
dotnet tool restore
dotnet ef migrations add "$name" \
  --project "Modules/Askesis.$module" \
  --startup-project Askesis.Host \
  --context "${module}DbContext" \
  --output-dir Persistence/Migrations

# EF Core generates a public class, and a module exposes only its public interface (ADR-0013).
created=("$migrations"/*_"$name".cs "$migrations"/*_"$name".Designer.cs)
perl -pi -e 's/^(\s*)(?:public )?partial class /$1internal partial class /' "${created[@]}"

if ! grep -q 'migrationBuilder\.' "${created[0]}"; then
  echo "WARNING: this migration is empty, because the model of $module did not change." >&2
fi

cat <<NEXT

Created:
$(printf '  src/backend/%s\n' "${created[@]}")
Read it before you commit: the previous version keeps running while the migration does, so it must still work
with the new tables (ADR-0021). To undo it, delete these files and restore the snapshot next to them.
NEXT
