---
name: run-studio
description: Set up, start, test and browse pgm-studio, in a cloud container or on the author's machine. Use when the studio, MariaDB, migrations, browser tests or the corpus regression run are needed, or when one of them fails to start.
---

# Run the studio

## In a cloud container

`docs/cloud-setup.md` is the runbook: the SDK and MariaDB by apt, the connection string, migrations, block textures.
MariaDB stops when the session has been idle; `sudo service mariadb start` brings it back with its data.

## On the author's machine

- MariaDB runs under systemd. The database is `pgm_studio`, the user `pgm`.
- `./tools/dev.sh restart` builds once and serves on port 7894. After a reboot it has to be started again.
- PGM and the two map collections are cloned beside the solution under `/media/sf_repos/`. Each collection nests its
  maps by mode, so a sweep has to recurse. Scanned worlds are in `/media/sf_repos/pgm-studio-output`.

## Reading the API

`/api-docs` lists every route in the browser, from `/api/openapi/v1.json`. `GET /api/rules` answers every rule and
`GET /api/glossary` every word.

## Browser tests

`./tools/e2e.sh all` runs every spec under `tests/e2e` on its own port and database. Stop `dev.sh` first: two
servers on a small machine cause 30 second timeouts that look like broken pages. Set `Textures__AcceptMojangEula=true`
so the In game view draws real blocks, as CI does. Playwright is expected globally.

With four cores or more, `E2E_LANES=3 ./tools/e2e.sh all` runs three specs at a time.

## Wider checks

- `tools/PgmStudio.RoundTrip --goldens [featureRoot] [--update]` compares four derivations over every collected map with
  `corpus-goldens.json` and says which maps moved. Record again when the change is deliberate.
- `dotnet run --project tools/PgmStudio.CodeCheck -- trace <question>` answers where something is used: `references`,
  `calls`, `names`, `literals`, `members`. Extend the index where it cannot answer.
