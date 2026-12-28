# Project structure — the package map, and where a piece of code belongs

A whole-board inventory: what each project is, what it may reach, and which parts have outgrown the shape they
were given. It answers one question — **do the project boundaries earn their keep, and which code is
mis-homed?** — and it is the companion to the code placement rule in `CLAUDE.md`: that is the rule, this is the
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
  Api  (composition root — refs Data · Import · Pgm · Analysis · Build · Contracts · Export · Migrations · Client)
   │
   ├── Client  ──> Contracts, Geom                       (Blazor WASM)
   ├── Import  ──> Data, Pgm, Contracts, Migrations      (rows ⇄ map document, and the ingest CLI)
   ├── Data    ──> Contracts, Build, Analysis
   ├── Render  ──> World, Minecraft, Geom, Fields        (every picture: the debug board, the eye scene, the isometric)
   ├── Export  ──> Build, Pgm, Criteria                   (the export path — world build + map.xml, no DB)
   ├── Pgm     ──> Geom, World, Intent, Vocabulary
   ├── Analysis──> Geom, Minecraft, Vocabulary
   ├── Criteria ──> Measures, Intent, World, Analysis    (what a built world is judged by: a subject, a named relation, a verdict)
   ├── Build   ──> Criteria, Measures, Intent, World, Minecraft, Geom, Fields (what the studio builds and reads in a world)
   ├── Measures ──> Geom, Vocabulary, World, Minecraft   (atomic measures over geometry and the build record)
   ├── Intent  ──> Geom, World, Vocabulary               (what a map is played for: teams, goals, regions, symmetry)
   ├── Minecraft ──> Geom                                (what the game fixes: the Anvil format, the blocks)
   ├── World   ──> Vocabulary                            (the build record: which step and thing laid each column)
   ├── Migrations ──> Build                              (the DB schema, and what carries stored rows forward)
   └── Contracts ──> Vocabulary                          (the words the DTOs are written in)

  Pure leaves (no project references):  Fields   Geom   Vocabulary
