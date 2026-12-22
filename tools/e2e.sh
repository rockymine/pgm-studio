#!/usr/bin/env bash
# End-to-end runner: bring up a throwaway instance of the app, seed it, run the specs, tear it down.
#
#   ./tools/e2e.sh              # seed + smoke (the default gate)
#   ./tools/e2e.sh all          # every spec
#   ./tools/e2e.sh smoke        # one spec by name (tests/e2e/<name>.mjs)
#   ./tools/e2e.sh --keep all   # leave the server running afterwards, to poke at it
#
# With E2E_LANES above 1, `all` runs that many specs side by side. Each lane has its own server, database and
# seed, so no spec sees another lane's maps; a lane takes the next spec as soon as its last one ends.
#
# It uses its OWN database and port so a run can never touch the dev data (`./tools/dev.sh` on :7894,
# `pgm_studio`) — the specs create maps, and left on the dev DB they pile up in the dashboard.
#
#   E2E_PORT=7895  E2E_DB=pgm_studio_e2e  E2E_DB_USER=pgm  E2E_DB_PASS=pgm_dev_pw  PW_CHROMIUM=<path>
#   E2E_LANES=1  lanes for `all`; lane N serves on E2E_PORT + 2N, since access.mjs starts a second server on the
#                port after its own. CI runs 3 on 4 cores.
#   Textures__AcceptMojangEula=true — the block textures In game draws with, as CI runs it
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PORT="${E2E_PORT:-7895}"
DB="${E2E_DB:-pgm_studio_e2e}"
DB_USER="${E2E_DB_USER:-pgm}"
DB_PASS="${E2E_DB_PASS:-pgm_dev_pw}"
DB_HOST="${E2E_DB_HOST:-localhost}"
LANES="${E2E_LANES:-1}"

KEEP=0
if [[ "${1:-}" == "--keep" ]]; then KEEP=1; shift; fi
TARGET="${1:-smoke}"

API_CSPROJ="$ROOT/src/PgmStudio.Api/PgmStudio.Api.csproj"
DLL="$ROOT/src/PgmStudio.Api/bin/Debug/net10.0/PgmStudio.Api.dll"
TMP="$ROOT/.tmp"; mkdir -p "$TMP"
PIDS=()

export ASPNETCORE_ENVIRONMENT=Development
export DOTNET_CLI_TELEMETRY_OPTOUT=1

[[ "$TARGET" == "all" ]] || LANES=1

lane_port() { echo $((PORT + 2 * $1)); }
lane_db()   { [[ $1 -eq 0 ]] && echo "$DB" || echo "${DB}_$1"; }
lane_log()  { echo "$TMP/e2e-$(lane_port "$1").log"; }
# What a server, a seed or a spec of one lane reads from its environment.
enter_lane() {
  export ConnectionStrings__PgmStudio="Server=${DB_HOST};Database=$(lane_db "$1");Uid=${DB_USER};Pwd=${DB_PASS};"
  export E2E_BASE="http://localhost:$(lane_port "$1")"
  export E2E_SEED="$TMP/e2e-seed-$1.json"
}
enter_lane 0

