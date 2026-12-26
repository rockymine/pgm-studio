# One system: bringing pgmvox into the studio

**Every rule, game piece and ground step a map depends on is C# in this repository, and this document is the
programme that makes it so.** pgmvox is the Python prototyping library in `pgm-studio-mapgen`
(`freeform/lib/pgmvox`). It holds a second, mostly untested copy of seven of the studio's concepts, so a fault
fixed in one comes back from the other; the roof stairs were fixed once in the studio and came back from pgmvox's
copy.

**The programme has one seam and one end state.** The seam splits the studio's build after the ground stage, so
the ground can come from more than one source while everything after it stays one code path. The end state has
the stepwise ground pgmvox proved written in C# as a second ground source, boards written as C# scripts, and
nothing canonical left in Python.

The design and every decision behind it are `pgm-studio-mapgen/freeform/lib/studies/dtm-plot/ARCHITECTURE.html`,
settled by the author on 3 December 2026. The faults it answers are the author's walk of seven pgmvox maps,
`maps-feedback.md` beside it, sorted into themes in `FEEDBACK-PLAN.md`. Where this document and those disagree on
the programme, the architecture page wins; where they disagree on what the studio does now, the code wins. The
open steps are tasks in `BACKLOG.md`, and the document expires when the last of
them drains.

## One system, one language

**pgmvox is called pgmvox, and its copies of studio concepts are deleted, not kept in step.** Several things in
`pgm-studio-mapgen/freeform/lib` share a loose name, so this document names each by its path.

| Name | Path | What it is |
|---|---|---|
| pgmvox | `freeform/lib/pgmvox` | the Python library: world, ground, surface, scenery, buildings, play pieces, reads; also seven C# scripts in `data/` that call the studio (about 22,700 lines in 91 files) |
| freeform boards | `freeform/lib/boards/*` | one folder per map, each a `gen.py` built by `pgmvox/run.py`, which also writes a `map.xml` |
| studies | `freeform/lib/studies/*` | experiments on one question each; `studies/dtm-plot` is the stepwise work and the source of the seven walked maps |
| stepwise pipeline | `pgmvox/ground/stepwise` | road, flats, lofts, mesh, caves and rocks in order, on a volume with a stage id per voxel; used only by `studies/dtm-plot`, and writes neither a world folder nor a `map.xml` (about 3,200 lines) |
| layer-document pipeline | `pgmvox/document` | a second way to build a world inside pgmvox, from a layer document; one board and one example use it |

**A concept has one owner, and for every concept a map depends on that owner is the studio.** The copies below are
the ones the walk and the architecture page found. Each is deleted by the step of *The migration* that ports or
replaces what it does, and a fixture script that pins a copy goes with the copy.

| Concept | Studio owner | pgmvox copy | Deleted at step |
|---|---|---|---|
| Column provenance | `WorldProvenance`, saved as `provenance.json` | `core/provenance.py`, never saved, derived from stage colours | 7 |
| Claims and stand-off | `GroundClaims`, `WorldProvenance`, the `DR` rules | `built/build.Claims`, `trees.claims`, `route_standoff` | 6 |
| Build marker, monuments, walls | `OutlineRecipe`, `StructureRecipes` | `objectives.build_marker`, three box builders, `map_ctw.defence_walls` | 5 |
| Houses and roofs | `HouseStamper`, `Houses.RoofField` | `built/build.house`, `hamlet`, its `RoofField`; pinned by `data/export_roofs.cs` | 6 |
| Landforms and modifiers | `Relief/Landforms`, the sketch's modifier stack | `ground/landform.py` | 6 |
| Slope | `SurfaceGradient` | `terrain.slope_deg`; pinned by `data/export_slopes.cs` | 6 |
| Layout rule numbers | the `LayoutRules` constants | `read/layout.py`, citing them by line number | 7 |
| Kit, drops, build rule, `map.xml` | `MapStandards`, `IntentGenerator`, `MapXmlFile` | `play/rules.py`, `play/mapxml.py` | 7 |

pgmvox also holds two pipelines, two half-turns and three box builders of its own, none of which is ported.

## The seam: one ground stage, many sources, one path after it

**The build is split after the ground, because the ground is where boards differ and the game pieces are where
they must agree.** A monument has to be a monument on every board, so everything from the first stamp onward is
one code path, and the ground stage is the only part with more than one implementation.

**The seam has landed.** `WorldBuilder.BuildOn` runs every stage of a `ReadMap`; its
`BuildGround` carries the solid span per cell and the ground's own history; `BuildOptions`
carries everything else the build reads of a map (room shells, symmetry, paint resolver, carves, props, kept-clear
cells, stack water, biome), so a ground source fills it or leaves it empty (`WE181`). `WorldFolder.Write` in
`PgmStudio.Export` writes the world folder for the export endpoint and a board script alike (`WE182`).
`docs/world-export/sketch-world-export.md` describes both.

