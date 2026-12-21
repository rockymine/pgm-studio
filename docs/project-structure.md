# Project structure — the package map, and where a piece of code belongs

A whole-board inventory: what each project is, what it may reach, and which parts have outgrown the shape they
were given. It answers one question — **do the project boundaries earn their keep, and which code is
mis-homed?** — and it is the companion to `CLAUDE.md`'s *Code placement* rule: that is the rule, this is the
map.

**Where it stands.** The cross-project boundaries are sound and the two invariants that make them load-bearing
still hold. `B119` cut the first new one since the original shape settled: `PgmStudio.Export` — the sketch
world builder, the destroy/core/wool placement gate and the `map.xml` composer — pulled out of `Api/Services`
into its own project, so a driver that only writes a region folder no longer has to reference ASP.NET Core,
FastEndpoints and the DB layer to reach it. The friction elsewhere is no longer between projects but *inside*
one of them: `Pgm` holds two different things under one name.

## 1. The dependency graph

Every arrow points at something the project is allowed to reach; read it bottom-up.

```
  Api  (composition root — refs Data · Pgm · Analysis · Build · Contracts · Export · Migrations · Client)
   │
   ├── Client  ──> Contracts, Geom                       (Blazor WASM)
   ├── Data    ──> Domain, Contracts, Pgm, Build, Analysis
   ├── Export  ──> Domain, Analysis, Build, Pgm           (the export path — world build + map.xml, no DB)
   ├── Pgm     ──> Domain, Geom, World, Minecraft, Intent
   ├── Analysis──> Domain, Geom, Minecraft
   ├── Criteria ──> Build, Measures, Pgm, Analysis       (what a built world is judged by: a subject, a named relation, a verdict)
   ├── Build   ──> Domain, Geom, World, Minecraft, Measures (what the studio builds and reads in a world)
   ├── Measures ──> Geom, Vocabulary, World, Minecraft   (atomic measures over geometry and the build record)
   ├── Intent  ──> Geom, World, Vocabulary, Domain       (what a map is played for: teams, objectives, regions, symmetry)
   ├── Minecraft ──> Geom                                (what the game fixes: the Anvil format, the blocks)
   ├── World   ──> Vocabulary                            (the build record: which step and thing laid each column)
   ├── Contracts ──> Vocabulary                          (the words the DTOs are written in)
   └── Domain  ──> Geom, Vocabulary                      (the shapes its rules measure over · the finding)

  Import ──> Data, Pgm, Contracts, Migrations            (parquet → relational CLI)

  Pure leaves (no project references):  Geom   Vocabulary   Migrations
```

**`Domain → Geom` is the one edge below the middle row, and `B210` added it.** `Domain` and `Geom` were both
leaves, which read as two peers until a shape was needed on both sides of the client boundary: `BlockCuboid` — the
3-D block volume every objective, scan region and stamped volume is — sat in `Domain`, which the WASM
client cannot see, so the Configure step that draws a core casing had grown a field-identical copy. The shape
is geometry, so it moved to the leaf both halves reach, and `Domain` took the reference to keep reading it. The
edge points the way the sentence does: what a shape *is*, below what a map *means*.

**`Vocabulary` is the same move for the words, and `RP28` added it.** A `Finding` is raised by gates in
`Build`, `Pgm`, `Analysis` and `Export`, answered by `Api`, and rendered by the WASM client — three
parties with no project above `Domain` that all three reach, so the record in `Domain` grew a hand-written
wire mirror in `Contracts` and two hand-built dictionaries below `Api`, and the three drifted. The closed
string vocabularies had the same shape of problem from the other side: `MaterialKind` is the value the
editor, the HTTP surface and the `style.kind` column must spell identically, and `Build`, which writes
that value, cannot see `Contracts`. Both are now in a leaf that references nothing, so the record is
serialized rather than mirrored and the words are named rather than re-typed. `Contracts` keeps the DTOs and
takes the leaf as its one reference; `Client` still reaches nothing but `Contracts`, `Geom` and, through the
first, this. A DTO field marks the set it takes with `[WordSet(typeof(MaterialKind))]`, which is what puts
the words in the published schema without a second copy of them: the attribute names the declaring class and
the generator reads them off it.