cleanup() {
  [[ ${#PIDS[@]} -gt 0 ]] || return 0
  if [[ $KEEP -eq 0 ]]; then
    kill "${PIDS[@]}" 2>/dev/null || true
    wait "${PIDS[@]}" 2>/dev/null || true
    echo "· stopped the test server(s)"
  else
    echo "· left the test server(s) running from :$PORT (pid ${PIDS[*]}) — kill them yourself"
  fi
}
trap cleanup EXIT

echo "── database ($DB) ──"
# A fresh schema each run: the specs create maps, and a suite that inherits yesterday's rows is not a
# fixture, it is a history. Dropping is safe precisely because these databases are only ever the suite's.
DB_CLIENT="$(command -v mariadb || command -v mysql)"
DB_DUMP="$(command -v mariadb-dump || command -v mysqldump)"
[[ -n "$DB_CLIENT" ]] || { echo "no mariadb/mysql client on PATH"; exit 1; }
as_root() { ${E2E_DB_ADMIN:-sudo -n} "$@" -u "${E2E_DB_ROOT:-root}"; }
for ((lane = 0; lane < LANES; lane++)); do
  name="$(lane_db "$lane")"
  printf '%s\n' \
    "DROP DATABASE IF EXISTS \`$name\`;" \
    "CREATE DATABASE \`$name\`;" \
    "GRANT ALL ON \`$name\`.* TO '$DB_USER'@'localhost';" \
    "FLUSH PRIVILEGES;"
done | as_root "$DB_CLIENT" \
  || { echo "could not reset $DB — set E2E_DB_ADMIN/E2E_DB_ROOT if root needs different access"; exit 1; }
dotnet run --project "$ROOT/src/PgmStudio.Import" -- --migrate-only >"$TMP/e2e-migrate.log" 2>&1 \
  || { echo "migrations failed — see $TMP/e2e-migrate.log"; exit 1; }
echo "· schema up to date"
# The Generator feed reads the board library and composes nothing on request, so the suite composes the few
# nano boards the seed and the Generator page read.
dotnet run --project "$ROOT/src/PgmStudio.Import" -- --compose-library --per-band=4 --bands=nano --symmetries=rot_180 \
  >"$TMP/e2e-library.log" 2>&1 || { echo "the board library failed — see $TMP/e2e-library.log"; exit 1; }
echo "· board library composed"
for ((lane = 1; lane < LANES; lane++)); do
  as_root "$DB_DUMP" "$DB" | as_root "$DB_CLIENT" "$(lane_db "$lane")" \
    || { echo "could not copy $DB to lane $lane"; exit 1; }
done

echo "── build ──"
dotnet build "$API_CSPROJ" -v q --nologo >"$TMP/e2e-build.log" 2>&1 \
  || { echo "build failed — see $TMP/e2e-build.log"; exit 1; }

start_lane() {
  local log; log="$(lane_log "$1")"
  enter_lane "$1"
  dotnet "$DLL" --urls "http://0.0.0.0:$(lane_port "$1")" >"$log" 2>&1 &
  PIDS+=($!)
}
await_lane() {
  local health; health="http://localhost:$(lane_port "$1")/api/health"
  for _ in $(seq 1 60); do
    curl -sf -m 2 "$health" >/dev/null 2>&1 && return 0
    kill -0 "${PIDS[$1]}" 2>/dev/null || { echo "server exited early — see $(lane_log "$1")"; return 1; }
    sleep 1
  done
  echo "server never became healthy — see $(lane_log "$1")"; return 1
}
echo "── server (:$PORT, $LANES lane(s)) ──"
for ((lane = 0; lane < LANES; lane++)); do start_lane "$lane"; done
for ((lane = 0; lane < LANES; lane++)); do await_lane "$lane" || exit 1; done
echo "· up"

echo "── seed ──"
for ((lane = 0; lane < LANES; lane++)); do enter_lane "$lane"; node "$ROOT/tests/e2e/seed.mjs" || exit 1; done

run_spec() { echo; echo "── ${1} ──"; node "$ROOT/tests/e2e/${1}.mjs"; }

# One lane of a sweep: take the next spec from the shared queue until it is empty, and print each spec's
# output whole once it ends, so two lanes never interleave.
QUEUE="$TMP/e2e-queue"
run_lane() {
  enter_lane "$1"
  local name out="$TMP/e2e-lane-$1.out" failed=0
  while name="$(flock "$QUEUE.lock" sh -c 'head -n 1 "$1"; sed -i 1d "$1"' _ "$QUEUE")" && [[ -n "$name" ]]; do
    local began=$SECONDS verdict=0
    run_spec "$name" >"$out" 2>&1 || { verdict=1; failed=1; }
    flock "$QUEUE.print" sh -c 'cat "$1"; echo "· $2: $3 s in lane $4"' _ "$out" "$name" $((SECONDS - began)) "$1"
    [[ $verdict -eq 0 ]] || echo "$name" >>"$TMP/e2e-failed"
  done
  return $failed
}

status=0
if [[ "$TARGET" == "all" ]]; then
  : >"$TMP/e2e-failed"
  for spec in "$ROOT"/tests/e2e/*.mjs; do basename "$spec" .mjs; done | grep -vx seed >"$QUEUE"
  lanes=()
  for ((lane = 0; lane < LANES; lane++)); do run_lane "$lane" & lanes+=($!); done
  for lane in "${lanes[@]}"; do wait "$lane" || status=1; done
  [[ ! -s "$TMP/e2e-failed" ]] || echo "failed specs: $(paste -sd' ' "$TMP/e2e-failed")"
else
  run_spec "$TARGET" || status=1
fi

echo
[[ $status -eq 0 ]] && echo "e2e: PASS" || echo "e2e: FAIL"
exit $status
