# pgm-studio

A studio for making Minecraft PGM maps: lay out the ground, state what the map is played for, and export the world and
the `map.xml` a server loads. Start at `docs/tools/flow.md`.

Outside references: `PGMDev/PGM` settles what a `map.xml` element means. `OvercastCommunity/CommunityMaps` and
`OvercastCommunity/PublicMaps` show what authors usually build.

## Commands

- Build: `dotnet build PgmStudio.slnx -v q`. A warning fails it.
- Test one project: `dotnet run --project tests/<Project>`. `dotnet test` does not work here.
- Code rules: `dotnet run --project tools/PgmStudio.CodeCheck -- gate`. The verb `rules` lists them all.
- Setting up a container, starting the studio, browser tests: skill `run-studio`.

## Code

- Put code in the lowest project that has what it needs and that every user of it can reach. `Homes.Table` in the code
  check holds the allowed references.
- Geometry is asked of `PgmStudio.Geom`. Where it cannot answer, extend it from the atoms it has.
- One concept has one type, one verb and one wire shape. Look for the existing one before adding a type, and share the
  smallest thing that is truly common.
- When a shape changes, change every caller in the same change. `map.xml` belongs to PGM and stays as PGM reads it.
- Maps in the database belong to people. A change to how they are stored ships with a migration that carries them over.
  Name in the pull request any map or spec the change stops from building, and ask before a migration drops data.
- Names are full words. Single letters are for lambdas, loop indices and the axes `x`, `z`, `u` and `v`.
- Comments state what a caller needs and leave the reason out. The code check holds the rest.
- Tests assert what must hold, on synthetic data. Show that a new test fails without the change.
- A script that answers one question stays out of the repository. Commit the answer.
- The repository has no npm dependencies. Browser libraries are vendored files.

## Easy to get wrong

- A region's `max` is one past its last block, and a block is tested at its centre. Use `PgmStudio.Geom.RegionSpan`.
- PGM floors a wool's `<location>` and leaves a monument's `<block>` as written: `docs/pgm/new-map-authoring.md`.
- `dotnet run <script>.cs` reuses an old build after `src/` changes. Delete
  `~/.local/share/dotnet/runfile/<script>-*` first.

## Working here

- Carry a task through: branch, commit, push, open the pull request, fix its checks, and merge it once they are green.
  Leave it open where the author asked to see it first.
- State every guessed value in the pull request, with its range and what it decides. A front line's minimum and maximum
  length in a criterion is such a value.
- How a map should play is the author's to decide. Ask before a new rule starts refusing maps. For anything smaller,
  choose a sensible value, state it as a guess and go on.
- Report findings about a world with coordinates, or as a picture.
- Run the skill `finish-change` before opening a pull request. It covers the census, the checks and the documents.
- Open work stands on the tasks page: https://claude.ai/artifact/5VUjVs24zD8fnCz2K58d2V#b957c278-b9cb.
- A session without access to that page tells the author what it found.
- The skill `write-docs` says where a document goes and how it is written.