The map's places document is the same case: `Pgm` reads it to find the ground a place holds and `Contracts` carries it
to the client, so `Place` and `PlacesDocument` live in `Vocabulary` and are deserialized by both, with no
record in `Pgm` mirroring the DTO.

**`World` holds the build record, the one account of which step laid which columns.** A `BuildStep` names its
stage, its kind (a `BuildStepKinds` word), the courses it laid, the thing and part it belongs to and the ground it
holds. The sketch's ground history in `Build` and the world's provenance (`WorldProvenance`, with its sidecar file)
are both lists of it, so the build hands the sketch's steps to the world as they are. The provenance also records
which thing claimed each column (`StampId`) and what the paint stage chose there. `World` references
`Vocabulary` alone, for the kind and bucket words, and sits below both projects that write a step.

**`Export` added no edge and inverted none.** Every project it reaches (`Domain`, `Analysis`, `Build`,
`Pgm`) was already reachable from `Api` — directly, or through `Data` — so the cut is free in graph terms:
`Api` reaches the same set of projects through one more hop, and the export path is reachable from a script
that wants it without the web host it would never start.

**Two constraints are what force the shape**, and they are the reason there appear to be "two model projects":

- **`Client` cannot see `Domain` or `Pgm`.** It is WASM and references only `Contracts` and `Geom`, so the
  wire DTOs have to live somewhere that does not drag the rest in. That somewhere is `Contracts`.
- **`Analysis` cannot see `Contracts`.** DTOs depending on analysis depending on DTOs is a cycle of intent, so
  anything `Analysis` *and* the client both need is forced into a true leaf. There are two, split by what they
  hold: `Geom` for the algorithms and the shapes measured in them, `Vocabulary` for the finding shape and the
  closed sets of words. The duplicated reflect/rotate is what the first prevents and the duplicated finding
  record is what the second does.

Both are checked by the `.csproj` files rather than by convention: `Analysis` has no `Contracts` reference and
`Client` has no `Domain` or `Pgm` reference.

## 2. The four kinds of project

| Kind | Projects | Charter |
|---|---|---|
| **Pure leaves** | `Geom`, `Vocabulary`, `Migrations` (and `Contracts`, over `Vocabulary` alone; `Domain`, over those two) | geometry algorithms and the shapes measured in them · the finding shape and the closed word sets · the DB schema · wire DTOs · PGM entities and the rules over them |
| **Format and domain logic** | `Pgm`, `Analysis`, `Minecraft`, `Measures`, `Build`, `Criteria` | the `map.xml` codec *and* the layout generator · NTS-backed derivations · what the game fixes (the Anvil format, the blocks, their textures) · atomic measures over geometry and the build record, each kind once in one catalogue · what the studio builds and reads in a world · the criteria a built world is judged by, each naming one relation of the catalogue |
| **Persistence and ingest** | `Data`, `Import` | the DB codec, repositories and stores · the parquet→relational CLI |
| **The export path** | `Export` | sketch layout + intent → voxel world + `map.xml`, DB-free — what every driver needs and nothing else |
| **Presentation** | `Client`, `Api` | the Blazor UI · the FastEndpoints composition root |

`Domain` has drifted past "entities" in a way worth naming: alongside `MapModel`, `Region` and `Filter` it now
holds the **rules that several projects share** — `RoomFrames` (the stamped-room resolver), `SideWords` (a side's wire
word), `ObjectiveFootprint`,
`MiningTiers`, `DestroyableMaterials`, `DoorMaterials`, `Gamemodes`, `PhantomErasure`. That is correct rather
than accidental: each is a pure function of the entities, and each has consumers in more than one project
above. It does mean `Domain` is "the PGM domain", not "the PGM data model".

## 3. Sizes, and the two that have outgrown their shape

