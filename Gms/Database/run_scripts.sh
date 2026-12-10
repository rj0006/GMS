#!/usr/bin/env bash
# Applies Database/Scripts/NNN_*.sql in order, each once, each in its own transaction.
# Run as the owner role (postgres), never as gms_app. Works in Git Bash on Windows and on Linux.
#
#   export PGHOST=localhost PGPORT=5432 PGUSER=postgres PGDATABASE=gms
#   export PGPASSWORD=...            # or use a .pgpass file
#   ./Database/run_scripts.sh
#
# On Windows, if psql is not on PATH:
#   export PSQL="/c/Program Files/PostgreSQL/18/bin/psql.exe"
#
# An applied script is never re-run. If its file changes later, a warning is printed:
# put new changes in a new numbered script instead.

set -euo pipefail

: "${PGDATABASE:?Set PGDATABASE (e.g. gms)}"
PSQL="${PSQL:-psql}"
export PGOPTIONS="${PGOPTIONS:--c client_min_messages=warning}"  # hide "does not exist, skipping" notices
DIR="$(cd "$(dirname "$0")/Scripts" && pwd)"

"$PSQL" -X -q -v ON_ERROR_STOP=1 -f "$DIR/000_schema_version.sql"

for file in "$DIR"/[0-9][0-9][0-9]_*.sql; do
    name="$(basename "$file")"
    [ "$name" = "000_schema_version.sql" ] && continue

    sum="$(sha256sum "$file" | cut -d' ' -f1)"
    applied="$("$PSQL" -X -At -v ON_ERROR_STOP=1 \
        -c "SELECT checksum FROM schema_version WHERE script_name = '$name'")"

    if [ -n "$applied" ]; then
        if [ "$applied" != "$sum" ]; then
            echo "WARNING: $name has changed since it was applied. It was NOT re-run."
        fi
        continue
    fi

    echo "Applying $name"
    "$PSQL" -X -q -v ON_ERROR_STOP=1 --single-transaction \
        -f "$file" \
        -c "INSERT INTO schema_version (script_name, checksum) VALUES ('$name', '$sum')"
done

echo "Database is up to date."