**The sketch is the one ground source, and the lofted ground is stated in it (`D38`).** `BuildGround.OfSketch` lays
the sketch's layers and runs its modifier stack. The lofted ground — road, flats, lofts, crests, mesh, caves,
underground sections and water — becomes sketch shapes, two new fields and one new operation, as `WE224`
and `WE199` to `WE227`. A board is a stored sketch map; no hand-over, script route or stepwise Python stands
beside it (`WE211`).

**Three concerns have three owners.** The world build places blocks and records them. The XML composition projects
the intent and never reads blocks. A stamper builds one thing (a room, a house, a tree) and returns the
cells it placed, and the composition reads the positions the build used from the log (`Standing`).

**The order of ground steps is a process, not a template.** The record fixes what a step must report, never which
steps exist, how many or in which order: a board with no caves, three roads or lofts before flats is as valid as
any other. The checks on the ground test invariants, such as a step never cutting ground another step laid, and
never a shape.

**The stepwise ground reads places.** Every input of a stepwise board is already a named shape — a road as
a line of knots, a spawn as a point, a flat as a ring with a base height, a room as a box, an underground hall as a
ring with a floor — and the places document (`PUT /api/map/{slug}/places`) holds points, boxes, rings and lines. A
place gains an optional kind and an optional height and nothing else (`TS239`); loft frames, cover, openings and
tuning stay parameters of a step, in the board script, keyed by the place's id. A `StepwiseBoard` holds the
studio's own `Place`, which sits in `Vocabulary` so that `Pgm`, `Api` and the client read one type.

**No whole built world is ever turned.** The studio turns every element at its source — coordinates through
`PgmStudio.Geom.Fold`, play pieces through `SymmetryExpander`, sketch shapes and ground columns through
`SketchRasterizer`, props and houses through `Fold`, single blocks through `BlockGeometry.Turned` — and
`VoxelWorld` has no whole-world turn. The sketch copies ground columns to each image through
`Fold.ImageCell`; raw ground has no facing, and everything with a facing is placed after the seam by code that
already turns it.

**An uploaded world is never built on: it gets XML only.** A world uploaded with its `map.xml` has the `map.xml`
composed and the world returned as it came, with nothing stamped, painted or dressed (`TC23`, parked). A map the
studio builds in full may take its ground from the stepwise source, and that is not an upload. No pgmvox-built
ground is handed to the engine, even for a while.

## The record and the claims

**One block has one owner, and the record keeps heights per step.** A grass block belongs to the vegetation step
or to the dressing step, never to both, and the record says which after the build. Because every entry keeps its
column spans with a floor and a top, a loft over a road, a cave under a flat and a tree on a ledge stay
distinguishable in one column, and "which step placed this block" has an answer for every block.

**`WorldProvenance` is the record.** It says what stands where when the build is done, so the last write wins, and
it is saved and read by every read of the world. `WorldProvenance.Steps` lists every stage of `BuildOn` in order
with, per column, the lowest and highest course it wrote, and a sketch's ground files its own history ahead of the
laid ground (`WE183`); a build replays to any stage and the stages render side by side (`WE194`). The paint stage
files, per layer and column, the theme, band and rule that decided its surface, and every path files the line it
ran and the courses it paved (`WE183`).

**The record is also the permission.** A thing holds a layer's ground at a column where its claim owns the ground's
top course or the course on it, and else where its claim stands over that ground; a path owns no block and keeps its ground clear by
its outline, and flora and clouds hold nothing. A piece placed later yields to what already holds its cell. `Overlaps.Share`
names the two exceptions: a house takes the paving it stands on, and flora grows on the water of a fluid.
`GroundClaims` is the dressing's view of that record, read at each layer's own ground, so two props on one ground meet
whatever layer name each states.

**What the dressing keeps bare is read from the record too.** A column whose top a stamp step laid is `KeepOut.Built`,
a column a drawn piece owns is `KeepOut.Piece`, and the two blocks round either are `KeepOut.Beside`. `Beside` is a
spacing for rocks, houses and props; ground cover grows there, and a fluid carves, fills and shores there. A
fluid also fills under and round a thing's own blocks, so a bridge keeps its river, and the thing keeps its blocks.

**A column can be owned by several things at once.** The record keeps every course a piece owns there
(`ColumnPiece.Courses`, a `CourseSet`), so a boulder under a tree's crown keeps its courses beside the crown's and
`WorldProvenance.StackAt` answers both. A course belongs to one piece only, the one that laid it last. The report of what each prop placed is read off
the record (`WorldProvenance.ColumnsOf`).

**Every prop is asked its criteria before a block of it is laid.** `PropCriteria` holds one list for trees, boulders,
objects, chests and stated houses: ground under every column of the foot, and how many columns the foot keeps from each
goal, room, door lane, house, road, fluid, rock and chest. `TreeCriteria` adds the spacing of two trees and the soil
under one, `SlopeCriteria` the angle a boulder lies on, and `LossCriteria` the blocks a prop loses to other pieces.
`PropChecks` hands the prop to `Asking.Stops`, which puts it into a copy of the build record and asks them there. The
finished map answers the same criteria again. Two orbit images on one trunk column are one tree.

