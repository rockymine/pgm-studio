# Tests

One console program per project under `tests/`, run with `dotnet run --project tests/<Project>`.

## Where a test goes

A test stands in the project of the `src` project that does what it asks, and in the folder of the same name as the
`src` folder. A test that reaches over several folders goes with the one its class name says.

| The test asks | Project |
|---|---|
| what one function or type of `src/PgmStudio.X` answers | `PgmStudio.X.Tests` |
| what a build lays, with no document written | `PgmStudio.Build.Tests` |
| what a finished map holds: its world, its `map.xml`, the export's answers | `PgmStudio.Export.Tests` |
| what a route answers over HTTP | `PgmStudio.Api.Tests` |
| what a stored document becomes after a migration | `PgmStudio.Data.Tests` |

A helper that test folders share stays in the project's root, and a helper that projects share stands in `tests/`.

## When a test builds a world

A world build costs tens of milliseconds on a small map, so a test builds one only where the answer is read off the
built map. Where one function answers, the test asks that function. A test that builds a world at every column of a
map says why every column is needed.

## Shared worlds

A shared world is never changed by a test. A test that must change it builds its own.

| Shared | Where |
|---|---|
| `BuiltWorlds.Of` | the product's own, holds the four worlds built last, by their documents |
| `ComposedBoards.Of` | `Export.Tests`, each composed board once for the whole run |
| `TestBoard` | `tests/`, a board stated as the sketch tool states one |
| `BoardTestSupport` | `tests/`, the checked-in boards under `tests/fixtures/boards` |
| `SketchBoard` | `Api.Tests`, a map with geometry and nothing on it |

## The database

Each test empties the schema it starts from (`TestSchema.ResetAsync`), so tests of one database run one at a time.
`tools/test-db.sh` starts a server in memory for them, and `tools/db-tests.sh` runs the three database projects side
by side (`docs/cloud-setup.md`).

## What runs where

Locally a change runs the test classes it touches, with `--treenode-filter "/*/*/<Class>/*"`, and a whole project
only where the change reaches all of it. The checks run everything.