**The table below is counted, not typed.** `tools/census.sh` writes it and `tools/census.sh --check` fails
when it is stale, because a hand-written census is wrong between every pair of commits and the last one had
drifted in every row before anyone noticed. A folder's count is what it *holds*, recursively, and one holding
another says `(nested)` — `Compose/` is 42 files and 28 direct children, and only the first answers "how big
is `Compose`". The prose around it cites the shape rather than the totals, for the same reason.


<!-- census: generated by tools/census.sh -->
| Project | Files | Lines | Internal shape |
|---|---|---|---|
| `Analysis` | 31 | 5,609 | `Playability/` 20 · `Region/` 3 · `Suggest/` 3 · `Footprint/` 2 · `Scan/` 2 · 1 at root |
| `Api` | 178 | 25,080 | `Endpoints/` 87 · `Services/` 70 · `Access/` 14 · `Http/` 3 · 4 at root |
| `Build` | 133 | 29,900 | `Sketch/` 26 · `Render/` 22 · `Stamping/` 22 · `Painting/` 19 · `Dressing/` 18 · `Houses/` 11 · `Scan/` 5 · `Views/` 4 · `Library/` 1 (nested) · `Suggest/` 1 · 4 at root |
| `Client` | 291 | 32,974 | `Features/` 153 (nested) · `Components/` 107 (nested) · `Pages/` 17 · `Models/` 6 · `Layout/` 5 · 3 at root |
| `Contracts` | 34 | 4,069 | flat |
| `Criteria` | 24 | 1,693 | flat |
| `Data` | 26 | 4,439 | `Map/` 7 · `Features/` 6 · `Theme/` 6 · `Access/` 3 · `Compose/` 2 · `Schema/` 2 |
| `Domain` | 33 | 4,524 | flat |
| `Export` | 36 | 7,322 | flat |
| `Geom` | 90 | 10,620 | `Algorithms/` 33 · `Relief/` 14 · `Render/` 9 · 34 at root |
| `Import` | 4 | 499 | flat |
| `Intent` | 6 | 2,367 | `Match/` 4 · `Regions/` 1 · `Symmetry/` 1 |
| `Measures` | 10 | 657 | flat |
| `Migrations` | 125 | 10,251 | `Migrations/` 123 (nested) · 2 at root |
| `Minecraft` | 34 | 5,606 | `Palette/` 15 · `Movement/` 7 · `Anvil/` 6 · `Textures/` 6 |
| `Pgm` | 158 | 26,549 | `Compose/` 40 (nested) · `Authoring/` 35 · `Evaluate/` 23 (nested) · `Editing/` 11 · `Derive/` 9 · `Shapes/` 9 · `Sketch/` 8 · `Boards/` 7 · `Detect/` 1 · `Render/` 1 · 14 at root |
| `Vocabulary` | 60 | 4,357 | `Words/` 1 · `Writing/` 1 · 58 at root |
| `World` | 6 | 615 | flat |
<!-- /census -->

**`Pgm` is two projects wearing one name**, and the table above is where that is visible: it is the largest
project in the tree and its folders fall into two groups that share nothing. `CLAUDE.md` charters it as
"`map.xml` parse/edit/generate", which describes the codec at the root plus `Authoring/` (intent → map),
`Editing/` (patch a parsed doc), `Sketch/` (the sketch checks and the reads that join intent to the sketch) and `Detect/`. The rest — `Compose/`, `Evaluate/`, `Shapes/`,
`Derive/`, `Plan/` and its `Render/`, and the larger half by every count — is the **layout generator**, which
touches no XML at all. It reads only `Domain` and `Geom`, so it would stand on its own as a project with no
new edge: the boundary it already respects is exactly the one it would get. Whether to split it is §7.1; what
is not in question is that one charter sentence does not cover the project.