**A drawn building is asked a part of the same list.** The columns of its walls need ground, and keep clear of every goal
and door lane (`PropCriteria.OfHouseWalls`). The columns of its walls and eaves keep clear of water, houses, spawn and
wool rooms, and chests (`OfHouseEaves`). The rest of the list is not asked of it.

**A distance looks at the courses the prop stands in.** A block over the top of the prop counts for nothing, and neither
does one with ground straight on top of it. A drawn object is the exception for every prop but a tree: its columns are
the region `drawn object`, which holds the deck of a tower at any height over the ground.

**A path stops short of a cave mouth because pgmvox's claim is blind to kind.** `pgmvox/scenery/finish.py`
`path_network` closes a column to paths when anything at all holds it, widens that by one block and by two round
every rock, and moves a path's end to the nearest open column; a cave mouth's apron is claimed, so the path ends
short by construction. The claim holds whole columns, ignores what holds them, and treats the place a path runs to
as an obstacle to it.

**The studio's claims are already kind-aware.** A building takes the paving it stands on and a rock may stand in water, so
the fault is in pgmvox's copy, not in the idea.

**Which kinds may overlap is stated by the criteria of each kind.** The table
reads as "the first, meeting the second"; "allowed at the edge" never means two owners, since the later thing takes
the blocks it replaces and the record says so.

| Pair | Rule | Owner of shared blocks | In the studio |
|---|---|---|---|
| Path and its destination: a cave mouth, a door, a monument platform, a spawn | allowed; the path runs onto it | the destination | half the width of the road touches it or the void at a build zone, `DR-END` (`WE209`), and covers no block of it |
| Path and house | allowed at the edge, forbidden inside | the house; no path paint under a footprint | a building takes the paving under it, `DR-CROSS` if it cuts a road; the criterion `path outside buildings` complains about paint inside a house |
| Path and boulder | allowed while two thirds of the path stay free | the boulder | landed; less is the complaint `road keeps its width` |
| Path and tree trunk | forbidden; a crown over a path is allowed | none | `DR-ROAD` |
| Path and water | forbidden without a bridge | none | forbidden |
| House and house, room, chest or water | forbidden, and one free column between the eaves and another house or room | none | `DR-CLAIM`, `DR-KEEP` |
| Boulder or stated object, and water | allowed | the boulder or the object | allowed |
| Tree and tree | no shared block and no touching faces | none | `DR-TOUCH` on each tree's columns and course spans |
| Anything but a path, and a cave mouth or a door | forbidden; an opening stays open | none | a carve skips only held courses (`WE209`) |
| Any prop and kept-clear ground: spawn, wool room, approach | forbidden; a path is not a prop and may cross it | none | `DR-KEEP` |

**A carve is held off the courses a stamp or a thing holds, read off the build record, never the whole column.**
An opening cut beside a wall stays open where the wall holds only the courses over it, and a wool room's or a
spawn's protection holds its whole column (`WE209`).

## One runner, and every walked fault a complaint first

**The reader answers for the stored documents.** `DocumentCheck.Play` holds what keeps a drawn board from an export,
`DocumentCheck.Statements` what is not built as stated, and `StatedIntent`, `MaterialCheck` and `PlacesCheck` refuse a
document before it is stored.

**What a build made is asked in two places.** `MapFileCheck` reads the composed map file, and the criteria judge the built
map and the walk over it. `ExportAnswer` holds what each said, one part per moment. Every check answers `Findings`
(`RP135`).

**The rules come from the code alone.** `GET /api/rules` is the live list and the only one, families
included, and the old rule argument is frozen as `docs/generator/rules-history.md` (`RP136`).
The duplicates the audit found are merged, and no rule speaks of a plan (`RP137`).

**Every part is asked.** `GET /findings` asks the stored documents. The export and the pre-flight ask the documents, the
map file and the built map through one call (`MapExport.Ask`). `BuildGround.OfSketch` asks `GroundChecks` once for every stage of the ground's
history, the family `GS` (`WE197`).

**A rule is added in one place.** Its id is a constant in a `*Rules` class with its `[Rule]`, summary and remarks;
a check beside its like returns it among its `Findings`; a test raises it by name. No caller changes, so
a rule added once runs on sketch boards and stepwise boards alike.

**A walked fault becomes a complaint, not a refusal.** It is listed and never blocks an export.

**Promoting a complaint to a refusal is the author's decision, per rule, through `RulePolicy`.** No rule is
promoted by the change that adds it.

**Every such rule cites the fault it came from.** The author remains the oracle for gameplay rules, and no rule is
invented from theory; a fault nobody walked is not a rule.

**The walk's faults map onto rule families the catalogue already has.** Of the twenty, two are rules that exist
but did not run on the pgmvox build: the wool monument (`OB34`) and the monument platform (`ST6`). The ids the rest take are minted by their tasks.

**Every studio build asks the objective rules.** The check of the map file (`MapFileCheck`) asks `OB34` and `EX9`, a spawn per team, of every
authored export, and two criteria read each monument's platform back off the built world (`ST6`).