```

**A shape both halves of the studio need sits in `Geom`.** `BlockCuboid`, the 3-D block volume every goal, scan
region and stamped volume is, is read by the WASM client and by every project that lays or judges a block, and
`Geom` is the one leaf all of them reach.

**`Fields` holds numbers over coordinates.** `Noise/`, `Cells/`, `Grids/` and `Random/` take plain numbers and a seed and
answer a number or an index. The project knows no block and no shape.

**`Vocabulary` does the same for the words.** A `Finding` is raised by gates in `Build`, `Pgm`, `Analysis` and
`Export`, answered by `Api`, and rendered by the WASM client, so the record, the rule ids it cites and the reading
of a posted document sit in the leaf all of them reach (`Answer/`). `MaterialKind` is the value the editor, the
HTTP surface and the `style.kind` column must spell identically, and `Build`, which writes that value, cannot see
`Contracts`, so the closed word sets sit beside the record (`Words/`). `Contracts` keeps the DTOs and
takes the leaf as its one reference; `Client` still reaches nothing but `Contracts`, `Geom` and, through the
first, this. A DTO field marks the set it takes with `[WordSet(typeof(MaterialKind))]`, which is what puts
the words in the published schema without a second copy of them: the attribute names the declaring class and
the generator reads them off it.

The map's places document is the same case: `Pgm` reads it to find the ground a place holds and `Contracts` carries it
to the client, so `Place` and `PlacesDocument` live in `Vocabulary` and are deserialized by both, with no
record in `Pgm` mirroring the DTO.

**`World` holds the build record and the one writer of blocks.** `Commit.Write` sets a piece's blocks and appends the step
that says so. A `BuildStep` names its stage, its operation and its piece, with the blocks it laid, coloured and removed;
`WorldProvenance` is the list of them, answers who owns a block, and lists every piece that was placed with its placement
and the piece it belongs to. `RecordPlayback` sets those blocks again. `Commit/`, `Log/`, `Piece/` and `File/` hold the four. `World` sits below every project that
lays a block.

**`Export` added no edge and inverted none.** Every project it reaches (`Build`, `Pgm`, `Criteria`) was already reachable from `Api` — directly, or through `Data` — so the cut is free in graph terms:
`Api` reaches the same set of projects through one more hop, and the export path is reachable from a script
that wants it without the web host it would never start.

**Two constraints are what force the shape**, and they are the reason there appear to be "two model projects":

- **`Client` cannot see `Pgm` or `Intent`.** It is WASM and references only `Contracts` and `Geom`, so the
  wire DTOs have to live somewhere that does not drag the rest in. That somewhere is `Contracts`.
- **`Analysis` cannot see `Contracts`.** DTOs depending on analysis depending on DTOs is a cycle of intent, so
  anything `Analysis` *and* the client both need is forced into a true leaf. There are two, split by what they
  hold: `Geom` for the algorithms and the shapes measured in them, `Vocabulary` for the finding shape and the
  closed sets of words. The duplicated reflect/rotate is what the first prevents and the duplicated finding
  record is what the second does.

Both are checked by the `.csproj` files rather than by convention: `Analysis` has no `Contracts` reference and
`Client` has no `Pgm` reference.

## 2. The four kinds of project

| Kind | Projects | Charter |
|---|---|---|
| **Pure leaves** | `Fields`, `Geom`, `Vocabulary` (and `Contracts`, over `Vocabulary` alone) | number fields over coordinates · geometry algorithms and the shapes measured in them · the finding shape, the rule ids and the closed word sets · wire DTOs |
| **Format and domain logic** | `Pgm`, `Intent`, `Analysis`, `Minecraft`, `Measures`, `Build`, `Criteria` | the `map.xml` model, codec and edits · what a map is played for · NTS-backed derivations · what the game fixes (the Anvil format, the blocks, their textures) · atomic measures over geometry and the build record, each way and value once in one catalogue · what the studio builds and reads in a world · the criteria a built world is judged by, each naming one relation of the catalogue |
| **Persistence and ingest** | `Data`, `Migrations`, `Import` | rows, repositories and stores · the DB schema · the map document read from and written to rows, and the parquet→relational CLI |
| **The export path** | `Export` | a built world → `map.xml`, its checks, its files and its pictures, DB-free — what every driver needs and nothing else |
| **Presentation** | `Client`, `Api` | the Blazor UI · the FastEndpoints composition root |

**What a map *is* has no project of its own.** The parsed `map.xml` (`MapModel`, `Region`, `Filter`) is `Pgm/Read/`,
because the reader answers it and the writer takes it. What the author states (a room's frame, its doors and wings, a
goal's defaults and footprint) is `Intent/`. Which block a material name means is `Minecraft/Blocks/`, and the closed
word lists are `Vocabulary/Words/`.

## 3. The folders of each project

**The table below is read off the tree, not typed.** `tools/census.sh` writes it and `tools/census.sh --check` fails
when it is stale. It names the top-level folders of each project and holds no counts, since those change with nearly
every pull request. `tools/census.sh --sizes` prints files, lines and what each folder holds, recursively.

<!-- census: generated by tools/census.sh -->
| Project | Folders |
|---|---|
| `Analysis` | `Playability/` · `Scan/` · `Suggest/` |
| `Api` | `Access/` · `Endpoints/` · `Http/` · `Services/` |
| `Build` | `Brushes/` · `Builder/` · `Change/` · `Composition/` · `Lay/` · `Masks/` · `Overlay/` · `Paint/` · `Place/` · `Reading/` · `Recipes/` · `Render/` · `Solve/` |
| `Client` | `Components/` · `Features/` · `Layout/` · `Models/` · `Pages/` |
| `Contracts` | flat |
| `Criteria` | `Blocks/` · `Goals/` · `Ground/` · `Judging/` · `Layout/` · `Pieces/` · `Zones/` |
| `Data` | `Access/` · `Compose/` · `Features/` · `Map/` · `Schema/` · `Theme/` |
| `Export` | `Authors/` · `Files/` · `Request/` |
| `Fields` | `Cells/` · `Grids/` · `Noise/` · `Random/` |
| `Geom` | `Alignment/` · `Atoms/` · `Combined/` · `Frame/` · `Raster/` · `Relation/` · `Shapes/` |
| `Import` | flat |
| `Intent` | `Match/` · `Objectives/` · `Regions/` · `Symmetry/` |
| `Measures` | `Cover/` · `Distance/` · `Extent/` · `HeightDifference/` · `Relations/` · `Sight/` · `Space/` |
| `Migrations` | `Migrations/` |
| `Minecraft` | `Anvil/` · `Blocks/` · `Movement/` |
| `Pgm` | `Check/` · `Edit/` · `Read/` · `Write/` |
| `Render` | `Colour/` · `Debug/` · `Eye/` · `Grid/` · `Image/` · `Isometric/` |
| `Vocabulary` | `Answer/` · `Words/` · `Writing/` |
| `World` | `Commit/` · `File/` · `Log/` · `Piece/` |
<!-- /census -->

**`Pgm` is the `map.xml` codec and its edits.** `Read/` parses a map into the model it holds, `Write/` writes one from the intent,
`Edit/` patches a parsed document and `Check/` says whether a map is one the studio reads. The layout generator
is an author and stands in `Export/Authors/Composition/`.

**`Minecraft` holds what the game fixes and nothing the studio means.** It references `Geom` alone, so no map, team or goal can reach it. **`Anvil/`** reads and writes the world on disk and in
memory (regions, chunks, `level.dat`, the voxel world, the solid runs of a column); **`Palette/`** is the
block vocabulary (ids, colours, variants, materials, families, geometry, roles, biomes and tints, and the items
a broken block drops that build nothing); **`Movement/`** is how a player moves through blocks (the step
a player walks, climbs or falls, the walk and its grounds, the sprint jump, the eye's sight). Another game or another studio over the same game would
reuse it as it is.

**`Render` draws every picture and lays no block.** It takes a finished world or plain columns and references no project
that builds or judges, so a caller builds first. **`Debug/`** is the flat board and its mosaic; **`Eye/`** is the camera
scene, the library's picture of a building and the sprites and shapes of blocks from the client jar; **`Isometric/`**
is the view from a corner and the X-ray. **`Colour/`** works out the colour a block shows in its biome, **`Grid/`** draws
the small block pictures of the library, and **`Image/`** reads and writes a PNG and sets text on it.

**`Build` is what the studio builds over it and reads back, folded by what a file is for** (`A7`). Its
building folders come first.
**`Lay/`** lays the ground a sketch states as layers of columns: the rasterizer (`SketchRasterizer`), solids, lofts, the
enclosures and the stages of the ground. `TerrainBuilder` writes it into a world. **`Change/`** moves the laid ground by the
sketch's modifiers (`SketchTerraform`) and turns its soil. **`Solve/`** settles ground from what stands round it: the mesh
through a shape's points (`ShapeMesh`) and the fixes that even the laid ground out (`GroundFixes`).
**`Reading/`** turns a map's documents into its piece list (`PieceReader`, `ReaderTable`) and its
build options: room shapes, wool doors, the decoration document (`PlacedProp`, `DressingJson`), the themes and styles a layout states, the sketch checks and
their measures. `StagedGround` is the ground of a sketch after one of its moves. `BoardDeriver` reads islands, build zones and front lines off the ground a sketch states. `RoomPieces` reads the rooms and `EnclosureReader` the enclosures.
**`Builder/`** builds the world from what `Reading/` answers, stage by stage (`WorldBuilder`), and says
which operation builds which piece (`OperationTable`). **`Place/`** holds the chain every piece goes through: the recipe
catalogue, the site the operations read (`BuildSite`), the stamp with its placer, and the criteria asked of a seat.
**`Recipes/`** holds one folder for each feature, and the last word of a file says its step: `Settings` is what the feature
is told, `Site` reads the ground, `Recipe` builds the named parts, `Shapes` is the form of the body. Spawn pads and spawners
share `Pads/`, and the two cave rows share `Caves/`.
**`Composition/`** holds the forms: the shapes made of rectangles, their parts, the two emitters and the classifier. The
composer lays its boards out of them.
**`Recipes/Houses/`** is the building family (the plan, the style, the settled design, one builder per
part, windows, roofs, wing joints). **`Masks/`** holds the kinds of mask, their JSON form (`MaskJson`) and the one reader of it. **`Paint/`** is the terrain painter and its profile, theme, recipe and material-word
family;
**`Brushes/`** roughens a `Geom` shape with noise (boulder, blob, tunnel) for every feature that lays or cuts one;
**`Library/`** is the data a fresh library is seeded with, read by `Place/SeedFolder`.

`Reading/` also reads a built world back against what the studio laid: its columns by layer and the runs a walk
stands on (`LaidColumns`), and one layer alone (`WorldLayer`). **`Render/`** writes the reads as text.

**`Analysis/Scan/`** reads the chunks of an imported world into the plain facts a derivation needs (`WorldReader`): blocks by
position and the signs, armour stands and wool-bearing item frames that carry an author's words. The islands of its ground
(`IslandDetector`) and the regions of its map document (`RegionAuthoringEncoder`) are read there too. So are its
surfaces, segments, features and monument slices (`SurfaceExtractors`, `FeatureExtractors`,
`MonumentSliceExtractor`).
The folder reads blocks by hand: a world nobody recorded has no record to ask.

`Analysis/Suggest/` says what those facts mean: the goals, and the symmetry of the islands (`SymmetryDetector`).

The block vocabulary folder is `Palette/` because `Blocks.cs` declares a class called `Blocks`, and a
namespace of that name shadows it: `Blocks.Gravel` stops compiling the moment `PgmStudio.Minecraft.Blocks`
exists as a namespace. A folder name is a namespace, so it competes with every type name in the project.

## 4. Seven representations of "a map"

There is no single map model, and there should not be: each of these is correct for one stage of the pipeline.
The friction is that their names do not announce the order they come in.

| # | Representation | Lives in | Is |
|---|---|---|---|
| 1 | `BoardModel` | `Pgm/Plan` | the coarse cell grid, the composer's working document; never stored |
| 2 | `SketchLayout` (`sketch_layout_json`) | `Build/Reading` | the real geometry at block resolution — the **sketch** tool's document |
| 3 | `MapIntent` (`map_intent_json`) | `Intent/Match` | what the author *wants*: teams, spawns, goals, regions — the **configure** tool's input |
| 4 | `MapXml` + entities | `Pgm/Read/MapModel.cs` | what a finished map *is*, parsed and typed |
| 5 | the `Dict` doc (`xml_data.json`) | `Pgm/Read/JsonTree.cs` | the loose `Dictionary<string, object?>` tree — the round-trip currency the **edit** tool patches |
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
ComposedBoard ─ComposedSketch─> sketch_layout_json ─┬─SketchRasterizer──> world geometry ──> Anvil world
                             + map_intent_json   │
                                                 └──Generators──> Dict doc ──MapWriter──> rows ──> MariaDB
 map.xml ──MapParser──> MapXml ──Serializer──> Dict doc ──┘                    │
                                       ▲                                       └──> DTOs ──> Client
                                       └── patched in place by Pgm/Edit/*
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
| `UnsupportedMapException` | the refusal `MapParser` raises — proto floor, modern world, unread goal module, unreadable shop | | — |

**Who drives it:** `Import` (parse and serialize at ingest, then `FromJson` → rows), `Import/MapReader`
(`ToDict` plus `RegionBoundsDeriver` to rebuild the doc for the editor), `Import/MapWriter` (`FromDict` on
save), `Api/MapXmlEndpoint` (`FromDict` + `XmlWriter` for export), `Api/WriteEndpoints` (`FromJson` on posted
edits), and the round-trip harness. `JsonTree`'s comparison half is verification — the importer's drift check
and the harness; its `FromJson` is the production codec.

## 5. Per-project verdict

| Project | Verdict | What it needs |
|---|---|---|
| `Geom` | **Exemplary.** It references no project and every consumer can take it, the model the others are measured against. | none |
| `Contracts` | **Earns its place** — the only model project `Client` can see. | none |
| `World` | **New and small.** The build record both `Pgm` and `Build` write, below both. | none |
| `Vocabulary` | **Earns its place** — the only leaf a gate below `Api`, the HTTP surface and the client all reach, which is what one finding shape and one spelling of each word require. | none |
| `Migrations` | **Clean** — one file per migration, in order. | none |
| `Minecraft` | **Pure.** What the game fixes, three folders, `Geom` its only reference (§3). | none |
| `Build` | **Folded (`A7`).** Folders by what a file is for (§3). | the reads move out with the measures and statements |
| `Import` | **Where the codec meets the rows.** `MapReader` and `MapWriter` turn a map's rows into its document and back, `MapImporter` replays parquet into rows, and the world scan is `Data/Features/WorldFeatureWriter`. | none |
| `Pgm` | **One charter** (§3): the `map.xml` model, its reading, writing, editing and checking. | none |
| `Analysis` | **Two folders and one to sort.** `Scan/` reads a world the studio did not build and the map document beside it, `Suggest/` proposes goals and the symmetry from that. | `Playability/` finds its homes |
| `Data` | **Right internal shape** — `Schema/`, `Map/`, `Features/`, and since then `Theme/` and `Plan/` for the library and plan stores. | none |
| `Export` | **Three folders.** `Authors/` holds the composer and the refinement, which write the documents of a map before a reader reads them. `Request/` holds the way from the documents to an answer: the kept build, the walk, the criteria of the finished map, and the views and texts read off a built world. `Files/` holds the `map.xml`, its checks and credits, and the world folder. No DB reference, so `Api` and a headless CLI reach it identically. The world builder is `Build/Builder`. | none |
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
| `PgmStudio.CodeCheck` | `Vocabulary` | the one checker of the code's structure: one index of the repository, the writing, geometry, kernel, homes, writers, readings, twins and moves rules, their debt lists under `tools/debts/`, and the verbs `trace`, `check`, `gate` and `readings`, which lists every reading of the map with its question; tested by `tests/PgmStudio.CodeCheck.Tests` |
| `PgmStudio.RoundTrip` | `Pgm`, `Analysis`, `Build` | the corpus regression net (`--goldens`): the four map-level derivations over every corpus map, diffed against `corpus-goldens.json` |

**`Export` exists so the export path is reachable without the web host.** `WorldBuilder` and
`MapXmlFile` sat inside `Api` until `B119`, which meant a script wanting to build a world carried
ASP.NET Core, FastEndpoints, the DB layer and the Blazor host to reach them. The builder has since moved on to
`Build/Builder`, so a script that needs no `map.xml` references `Build` alone. Cutting `Export` out is what
lets a file-based script link the real composition instead of growing a second copy of it — which is what
`tools/` had done, and what `B118` deleted.

**The rest are file-based scripts** — no `.csproj`, no solution entry, each a `.cs` file opening with
`#:project` directives that name the `src/` projects it needs and running as `dotnet run
tools/<folder>/<script>.cs`. **There are six, and the count is the point** (a script that
answers one question stays out): two gates over the composer in `compose/` (`fingerprints`,
`unit-fingerprint`), one in `deriver/` (`figure-check` gates `model.md`'s figures), and three
at the root: `seed-library`, an operational tool seeding a database from the library's seed folder without
starting the studio, `seed-trees`, the generator of that folder's `trees.json`, the one copy of the
showcase's trees, and `board-check`, the gate over the task board. A question about the code is a trace in
`PgmStudio.CodeCheck`, never a script here. `tools/build-scripts.sh` builds exactly these and its count is the check. A script
that is not re-run does not live here; the reading it took belongs in `docs/` or in the code, and the script
belongs in a scratchpad.

**`dotnet run <script>.cs` caches the built app keyed on the script**, so an unchanged script re-runs stale
`src/` output with no error — `rm -rf ~/.local/share/dotnet/runfile/<script>-*` before trusting a measurement
(`CLAUDE.md`). And because none of them is in the solution, `dotnet build` at the root never compiles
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

**7.1 — The layout generator is `Export/Authors/Composition/`.** It writes a layout and an intent and builds nothing, so
it stands with the refinement, the other author. `Data` may not use `Export`: a library board is composed and judged by
`LibraryBoard`, `Data/Compose` keeps the rows and draws the picture, and `ComposedBoardLibrary` in `Import` fills the
library from both.

**7.2 — `MapIntent` has its own project, `Intent`.** The intent is what an author *wants*, and the criteria judge a
built world against it, so it sits below `Criteria` and `Build` and above `Geom`, `World` and `Vocabulary`. It
reaches `World` for the piece id alone. `Pgm` writes `map.xml` from it and keeps no copy of its records.

**7.3 — Rename `Contracts`?** The name reads generic, but it is the correct API term and it is the one model
project `Client` can see. **Recommendation: keep it**. A
rename is churn across every endpoint for no boundary change.

**7.4 — The intent contract is stringly typed.** The Configure client builds a loose `JsonObject`
(`AuthoringContext`, `Wizard.Intent`) and PUTs it; `AuthoringIntentEndpoints` deserializes into `MapIntent` by
camelCase convention. This is *why* `MapIntent` can live in `Intent` without breaking `Client`'s leaf set, and it
is unchecked in both directions. If it bites, the fix is an intent DTO in `Contracts` shared by both sides;
until then it is a deliberate trade of safety for decoupling.

**7.5 — Two ingest pathways.** `Import` replays parquet → rows as a CLI and references neither `Build` nor
`Analysis`; `Data/Features/WorldFeatureWriter` scans an Anvil world → rows and pulls both, driven by `Api`. So
"how a world becomes rows" has two implementations. **Recommendation: leave it split.** `WorldFeatureWriter`
is DB-write-shaped and sits beside the rows it writes, and unifying would drag `Build` and `Analysis` into
the replay CLI for no boundary gain — a project-boundary refactor, not a fold.
