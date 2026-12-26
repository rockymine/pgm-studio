#!/usr/bin/env bash
# The deploy scripts against a pretend server: a folder for `/`, a repository of one file, and stand-ins for
# dotnet, the database, systemd and the network.
set -euo pipefail
SCRIPTS=$(cd "$(dirname "$0")/../../tools/deploy" && pwd)
WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT
failed=0
holds() { if eval "$2"; then echo "ok    $1"; else echo "FAIL  $1   ($2)"; failed=1; fi; }

server() {
  rm -rf "${WORK:?}"/*; export PGM_STUDIO_ROOT=$WORK/root BREAK="" ROOM=9000
  R=$PGM_STUDIO_ROOT; S=$R/var/lib/pgm-studio-deploy; B=$R/var/backups/pgm-studio; L=$R/opt/pgm-studio/releases
  mkdir -p "$R/opt/pgm-studio/bin" "$R/etc/pgm-studio" "$R/var/lib" "$S" "$B/pictures" "$WORK/bin"
  echo "Notes__Pictures=$WORK/none" > "$R/etc/pgm-studio/pgm-studio.env"; echo picture > "$B/pictures/one"
  git init -q -b main "$WORK/origin"; mkdir -p "$WORK/origin/tools/deploy"; cp "$SCRIPTS"/*.sh "$WORK/origin/tools/deploy/"
  commit; git clone -q "$WORK/origin" "$R/opt/pgm-studio/repo"; install -m 750 "$SCRIPTS"/*.sh "$R/opt/pgm-studio/bin/"
  for name in systemctl journalctl systemd-run pkill sleep; do printf '#!/bin/sh\nexit 0\n' > "$WORK/bin/$name"; done
  cat > "$WORK/bin/dotnet" <<'X'
#!/bin/bash
case "$*" in
  publish*Api*)    [[ $BREAK == app ]] && exit 1;      out=$(sed 's/.*-o \([^ ]*\).*/\1/' <<< "$*"); mkdir -p "$out/wwwroot"; echo page > "$out/wwwroot/index.html" ;;
  publish*Import*) out=$(sed 's/.*-o \([^ ]*\).*/\1/' <<< "$*"); mkdir -p "$out"; [[ $BREAK == migrator ]] && { touch "$out/half"; exit 1; }; exit 0 ;;
  *--migrate-only) [[ $BREAK != migration ]] ;;
esac
X
  printf '#!/bin/sh\necho data; [ "$BREAK" != dump ]\n' > "$WORK/bin/mariadb-dump"
  cat > "$WORK/bin/curl" <<'X'
#!/bin/sh
case "$*" in
  *check-runs*) [ "$BREAK" = ci ] && c=failure || c=success
    echo '{"check_runs":[{"name":"checks","status":"completed","conclusion":"'$c'"},{"name":"database-and-browser","status":"completed","conclusion":"success"}]}' ;;
  *health*) [ "$BREAK" != health ] ;;
esac
X
  printf '#!/bin/sh\necho Avail; echo "${ROOM}M"\n' > "$WORK/bin/df"
  chmod +x "$WORK/bin"/*
}
commit() { git -C "$WORK/origin" add -A; git -C "$WORK/origin" -c user.name=t -c user.email=t@t commit -q --allow-empty -m change; }
tick() { PATH=$WORK/bin:$PATH "$R/opt/pgm-studio/bin/autodeploy.sh" > "$WORK/log" 2>&1 || true; }
head() { git -C "$WORK/origin" rev-parse HEAD; }
dumps() { find "$B" -name '*.sql.gz*' | wc -l; }
whole() { for one in "$L"/*; do [[ $one == *.part || ( -e $one/app && -e $one/migrator && ! -e $one/migrator/half ) ]] || { echo no; return; }; done; echo yes; }
running() { basename "$(dirname "$(readlink -f "$R/opt/pgm-studio/app")")"; }

server; tick
holds "a green commit is deployed" '[[ $(cat $S/deployed) == $(head) && $(head) == $(running)* && ! -e $S/failed ]]'
holds "and says so" 'grep -q "deployed: $(running)" $S/says'

for broken in app migrator dump migration health; do
  server; tick; before=$(running); commit; BREAK=$broken tick; made=$(dumps)
  holds "a failure in $broken leaves the release before running" '[[ $(running) == $before && $(cat $S/failed) == $(head) ]]'
  holds "and says so" 'grep -q "failed: $(head | cut -c1-12), " $S/says'
  tick; holds "and is not tried again by itself" '[[ $(running) == $before && $(dumps) == $made ]]'
  holds "and leaves no half release or dump under its final name" '[[ $(whole) == yes && ( $broken != dump || $(ls $B/*.gz | wc -l) == 1 ) ]]'
  commit; tick; holds "and the next merge is deployed" '[[ $(cat $S/deployed) == $(head) && $(ls $L $B | grep -c part) == 0 ]]'
done

server; tick; before=$(running); commit; BREAK=ci tick
holds "a commit CI refused is not deployed, and says so" '[[ $(running) == $before ]] && grep -q "failed: $(head | cut -c1-12), CI failed (checks)" $S/says'

server; tick; before=$(running); commit; made=$(dumps); ROOM=500 tick
holds "too little room writes nothing" '[[ $(running) == $before && $(dumps) == $made && ! -e $S/failed ]]'
holds "and says so" 'grep -q "waits: 500 MB free" $S/says'
tick; holds "and the deploy follows once there is room" '[[ $(cat $S/deployed) == $(head) ]]'

server; tick; now=$(date -u +%s); rm "$B"/*.gz
for hours in $(seq 1 12 1500); do touch "$B/pgm_studio-$(date -u -d "@$((now - hours * 3600))" +%Y%m%dT%H%M%SZ)-before-0123456789ab.sql.gz"; done
touch "$B/pgm_studio-20200101T000000Z-before-reseed-trees.sql.gz"; touch -d '1 year ago' "$L/$(running)"
for name in aaaaaaaaaaaa bbbbbbbbbbbb cccccccccccc dddddddddddd.part; do mkdir "$L/$name"; done
newest=$(ls -1r "$B" | grep 0123456789ab | sed -n 1,10p); oldest=$(ls -1 "$B" | grep 0123456789ab | sed -n 1p)
"$SCRIPTS/prune.sh" > "$WORK/log"
kept=$(ls -1 "$B" | grep 0123456789ab)
holds "the ten newest dumps stay" '[[ $(comm -12 <(sort <<< "$newest") <(sort <<< "$kept") | wc -l) == 10 ]]'
holds "each of the last 13 days and each older week keeps one" '[[ $(cut -c12-19 <<< "$kept" | sort -u | while read -r d; do [[ $d < $(date -u -d "14 days ago" +%Y%m%d) ]] && date -d $d +%G-%V || echo $d; done | uniq -d | wc -l) == 0 && $(wc -l <<< "$kept") -lt 32 ]]'
holds "a dump a person named and the pictures stay" '[[ -e $B/pgm_studio-20200101T000000Z-before-reseed-trees.sql.gz && -e $B/pictures/one ]]'
holds "the running release stays beside the two newest" '[[ -d $L/$(running) && $(ls $L | wc -l) == 3 ]]'
exit $failed