| Fault from the walk | Family | Task |
|---|---|---|
| tree blocks overlap or touch faces | `DR` (`DR-CLAIM` on blocks) | `WE185` |
| bedrock under void; nothing at y 0 under floating ground; a defence wall under a roof | `EZ6`, `EZ7`, `ST12`, criteria asked of every export | `WE186`, landed |
| an underground section not enclosed in bedrock, or its bedrock in sight | the criteria `enclosure in bedrock` (`ST13`) and `bedrock hidden` | `WE186`, `WE207`, landed |
| a wool with no wool monument; a monument with no platform; no spawn per team in the `map.xml` | `OB34`, `EX9`, `ST6` on every export | `WE187`, landed |
| houses cut or colliding; boulders filling only air or cut later (landed, `DR-CUT` on the whole stamp); a path ending nowhere (landed, `DR-END`); cave mouths closed or a cave with one exit; no void beside a lane (landed, `LN7`); wool-room entrances too close; snow on trees or stacked over 2; glowstone, a dirt and cobble checker floor (landed, `HS23`, `HS24`), no pillars at corners; asymmetric interiors | `DR`, `SK`, `LN`, `WL`, `PT`, `HS`, `WX` | `WE188` |

**Bedrock has three kinds, so the walk's bedrock rules do not conflict with amendment 29.** A floor lies under
ground and never under void; a defence wall stands on an open-air approach, about twelve blocks before a wool room;
an underground section is walled and roofed in bedrock with one or two blocks of other material over it, so nobody
hides in the roof and digging shows at once. All three frame the build, so all three are `ST` and `EZ` rules and no
underground family is opened. All three are asked of every build; the enclosure is read from the sections the sketch's
ground names.

## How a step moves into the studio

**A pgmvox step is rewritten in C#, read once against the Python, and the Python is deleted in the same change.**
The comparison is an acceptance reading on one board, taken by the change and not committed as a test. A test that
asserts two languages agree keeps both alive, and two implementations with a test between them are still two.

**A step that draws noise is read against the Python statistically.** Its cell size, octaves, gain and seed are
explicit (D6), and a bitwise copy of numpy's generator is not worth having.

**A step lands where `CLAUDE.md`'s rule puts it.** A 2.5D operation over a heightfield goes in `Geom`, because the
client must reach it; an operation that writes blocks goes in `Minecraft`; what a map is played for goes in `Pgm`
and writes the intent; a word three parties spell goes in `Vocabulary`.

**The studio's existing concept keeps its name, and pgmvox's is renamed to it.** A house heading extends
`HouseStyle` and `PlacedProp`, a paint layer is a band stack with an area, and pgmvox's level is a layer (D16).

**A step reports one entry of the record.** It is a function of the world so far, the record so far and its own
parameters, and returns its name, what it read and the column spans it placed, each a column with a floor and a
top as `ColumnSegment` already has. pgmvox's lofts are the model: they sat on the blocks the first step laid
because they asked where the road and the flats were.

**A new idea starts as a function in one board's C# script.** A board is a C# script in `pgm-studio-mapgen` at
`specs/<slug>/`, beside the map's documents, that states its ground steps in order and runs with `dotnet run`; its
world goes to `maps/<mode>/<name>/`, where every world goes. The renders and reads per step are the studio's own.

**The second board that needs an idea moves it into the engine, with an ordinary test of what it does.** That is
pgmvox's own rule — a thing written twice belongs in the library — with one library instead of two.

**A board script finds the studio by a path relative to its own file.** The two repositories are sibling
checkouts, so a script in `specs/<slug>/` opens with
`#:project ../../../pgm-studio/src/PgmStudio.Export/PgmStudio.Export.csproj`; there is no machine path to
configure. A gate beside `pgm-studio-mapgen/tools/boards-check.py` that compiles every script under `specs/`
comes with step 5, since an engine rename can otherwise leave a board uncompilable with nothing saying so.

**The studio's `tools/` gets nothing new.** Map code is not studio code, and a probe stays in a scratchpad.

## What is ported from pgmvox

**The port list is fixed.** Each item was checked against the studio's `src` first, and an item the studio already
does is not ported again.

