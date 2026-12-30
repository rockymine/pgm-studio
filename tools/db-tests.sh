#!/usr/bin/env bash
# The three test projects that need a database, side by side: Data, Import, and Api in two halves.
#
#   ./tools/db-tests.sh          # over an already-built solution
#
# Each part has a database of its own and its own temporary folder, since every one of them empties its schema
# between tests. The Api halves split its classes by first letter, and the two letter lists hold the whole alphabet.
#
#   E2E_DB_ADMIN="sudo -n"  how the MariaDB client is run as an administrator, as in tools/e2e.sh
#   PGM_STUDIO_TEST_PORT    the port of the server in memory (tools/test-db.sh), where the databases go there
set -uo pipefail
cd "$(dirname "$0")/.."

TMP="$PWD/.tmp/db-tests"; mkdir -p "$TMP"
DB_CLIENT="$(command -v mariadb || command -v mysql)"
[[ -n "$DB_CLIENT" ]] || { echo "no mariadb/mysql client on PATH"; exit 1; }

letters() { local list; list="$(printf '(%s*)|' "$@")"; echo "/*/*/${list%|}/*"; }
NAMES=(data import api-1 api-2)
PROJECTS=(Data Import Api Api)
FILTERS=("" "" "$(letters {A..F})" "$(letters {G..Z})")

SERVER="Server=localhost;" CLIENT=()
if [[ -n "${PGM_STUDIO_TEST_PORT:-}" ]]; then
  SERVER="Server=127.0.0.1;Port=$PGM_STUDIO_TEST_PORT;" CLIENT=(-S /tmp/pgm-test-db.sock)
fi

for name in "${NAMES[@]}"; do
  database="pgm_studio_test_${name//-/_}"
  printf '%s\n' "CREATE DATABASE IF NOT EXISTS \`$database\`;" "GRANT ALL ON \`$database\`.* TO 'pgm'@'localhost';"
done | ${E2E_DB_ADMIN:-sudo -n} "$DB_CLIENT" "${CLIENT[@]}" -u root || { echo "could not make the test databases"; exit 1; }

# Migrated before the tests start: a test that reads no rows boots the studio without resetting the schema first.
run_part() {
  local name="${NAMES[$1]}" filter=()
  [[ -z "${FILTERS[$1]}" ]] || filter=(--treenode-filter "${FILTERS[$1]}")
  local connection="${SERVER}Database=pgm_studio_test_${name//-/_};Uid=pgm;Pwd=pgm_dev_pw;"
  mkdir -p "$TMP/$name"
  PGM_STUDIO_DB="$connection" dotnet run --no-build --project src/PgmStudio.Import -- --migrate-only \
    >"$TMP/$name.log" 2>&1 || return 1
  TMPDIR="$TMP/$name" PGM_STUDIO_TEST_DB="$connection" \
    dotnet run --no-build --project "tests/PgmStudio.${PROJECTS[$1]}.Tests" -- "${filter[@]}" >"$TMP/$name.log" 2>&1
}

parts=()
for index in "${!NAMES[@]}"; do run_part "$index" & parts+=($!); done
failed=0
for index in "${!NAMES[@]}"; do
  verdict=0; wait "${parts[$index]}" || { verdict=1; failed=1; }
  echo "── ${NAMES[$index]} ──"
  if [[ $verdict -eq 0 ]]; then tail -n 6 "$TMP/${NAMES[$index]}.log"; else cat "$TMP/${NAMES[$index]}.log"; fi
done
exit $failed