**`Minecraft` holds what the game fixes and nothing the studio means.** It references `Geom` alone, never
`Domain`, so no map, team or objective can reach it. **`Anvil/`** reads and writes the world on disk and in
memory (regions, chunks, `level.dat`, the voxel world, the solid runs of a column); **`Palette/`** is the
block vocabulary (ids, colours, variants, materials, families, geometry, roles, biomes and tints, and the items
a broken block drops that build nothing); **`Textures/`** is how the game draws a block (its sprites, faces and
shape inside its cell, read from the client jar); **`Movement/`** is how a player moves through blocks (the step
a player walks, climbs or falls, the walk and its grounds, the sprint jump, the eye's sight). Another game or another studio over the same game would
reuse it as it is.

**`Build` is what the studio builds over it and reads back, folded by what a file is for** (`A7`). Its
building folders come first.
**`Sketch/`** builds the ground a sketch states: the rasterizer, the build steps, solids, lofts, modifiers, the
enclosure and the places it lays, reading values only (a shape, a material, the symmetry as a `Geom.SymmetryFrame`).
`Pgm` references `Build`, so what joins the sketch to the intent (room shapes, wool doors, the sketch checks and
measures) stays in `Pgm/Sketch`.
**`Stamping/`** writes structures into a world (rooms, cubes, objectives, chests, signs, markers, the claim each
one records); **`Houses/`** is the building family (the plan, the style, the presets, the stamper, windows,
roofs, wing joints); **`Painting/`** is the terrain painter and its profile, theme, recipe and material-word
family; **`Dressing/`** places trees, boulders and strokes and writes the dressing report beside a built world;
**`Library/`** is the seed folder.

Its reading folders follow. **`Scan/`** reads a built world back against what the studio
laid (layers, features, monument slices, the runs a walk stands on); **`Render/`** and **`Views/`** draw the reads.

**`Suggest/`** reads a built world back into the plain facts a derivation needs, blocks by position and the
signs, armour stands and wool-bearing item frames that carry an author's words. What those facts *mean* is
`Analysis/Suggest/`, because a derivation does not belong beside the format it happened to be read out of.

The block vocabulary folder is `Palette/` because `Blocks.cs` declares a class called `Blocks`, and a
namespace of that name shadows it: `Blocks.Gravel` stops compiling the moment `PgmStudio.Minecraft.Blocks`
exists as a namespace. A folder name is a namespace, so it competes with every type name in the project.

## 4. Seven representations of "a map"

There is no single map model, and there should not be: each of these is correct for one stage of the pipeline.
The friction is that their names do not announce the order they come in.

| # | Representation | Lives in | Is |
|---|---|---|---|
| 1 | `BoardModel` | `Pgm/Plan` | the coarse cell grid, the composer's working document; never stored |
| 2 | `SketchLayout` (`sketch_layout_json`) | `Build/Sketch` | the real geometry at block resolution — the **sketch** tool's document |
| 3 | `MapIntent` (`map_intent_json`) | `Intent/Match` | what the author *wants*: teams, spawns, objectives, regions — the **configure** tool's input |
| 4 | `MapXml` + entities | `Domain/MapModel.cs` | what a finished map *is*, parsed and typed |
| 5 | the `Dict` doc (`xml_data.json`) | `Pgm/JsonTree.cs` | the loose `Dictionary<string, object?>` tree — the round-trip currency the **edit** tool patches |
| 6 | `*Row` POCOs (40 tables) | `Data/Schema/Entities.cs` | the relational shape — the hybrid persistence model |
| 7 | wire DTOs | `Contracts/*.cs` | what crosses `/api` to the client |

**Two decisions shape representation 6, and both are about what deserves a column.** The map contract is
persisted **hybrid**: real tables with foreign keys for the entities that get listed, queried and edited —
map, team, region, filter, wool, monument, spawn, apply_rule, kit — and JSON columns for the polymorphic
leaves, a region's or filter's type-specific parameters and an apply-rule's event map, where a column per
variant would be a schema per type. Block data splits the same way by volume rather than by shape: the small
**feature** parquet becomes relational rows (`wool_block`, `resource_block`, `chest_item`, `spawner`,
`segment`), while the raw `layer.parquet` — around 7,700 rows for a single map — stays a regenerable
cached artifact in a `map_artifact` blob rather than a row per block. `PgmStudio.Import` replays parquet into
those rows, so migrating an existing map needs no world re-scan; only importing a new one does.

Every artifact — the cached layer, the detected islands, the scan configuration, the authoring intent, the
sketch and plan blobs, the editor's region drafts — is one row keyed by `(map_id, kind)`, and one store keyed
on that kind answers for all of them: `Data/Map/MapArtifactStore.cs` is the only place the table is queried.
A caller asks for bytes, for a deserialized document, or for the artifact's mere presence — which is what
"is this map intent-authored / sketch-origin / scanned" each reduce to. What stays per-kind is only what
genuinely differs: the type a blob deserializes to, and the default a map with no such artifact reads as.

The flow between them is the one `docs/tools/flow.md` describes from the map's side:

```
 BoardModel ──BoardCompiler──> sketch_layout_json ─┬─SketchRasterizer──> world geometry ──> Anvil world
                             + map_intent_json   │
                                                 └──Generators──> Dict doc ──MapWriter──> rows ──> MariaDB
 map.xml ──MapParser──> MapXml ──Serializer──> Dict doc ──┘                    │
                                       ▲                                       └──> DTOs ──> Client
                                       └── patched in place by Pgm/Editing/*
```

Each tool owns one authoring document — plan, sketch, intent — and all of them converge on the **Dict doc →
codec → rows** spine.

### 4a. The codec — `XML ⇄ MapXml ⇄ Dict`

The machinery between representations 4 and 5 sits flat at the `Pgm` root, because it *is* that half of the
project's charter. Every file is a pure function over the three forms.

| File | Role | Entry | Direction |
|---|---|---|---|
| `MapParser` | the top-level parser; orchestrates the two registry parsers and gates what is supported | `Parse(path)` / `ParseXmlString(xml)` → `MapXml` | XML → domain |
| `RegionParser` | `<regions>` → a flat `Region` registry plus apply-rules; synthetic ids for anonymous regions | `ParseRegionsElem` → `(regions, applyRules)` | XML → domain |
| `FilterParser` | `<filters>` → a flat `Filter` registry; seeds `never`/`always` | `ParseFiltersElem` → `filters` | XML → domain |
| `Xml` | internal XElement / attribute / text / coordinate helpers | (internal) | — |
| `IncludeLibrary` | resolves `<include>` against the server's includes directory | | XML → XML |
| `Serializer` | domain → the JSON tree, plus single-entity encoders for the importer | `ToDict(MapXml)` → `Dict` | domain → Dict |
| `Deserializer` | the inverse | `FromDict(Dict)` → `MapXml` | Dict → domain |
| `XmlWriter` | domain → PGM `map.xml`, with top-level/inline-ref logic and synthetic-id elision | `ToXml(MapXml)` → `string` | domain → XML |
| `JsonTree` | JSON string → tree, and structural tree comparison | `FromJson`/`FromJsonLenient`; `DeepEquals`/`Canonical`/`DiffKeys` | Dict utility |
| `RegionBoundsDeriver` | recomputes derived `bounds_2d` for compound and transform regions after a DB rebuild | `Derive(registry)` | Dict-read helper |
| `MapValidity` | the rules a map must satisfy to export | | over the domain |
| `UnsupportedMapException` | the refusal `MapParser` raises — proto floor, modern world, unread objective module, unreadable shop | | — |

**Who drives it:** `Import` (parse and serialize at ingest, then `FromJson` → rows), `Data/Map/MapReader`
(`ToDict` plus `RegionBoundsDeriver` to rebuild the doc for the editor), `Data/Map/MapWriter` (`FromDict` on
save), `Api/MapXmlEndpoint` (`FromDict` + `XmlWriter` for export), `Api/WriteEndpoints` (`FromJson` on posted
edits), and the round-trip harness. `JsonTree`'s comparison half is verification — the importer's drift check
and the harness; its `FromJson` is the production codec.

## 5. Per-project verdict

| Project | Verdict | What it needs |
|---|---|---|
| `Geom` | **Exemplary.** Zero project references and every consumer can take it — the model the others are measured against. Its growth is the right kind: `Algorithms/`, `Relief/`, `Render/` are all pure. | none |
| `Domain` | **Earns its place**, now as the shared-rule leaf as much as the entity one (§2). | a header line saying so |
| `Contracts` | **Earns its place** — the only model project `Client` can see. | a header line distinguishing it from `Domain` |
| `World` | **New and small.** The build record both `Pgm` and `Build` write, below both. | none |
| `Vocabulary` | **Earns its place** — the only leaf a gate below `Api`, the HTTP surface and the client all reach, which is what one finding shape and one spelling of each word require. | none |
| `Migrations` | **Clean** — one file per migration, in order. | none |
| `Minecraft` | **Pure.** What the game fixes, four folders, `Geom` its only reference (§3). | none |
| `Build` | **Folded (`A7`).** Folders by what a file is for (§3). | the reads move out with the measures and statements |
| `Import` | **Clean, identity blurred.** It is parquet→relational replay; it is *not* the world scan, which lives in `Data/Features/WorldFeatureWriter`. | the distinction stated in its own header |
| `Pgm` | **Two charters in one project** (§3). Both halves are internally well-shaped. | the split decision, §7.1 |
| `Analysis` | **Right internal shape** — `Region/`, `Layer/`, `Playability/`, `Footprint/`, `Suggest/`. | none |
| `Data` | **Right internal shape** — `Schema/`, `Map/`, `Features/`, and since then `Theme/` and `Plan/` for the library and plan stores. | none |
| `Export` | **New (`B119`), flat and small.** Seven files — the world builder, the destroy/core/wool scope readers, and the `map.xml` composer — with no DB reference, so `Api` and a headless CLI reach it identically. | none yet; a fold if it grows the way `Minecraft` did |
| `Api` | **Acceptable for a composition root**, though 41 endpoint files and 21 services is where feature folders start to pay. | optional grouping |
| `Client` | **Well organized** — `Pages/` for routable pages, `Features/<Tool>/` for a tool's own bodies, `Components/` for the shared vocabulary, and 11 JS layers under `wwwroot/js/studio/`. | none |

## 6. `tools/` — drivers and dev harnesses

70 files, 18,365 lines — never on this map before, despite being larger than every `src/` project but `Pgm`.
It is not one thing: four are real `.csproj` projects the solution builds, most of the rest are single
file-based scripts `dotnet run` builds on demand, and three folders hold no code at all.

**Two project-based tools**, each a `ProjectReference` graph like any `src/` project and listed in
`PgmStudio.slnx`:

| Tool | References | Is |
|---|---|---|
| `PgmStudio.CodeCheck` | `Vocabulary` | the one checker of the code's structure: one index of the repository, the writing, geometry, kernel, homes, writers, twins and moves rules, their debt lists under `tools/debts/`, and the verbs `trace`, `check` and `gate`; tested by `tests/PgmStudio.CodeCheck.Tests` |
| `PgmStudio.RoundTrip` | `Pgm`, `Analysis`, `Build` | the corpus regression net (`--goldens`): the four map-level derivations over every corpus map, diffed against `corpus-goldens.json` |

**`Export` exists so the export path is reachable without the web host.** `WorldBuilder` and
`MapXmlComposer` sat inside `Api` until `B119`, which meant a script wanting to build a world carried
ASP.NET Core, FastEndpoints, the DB layer and the Blazor host to reach them. Cutting `Export` out is what
lets a file-based script link the real composition instead of growing a second copy of it — which is what
`tools/` had done, and what `B118` deleted.

**The rest are file-based scripts** — no `.csproj`, no solution entry, each a `.cs` file opening with
`#:project` directives that name the `src/` projects it needs and running as `dotnet run
tools/<folder>/<script>.cs`. **There are six, and the count is the point** (`CLAUDE.md`, *Investigation
stays local*): two gates over the composer in `compose/` (`fingerprints`,
`unit-fingerprint`), one in `deriver/` (`figure-check` gates `model.md`'s figures), and three
at the root: `seed-library`, an operational tool seeding a database from the library's seed folder without
starting the studio, `seed-trees`, the generator of that folder's `trees.json`, the one copy of the
showcase's trees, and `board-check`, the gate over the task board. A question about the code is a trace in
`PgmStudio.CodeCheck`, never a script here. `tools/build-scripts.sh` builds exactly these and its count is the check. A script
that is not re-run does not live here; the reading it took belongs in `docs/` or in the code, and the script
belongs in a scratchpad.

**`dotnet run <script>.cs` caches the built app keyed on the script**, so an unchanged script re-runs stale
`src/` output with no error — `rm -rf ~/.local/share/dotnet/runfile/<script>-*` before trusting a measurement
(`CLAUDE.md` *Traps*). And because none of them is in the solution, `dotnet build` at the root never compiles
one: a rename in `src/` leaves a script uncompilable while the solution stays green and nothing says so, which
is what `tools/build-scripts.sh` exists to catch (`B227`). Run it after moving anything a script names; it
retries a build once, because the shared folder produces the odd spurious NuGet failure and a gate that cries
wolf is not one.

**One folder is the server, not the studio**: `deploy/` — the shell scripts pgmstudio.de deploys and admits
people with (`deploy.sh`, `autodeploy.sh`, `invite.sh`, `install.sh`), the timer that runs them, and the
unit, Caddyfile and environment the machine was set up from. Nothing builds it; `docs/deployment.md` is what
it is for.

**Fixtures are not here.** The board documents the tests read live in `tests/fixtures/boards/`, each named
for what it fixes. A board is a sketch, its `.layout.json` and `.intent.json`, and the terms, the export and the
API read it as one. A `.plan.json` beside it is the composer's working document for the same board, read only by
the composer's and the compiler's own tests, and every sketch the compiler writes is held to its plan by
`BoardSeedGoldenTests`. A board small enough to state in a test is written inline in that test; only a board too
large for that, or one several tests share, is a file.

The bar is the same one the scripts face, asked the other way: a fixture stays if it is **read** and could not
be produced again. A capture taken to look at once is investigation like any other, and a corpus nothing in
the repo reads belongs beside the corpus repositories rather than inside this one.

## 7. Open decisions

**7.1 — Should the layout generator be its own project?** `Compose/`, `Evaluate/`, `Shapes/`, `Derive/` and
`Plan/` never touch `map.xml` — they are the larger half of `Pgm` by every count in §3 — and they reference
only `Domain` and `Geom`, so `PgmStudio.Compose` would add no dependency edge; the split is free in graph
terms. What it would buy is
that `Pgm`'s charter sentence becomes true again and the generator's own dependencies become visible (today it
can reach the codec without anything noticing). What it costs is a rename across every citation and the
`BoardCompiler` seam sitting on a boundary rather than inside one. **Recommendation: split it when the
generator next needs a structural change**, not as a standalone refactor.

**7.2 — `MapIntent` has its own project, `Intent`.** The intent is what an author *wants*, and the criteria judge a
built world against it, so it sits below `Criteria` and `Build` and above `Geom`, `World` and `Vocabulary`. It
reaches `World` for the piece id alone. `Pgm` writes `map.xml` from it and keeps no copy of its records.

**7.3 — Rename `Contracts`?** The name reads generic, but it is the correct API term and it is the one model
project `Client` can see. **Recommendation: keep it**, with a header comment separating it from `Domain`. A
rename is churn across every endpoint for no boundary change.

**7.4 — The intent contract is stringly typed.** The Configure client builds a loose `JsonObject`
(`AuthoringContext`, `Wizard.Intent`) and PUTs it; `AuthoringIntentEndpoints` deserializes into `MapIntent` by
camelCase convention. This is *why* `MapIntent` can live in `Pgm` without breaking `Client`'s leaf set, and it
is unchecked in both directions. If it bites, the fix is an intent DTO in `Contracts` shared by both sides;
until then it is a deliberate trade of safety for decoupling.

**7.5 — Two ingest pathways.** `Import` replays parquet → rows as a CLI and references neither `Build` nor
`Analysis`; `Data/Features/WorldFeatureWriter` scans an Anvil world → rows and pulls both, driven by `Api`. So
"how a world becomes rows" has two implementations. **Recommendation: leave it split.** `WorldFeatureWriter`
is DB-write-shaped and sits beside the rows it writes, and unifying would drag `Build` and `Analysis` into
the replay CLI for no boundary gain — a project-boundary refactor, not a fold.