| Item | Studio | What is ported, and from where | Task |
|---|---|---|---|
| The stepwise loft ground | the loft, mesh and standing polyline shapes of the sketch | flats, lofts, crests and mesh from `pgmvox/ground/stepwise`: the rest of the ground stage | `WE201`, `WE202` |
| What hybrid maps need | a cave carver (`CaveCarver`), stacked layers and room stampers | underground halls and lanes with an outline, cover and openings (`stepwise/spaces.py`), stairs up into a room, and the bedrock enclosure | `WE204` to `WE207`, `WE186` |
| Undersides of floating land | `Build/Lay/Underside` | nothing; a layer's `underside` states it | — |
| Cumulus clouds in white glass | `CloudProp`, `CloudShapes` | the four puff shapes laid as lobe data, in white stained glass at the heart, light grey beneath and plain glass at the rim | — |
| Boulders | four forms, each parts of one boulder brush (`Geom.Boulder`), built by `BoulderRecipe` and placed by `PropOperations`; every rock laid at the slope's angle up to 45°, stray blocks pruned on every form; steeper ground is a face where `DR-STEEP` declines any boulder | the brush (`ground/arceon.py` `rock`, `icosphere_arceon`) and the laying (`stepwise/rocks.py` `lie_on`, `prune`) are ported; `arceon.py` stays until the stepwise Python goes | `WE191` |
| Snow | the `snow` stage (`SnowOverlay`) and the criteria `snow carried` and `snow shallow`; no crown snow | `terrain.smooth_snow` and the snow line of `lay`, as a finish step on ground only; crown snow only as a single layer | — |
| Paint by place | a paint rule held near a modifier or a place (`near.place`) | the same limit, by a place | — |
| Small-patch removal | the patch floor (`SurfacePatches`) | patches under about 12 columns dropped after the cut; on a stepwise board 186 pieces of dirt became 11 patches of nearly the same area | — |
| Paint and route records | landed | entries of the build record, so rocks and trees read where paint and paths went | `WE183` |
| Paint: slope bands, dipping beds, smoothed ground | `PaintRule`, `BedDip`, `SmoothedGround`, a slope read over a window | nothing | — |
| Houses: the jettied storey and its posts, the chimney, a heading | corner posts per storey (`Storey.Post`); timber bays a period apart (`Storey.Bays`, `WE175`) | an upper storey wider than the one below, the small chimney standing out of the roof, and a heading on a placed house | `WE177`, `WE178`, `WE180` |

**What is not ported.** pgmvox's houses and hamlets, its `map.xml` writer, its two half-turns, its landform copy and
the layer-document pipeline are not ported; houses and trees come from the studio's own stampers. The stacked-disc
clouds (flat discs at one height in a prop layer) and pgmvox's `cloud_deck` are the rejected kind. The roof fault is
the studio's own logic, already fixed, and is not a port item.

## The migration in seven steps

**The migration ends in one language, and Python is untouched until the step that replaces it.** Steps 1 to 4 are
studio work that helps the sketch boards at once; step 5 is the large one, and it has not been estimated: the
stepwise pipeline is about 3,200 lines of Python leaning on numpy and scipy for distance fields, masks and noise,
and where `PgmStudio.Geom` has no equivalent one is written.

**Every board's ground is the studio's.** The first was `map-snow-r8`, a stored sketch map built by the export,
and `map-hybrid-r5` is restated the same way, its underground section six polygons that enclose
(`docs/world-export/sketch-world-export.md`).

| Step | Built in the studio | Landed | Open | Deleted from Python |
|---|---|---|---|---|
| 1. The seam | `BuildOn`, `BuildGround`, `BuildOptions`; the world-folder writer in `Export` | `WE181`, `WE182` | — | nothing |
| 2. One record | stage entries with courses per column in `provenance.json`; the overlap table as data in the claim book, claims per span | the stage list and the ground's history, stage views (`WE183`, `WE194`); a boulder's edge on a road (`WE184`); paint and route entries (`WE183`); path paint inside a house, the criterion `path outside buildings` (`WE184`); a road's end, and a carve held off the courses a stamp holds (`WE209`) | — | nothing |
| 3. One check runner | one call that asks every check; every check answering `Findings`; the rules from code only | `MapExport.Ask` for the documents, the map file and the built map, called by the export and the pre-flight (`RP134`); `Findings` everywhere (`RP135`); `rules.md` frozen as history, families table generated (`RP136`); duplicates merged, the plan import retired (`RP137`); the ground checks asked per ground stage, `GS1` to `GS3` (`WE197`) | — | nothing |
| 4. The walked faults as rules | the faults above, each a complaint | `OB34`, `EX9` and `ST6` on every export (`WE187`) | `WE185`, `WE188` | nothing |
| 5. The lofted ground in the sketch | the lofted ground as sketch shapes (`D38` to `D44`): polylines and polygons for road, crest and flat, the loft and mesh shape types, the `enclose` operation; columns copied through `Fold.ImageCell`; boards as stored sketch maps | this document (`RP138`); places with a kind and a height (`TS239`); the one way in, the hand-over and the stepwise C# deleted (`WE211`) | the shapes, the operation and the ground checks (`WE224`, `WE199` to `WE227`) | `ground/stepwise`, `ground/arceon`, both half-turns, the second objectives world, `build_marker`, the three box builders, the wall copy, the `studies/dtm-plot` scripts |
| 6. The finish in C# | the port list's finish: the boulder brush, the jettied storey and the chimney | the boulder laid at the slope's angle (`WE191`); timber bays (`WE175`) | `WE177`, `WE178`, `WE180` | `scenery`, `surface`, `built`, `ground/landform.py` |
| 7. Archive | nothing | — | — | the rest of pgmvox — `play`, `read`, `core/provenance.py`, `document` and the seven scripts in `data/` — tagged and frozen with `freeform/lib/boards` |

## What happens to Python at the end

**pgmvox is archived at a tag once the stepwise ground and the finish it proved are in C#.** Nothing canonical stays
in Python.

