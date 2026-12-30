#!/usr/bin/env bash
# A second MariaDB server for the test databases alone, with its data in memory, so a schema change waits for no
# disk. The server that holds stored maps is left as it is. Its data is gone when the machine restarts.
#
#   ./tools/test-db.sh                        # start it, or say that it runs
#   export PGM_STUDIO_TEST_PORT=3307          # tools/db-tests.sh then uses it
#
#   E2E_DB_ADMIN="sudo -n"  how MariaDB's programs are run as an administrator, as in tools/e2e.sh
set -euo pipefail

DATA=/dev/shm/pgm-test-db
SOCKET=/tmp/pgm-test-db.sock
PORT=3307
read -ra ADMIN <<<"${E2E_DB_ADMIN:-sudo -n}"

ping() { "${ADMIN[@]}" mariadb-admin -S "$SOCKET" ping >/dev/null 2>&1; }

if ! ping; then
  [[ -d "$DATA/mysql" ]] || "${ADMIN[@]}" mariadb-install-db --user=mysql --datadir="$DATA" >/dev/null
  "${ADMIN[@]}" mariadbd --no-defaults --user=mysql --datadir="$DATA" --port="$PORT" --bind-address=127.0.0.1 \
    --socket="$SOCKET" >/tmp/pgm-test-db.log 2>&1 &
  for _ in $(seq 60); do ping && break; sleep 1; done
  ping || { echo "the test server did not start; see /tmp/pgm-test-db.log"; exit 1; }
fi

"${ADMIN[@]}" mariadb -S "$SOCKET" <<'SQL'
CREATE DATABASE IF NOT EXISTS pgm_studio_test;
CREATE USER IF NOT EXISTS 'pgm'@'localhost' IDENTIFIED BY 'pgm_dev_pw';
CREATE USER IF NOT EXISTS 'pgm'@'127.0.0.1' IDENTIFIED BY 'pgm_dev_pw';
GRANT ALL ON *.* TO 'pgm'@'localhost';
GRANT ALL ON *.* TO 'pgm'@'127.0.0.1';
SQL
echo "test server on 127.0.0.1:$PORT. export PGM_STUDIO_TEST_PORT=$PORT"
echo "for one project: export PGM_STUDIO_TEST_DB=\"Server=127.0.0.1;Port=$PORT;Database=pgm_studio_test;Uid=pgm;Pwd=pgm_dev_pw;\""
