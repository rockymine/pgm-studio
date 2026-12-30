---
name: finish-change
description: Finish a change to pgm-studio before its pull request. Updates the project's folder table, runs the checks CI runs on what changed, updates the document of the feature, and writes the pull request. Use before opening or updating a pull request, or when the census or a code gate fails.
---

# Finish a change

## 1. Update what is generated

- `./tools/census.sh` rewrites the folder table in `docs/project-structure.md`. Run it after a top-level folder of a project
  is added, renamed or removed under `src/`.
- A public member added to Geom needs a line in `tools/geom-api.tsv`. `debts kernel` adds it with home `?`; replace the
  `?` with the atom or operation it belongs to.
- A member moved between projects needs a line in `tools/moves.tsv`: the member, file or folder, both projects, and why.
- `dotnet run --project tools/PgmStudio.CodeCheck -- debts <family>` rewrites a debt list after faults were removed. A
  list only shrinks.
- A line of a `readings` debt list names in its last column who takes it down. `debts readings` writes `?` for a new line
  and keeps the owners there are.

## 2. Name the reading looked at

A block of the world is read through a reading of `PgmStudio.Measures`, by a builder as by a check.
`dotnet run --project tools/PgmStudio.CodeCheck -- readings` lists them all, each with the question it answers.

Where the change adds a reading, the pull request says which existing one was looked at and why it does not answer.

## 3. Update the document

Search `docs/` for the name of whatever was changed or removed, and correct what is now false. A generation type also
has a row in `docs/generator/vocabulary.md`.

## 4. Run the checks

Build first, then run the rest without building again:

```bash
dotnet build PgmStudio.slnx -v q
dotnet run --no-build --project tools/PgmStudio.CodeCheck -- gate
dotnet run --no-build --project tools/PgmStudio.CodeCheck -- gate moves --changed origin/main
dotnet run --no-build --project tools/PgmStudio.CodeCheck -- gate writing --code --changed origin/main src
./tools/census.sh --check
dotnet run --no-build --project tests/PgmStudio.<Project>.Tests -- --treenode-filter "/*/*/<Class>/*"
```

- Run the test classes the change touches, with `--treenode-filter "/*/*/<Class>/*"`, and a whole project only where
  the change reaches all of it. CI runs everything. Where a new test goes is in `docs/testing.md`.
- `bash tools/js-test.sh` where JavaScript changed.
- `bash tools/build-scripts.sh` where a name used by a script in `tools/` changed. The solution build skips those.
- `./tools/e2e.sh all` where a page changed (skill `run-studio`).
- `dotnet run tools/deriver/figure-check.cs` where a figure in `docs/generator/model.md` or a shape classifier changed.
- `./tools/db-tests.sh` runs the `Data`, `Import` and `Api` tests, each on its own database. Build nothing meanwhile.

## 5. Open the pull request

Fill in `.github/pull_request_template.md`. The title says what the change does. State every guessed value with its
range and what it decides, and name any map or spec the change stops from building.