**The freeform boards are not ported.** Their worlds are built already; they stay as built worlds, and
`freeform/lib/boards` is frozen with pgmvox.

**Only the HTTP clients remain.** `tools/drive.py` and a sketch board's `build-spec.py` drive the studio over HTTP
and hold no rule, no game piece and no ground step, so they are a copy of nothing.

## The sketch ground the stepwise ground stands beside

**The sketch's ground is shapes on layers, then a modifier stack, with painting apart (D17).** Eighteen modifiers
run in list order over the drawn shapes, each with an id, a mask, a mode and a seed; a shape follows, holds or rides
the stack (D18); the primitives are shapes whose bodies the column model reads as runs of blocks; a layer hangs an
underside; carves cut tunnels, chambers and shafts in the built world. `docs/tools/sketch.md` describes all of it,
and `M0086` carried every stored relief into modifiers (D20). Because every modifier has an id of its own, the
addressing work of `B264`, `WE28` and `TS64` retired unbuilt with that migration.

**The rest of D17–D23 settles a document the sketch does not have yet, and no step of this programme builds it.**
A schematic stands on a board as a recipe in the dressing document's registry, which a placement names by key. Placements of presets, schematics as documents of their own, a shape's
`on`, recipes (D22) and a mask's warp, rough, fray and lobes (D23) are not built.

## Two boards measured against pgmvox

**A lofted board is a stored sketch map, and the export builds it with nothing beside the layout.** pgmvox's
`map-snow-r8`, 94 by 236 under a half turn, is stated as one mesh polygon over the land, level polylines for the
road, two cliff feet and three crests, level polygons for five flats, a polyline with one frame for the middle and
eleven modifiers, and stands in `pgm-studio-mapgen` as `maps/dtm/map-snow-r8` beside its
`specs/map-snow-r8/build-spec.py`. Its build raises no `GS` finding. The mesh's stated points for the board's
edges stand on the outline's own columns every 3 blocks: a point 4 blocks past the outline leaves the derived
point of the edge in, and the land falls to its floor course there.

**Its ground was measured once against pgmvox's, top course by top course.** Of 22,184 columns 7,911 are equal,
6,509 one course apart, 3,323 two apart and 4,441 further, the studio 0.82 courses higher in the mean. The road
and its sides, the hamlet, the monument's flat, the plateau and the shelf stand within 2 courses on every column
but 2 of 2,132. The differences further than 2 lie where the two builds differ by rule: behind the spawn, where
pgmvox lets a flat aim at the board's edge; on the lakes' shores, where the studio brings ground down to
the water a block a block; in the pit, a bowl against pgmvox's rings of ledges; and on the ridges, whose rise
pgmvox lets fall along the line.

**An underground section is stated as polygons that enclose, and the export builds it with the rest.** pgmvox's
first hybrid board, `map-hybrid-r5`, 74 by 196 under a half turn, is stated as one mesh polygon over the land, a
polygon with a height at each corner for the ramp, four flats, six crests and the road taken over from places, one
`crater` with a `basin` of water in it, and six polygons stating `operation: enclose` for the section: the landing, the low lane, the
lane's step, the high lane, the crossing and the wool room, one enclosure under one roof at y 24 with the wool
room under a lower roof of its own at y 17. The landing
states the void the floor adds east of the forecourt, the void it holds back, the two west openings, the pillar's
core and the theme that lines the hall. It stands in
`pgm-studio-mapgen` as `maps/mixed/map-hybrid-r5` beside its `specs/map-hybrid-r5/build-spec.py`, and its build
raises no `GS` finding.

**Its ground is measured against pgmvox's, top course by top course.** Its crests are lines 1 block wide, as
pgmvox draws them. Against pgmvox's bare ground, the last stage of its stepwise build, 4,120 of the drawn half's
6,195 columns are equal, 1,753 one course apart, 268 two apart and 54 further. The flights, their cheek walls and
their flat entry plates stand where pgmvox's do. The largest patch of the 54 is x -2..1, z 22..28, 14 columns where the
road's west side rises up to 2 along its whole length and pgmvox's band rises 0 there (`TS245`), 6 courses at
(-2, 23); the land on the attackers' pit rim south of the crest along z 35 falls up to 4 lower than pgmvox's over
12 columns of x -37..-28, z 30..32. Against the hand-over world, which stands
pgmvox's houses, boulders and stone masses on that ground, every patch of 40 columns or more is one of those,
read with trees, plants and water left out:

| Column | Studio top course | Hand-over top course | Where |
|---|---|---|---|
| (1, 81) | 22 | 36 | a stone mass with boulders over the ramp, 205 columns |
| (27, 27) | 12 | 19 | boulders by the pond, 101 columns |
| (-14, 50) | 33 | 38 | boulders on the hill over the section, 75 columns |
| (27, 64) | 22 | 36 | a house east of the main road, 72 columns |
| (18, 89) | 24 | 34 | the spawn house, 64 columns |
| (29, 73) | 23 | 37 | the second house east of the main road, 55 columns |
| (7, 56) | 20 | 25 | a boulder south of the defenders' flat entry plate, 41 columns |

