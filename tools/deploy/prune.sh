#!/usr/bin/env bash
# Remove what no deploy needs any more (docs/deployment.md). Run by deploy.sh before it writes anything.
#
# Releases: the running one and the KEEP newest stay; a folder a publish never finished goes.
# Dumps taken before a deploy: the 10 newest stay, the last of each day for two weeks, and the last of each week
# before that. A dump a person named is left alone, and so are the note pictures.
set -euo pipefail

ROOT=${PGM_STUDIO_ROOT:-}
RELEASES=$ROOT/opt/pgm-studio/releases
BACKUPS=$ROOT/var/backups/pgm-studio
KEEP=2

install -d -m 755 "$RELEASES"
install -d -m 700 "$BACKUPS"

RUNNING=$(basename "$(dirname "$(readlink -f "$ROOT/opt/pgm-studio/app" || true)")")
rm -rf "$RELEASES"/*.part
ls -1t "$RELEASES" | tail -n +$((KEEP + 1)) | while read -r old; do
  [[ $old == "$RUNNING" ]] || { rm -rf "${RELEASES:?}/$old"; echo "removed release $old"; }
done

rm -f "$BACKUPS"/*.sql.gz.part
DAILY_FROM=$(date -u -d '14 days ago' +%Y%m%d)
count=0 slot=
find "$BACKUPS" -maxdepth 1 -type f -regextype posix-extended \
    -regex '.*/pgm_studio-[0-9]{8}T[0-9]{6}Z-before-[0-9a-f]{12}\.sql\.gz' -printf '%f\n' | sort -r | while read -r dump; do
  day=${dump:11:8}
  [[ $day < $DAILY_FROM ]] && of=$(date -u -d "$day" +%G-%V) || of=$day
  count=$((count + 1))
  if (( count > 10 )) && [[ $of == "$slot" ]]; then rm -f "$BACKUPS/$dump"; echo "removed dump $dump"; fi
  slot=$of
done