## The author's decisions

**Every decision is taken, and none is open.** The ids are stable: tasks, documents and code cite them.

| # | Decision | Answer |
|---|---|---|
| D1 | Port to C#, or run pgmvox as a service beside the studio | **C#, and one language.** Every rule, game piece and ground step a map depends on is C# in this repository; pgmvox's copies are deleted; a step moves with one acceptance reading and no parity test; at the end nothing canonical is in Python (3 December 2026) |
| D2 | Does the layer document replace the sketch, or stand beside it | **replace.** The sketch's ground became the modifier document, carried by the migration D20 describes |
| D3 | Where a beta runs | **nowhere.** A new ground document reaches the live studio when its migration has run clean in a dry run over every stored map |
| D4 | Which rules are hard, which a hint, which a measure | **hard:** valid XML and pieces, nothing built inside a house, a sensible goal, float and reach; **hint:** spacing, ground under a house, sketch overlaps, style; **measure:** walks, distances, gap widths, front lines (GO, WL, CT, LN, FR, MD) |
| D5 | The plan of places before the ground, or after it | **before.** It is cheap, needs no engine, and the planning step is what made the freeform boards' places good |
| D6 | The eight shape decisions (`INVENTORY.md` §5.6, P1–P8) | **the inventory's proposals as written:** names of places and paths, width as full width, units and one rounding step, noise as a statistical contract, every operation declaring its `mode`, its reads and writes, a seed per operation, symmetry stated once |
| D7 | When the programme starts, and in what order | **now, as the programme, in the seven steps of *The migration*** (3 December 2026). `B264`, `WE28` and `TS64` retired with `M0086` |
| D8 | Does the box plan stay a level beside the sketch | **no.** The sketch is the one document: play pieces are sketch objects writing the intent, places an annotation layer, the generator emits a sketch, and the Plan tool retires |
| D9 | What becomes of the stored plans | **kept, read-only, as history.** Each map's sketch and intent carry its play forward; nothing reads the plan again |
| D10 | Does `POST /plan/compile` stay as a converter from rectangles | **no** (3 December 2026). A map is stated as a layout and an intent, and the route is gone |
| D11 | Which of `pgm-studio-mapgen`'s plan-and-refinement specs move to sketch sources | **none.** They are experiments, frozen as they are; each keeps the layout and intent its import made |
| D12 | The order a map is made in | **idea, places, terraform with water and caves, layout, look, review, build, play review;** a map may also start from one section, its look fixed and reused as the rest grows round it |
| D13 | Play pieces in the sketch: where stored, what a drag moves, how named, what Configure keeps | **the intent is the one store and the sketch draws from it;** a drag moves the whole orbit; every piece has a stable id; imported maps keep Configure's detection flow |
| D14 | Where play pieces are placed in the sketch, and what a room can be drawn as | **Draw has a Ground and a Layout step, one board seen for two jobs.** Layout adds and deletes pieces, and a piece is picked, moved and turned from either step. A spawn or wool room placed over no ground brings a rectangle of ground the size of the room; a build zone and a water lane stand over the void and bring none; a goal, an iron cube or the observer over no ground is complained of. A spawn, a wool room, a build zone and a water lane are rectangles only, resized from an edge or a corner (`TS179`) |
| D15 | Where the places are drawn, what a place shows, where its versions live | **a Plan step of Draw before Ground,** laid out as Review's Cameras step. A place states what it holds and nothing more; what an agent has to say about it goes in its thread; its versions are changes in the map's one history, and Review draws the places as an overlay |
| D16 | What the things are called | **a layer** is where shapes sit; **a storey** is a building's floor and **a course** a wall's row; **a band** is one of a theme's block layers; **a modifier** is a terraform operation and **its mask** its area; **a recipe** is a group of modifiers with its paint and placements; **a placement** is a preset or schematic put at a spot |
| D17 | Which stages build a map's ground, and what is kept out of the terrain document | **shapes on layers, then modifiers, then placements, with painting apart.** Presets and schematics are documents of their own, referenced and never inlined; an agent's brush is a generator that outputs a schematic |
| D18 | How a shape meets the modifiers, and the order the stages run | **each shape follows, holds or rides,** ground following and primitives holding unless stated; shapes that follow or hold, then modifiers, then shapes `on` another, then shapes that ride, then placements on their surfaces |
| D19 | The stored format | **the sketch's document,** with a top, a bottom, `on`, the modifier relation and the primitives on every shape, a line's full width, one top-level `modifiers[]` and `placements[]`; a modifier's number may be a field expression, shown and not edited |
| D20 | What the migration keeps | **each stored statement goes to its nearest new form and the map's history says what changed;** no map is held to its old heights; every deployed map is archived in `pgm-studio-mapgen` first |
| D21 | Which rules caves and layers bring | **an isolated objective or spawn is refused;** everything else is a hint, an unreachable cave never a fault |
| D22 | What a combination of modifiers is | **a recipe,** a library row: its modifiers, the paint rules bound to its masks and its placements, placed, moved, turned and sized as one; it lays no blocks and no play pieces |
| D23 | Whether bending a mask's outline is a modifier or a parameter | **a setting of the mask:** warp, rough, fray and lobes change the distance it gives, so every modifier on that mask gets it |
| D24 | What a walked fault becomes | **a complaint,** listed and never blocking an export; promotion to a refusal is the author's per rule, through `RulePolicy`; every such rule cites its fault, and none is invented from theory |
| D25 | How the record and the claims relate | **one record:** a block has one owner, the record keeps heights per step, and what holds each column of ground is a claim of the step that took it; a later thing yields to it |
| D26 | What an uploaded world gets | **its `map.xml`, and nothing else:** its blocks are never changed (`TC23`) |
| D27 | What is ported from pgmvox | **the list in *What is ported from pgmvox*, fixed** |
| D28 | What pgmvox is called | **pgmvox** |
| D29 | Whether a pgmvox ground is handed to the engine meanwhile | **no.** No maps are made until the stepwise ground is in C# |
| D30 | Where boards live | **board scripts in `pgm-studio-mapgen/specs/<slug>/`, found by a relative `#:project` path to the sibling checkout; worlds in `maps/<mode>/<name>/`;** the studio's `tools/` gets nothing new |
| D31 | Where the rules are stated | **in code, once.** The live list is `GET /api/rules`, families included, `rules.md` is history, and tags are dropped |
| D32 | Whether a built world is turned | **no whole-world turn.** The stepwise ground fans its halves through `Symmetry`, and pgmvox's two half-turns go with the Python |
| D33 | Where bedrock's rules sit | **three kinds — floor, defence wall, enclosure of an underground section — and the enclosure stays in `ST` as `ST13`,** with no new family |
| D34 | What happens to duplicate rules | **removed:** `EX2` and `WX17` stay, `PL2` and `PL8` go, their ids never reused |
| D35 | How far a boulder may meet a path | **by one block at its edge,** the path staying passable |
| D36 | What a place gains for the stepwise ground | **an optional kind and an optional height, and nothing else;** step parameters stay in the board script |
| D37 | How steep a boulder may lie | **up to 45°;** steeper ground is a face, where `DR-STEEP` refuses it. On the seven walked maps 16 of the 19 rocks laid at the slope's angle sat at 0–41°, and the three over 45° (51°, 56°, 66°) would not be placed |
| D38 | Where the lofted ground is stated (4 December 2026; supersedes `D29` and the second ground source) | **in the sketch document, built by the sketch's ground stage.** No build-source type, no hand-over format and no finish document beside the layout; three hybrid maps built over a hand-over are the exception, and they become stored sketch maps |
| D39 | What the stepwise forms are in a sketch | **a road and a crest are polylines with `anchor_heights`, a flat is a polygon stating `level`, a loft is any of those with further `frames` (ordered), and the mesh is a polygon with `points` (unordered). No shape type is new.** A polygon with heights is a loft of one frame, so adding points to it makes a loft and no type changes A step is the build's word for laying one of them, never a document's |
| D40 | What an underground section is in a sketch | **a polygon with the operation `enclose`,** beside `add` and `subtract`: the floor's outline, height, cover and entries are stated and the build derives the air, the surround, the roof and the lips. A natural cave stays a carve |
| D41 | How the section's bedrock is delivered | **as shapes laid as bedrock,** one for each band and one for the roof slab, never as a paint stack with bedrock in it |
| D42 | How the section's walls are finished | **the team colour pattern as one band;** faces from pgmvox's grammar follow when walls are to be detailed |
| D43 | How the stage colours are shown | **a setting that is switched on and off:** one material for the blocks each stage laid, in place of the theme's paint |
| D44 | How the lofted ground moves (supersedes `D30` for boards) | **in one go.** A board is a stored sketch map and no script; the hand-over and the stepwise Python are deleted together |
| D45 | Who states a loft's frames | **the build derives them from a road's edge,** as pgmvox's first pass does and with its numbers; a road states that its sides are lofted |
| D46 | How a place and a shape meet | **a place is taken over as a shape.** An agent plans a map in places, and an approved place is written into the layout with its own points and heights; the two carry one format for that reason. The result is an ordinary shape, edited point by point and lofted by adding frames |
| D47 | Who lofts | **an API caller only.** The browser's sketch tool is a 2D editor for quick iteration and gets no control for frames; it draws a lofted shape's outline and keeps its frames as stated |
| D48 | Where a ground stage is recorded | **in the one build record, through the sketch's ground history;** the stepwise run frame is not a second record |
| D49 | How wide a road is laid | **as the sketch's polyline lays it.** The building plugin's band is not imitated; the loft keeps the plugin's point spacing as pgmvox reads it |
| D50 | What a cliff and a pit are | **a cliff is a loft of at most three points across, uneven along its line; a pit is a `crater` modifier over the mesh,** which the stack may move where a held shape is not moved. pgmvox's rows of equal ledges are not carried |
| D51 | Whether noise moves a shape | **a shape states it,** and a modifier fades in from held ground |
