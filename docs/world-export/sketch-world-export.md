# Sketch world-folder export

Sketch-originated maps have no real voxel world (their "world" is a synthetic `layer.parquet`). To ship a
playable PGM map, the studio synthesises a real Anvil world from the sketch column geometry
(`SketchRasterizer.RasterizeColumns`) + the authored `MapIntent`, and bundles it with `map.xml`.

**Delivery.** At the Configure export point (`GET /api/map/{slug}/export`, `MapExportEndpoint`), a
**sketch-origin** map returns a **ZIP** whose entries sit at its top — a world directory's own contents,
which is what a server is handed, so the archive unpacks into whatever folder the caller chose:

```
map.xml
map.png
level.dat
region/
  r.<x>.<z>.mca
```

**The folder is written by `WorldFolder.Write`** in `Export`: `map.xml`, `map.png` where there is a picture,
`level.dat`, and `region/` with the `.mca` files beside `provenance.json` and, when a piece dropped,
`dressing-report.json`. The endpoint zips the folder it writes; a board script that builds through
`WorldBuilder.BuildOn` keeps it as the world directory.

**`map.png` is the picture a PGM server lists the map by**, 290 × 246 pixels, an overview of the playing area
in the game's own block sprites (`MapPicture`). It is drawn by the eye `render/eye` draws with, from the kept
view the author marked as the map's picture or, where none is marked, from the whole board seen above the
middle of its long side, raised and framed on the built extent (`WorldViews.PictureOf`). A studio without the
sprites — where `render/eye` answers `RQ10` — exports the world without it, and the `RQ10` finding rides in
`Pgm-Warnings` as a complaint.

**Normal Configure-imported maps export XML only** (they already ship a real world). Sketch origin is detected
by the presence of the `sketch_layout_json` artifact (durable signal — `MapProgress.Sketch` advances to
`configure` on finish).

**Anvil format = the 1.8–1.12 *numeric* block format** the `AnvilRegion` reader already understands
(`Blocks`/`Data`/`Add` nibble-packed sections; matches the studio's supported range, proto ≥1.4.0 / pre-1.13).
The writer is the mirror of the reader.

**A build is a read and a loop.** `WorldBuilder.Build(layout, intent)` reads the documents into a `ReadMap` with
`PieceReader.Read` and hands it to `WorldBuilder.BuildOn`, which runs one stage after another in this order.

The **ground** comes first: every drawn shape, the rooms stating a height, the modifiers, the fixes and the parts of the
enclosures, as bedrock and stone.

The **game pieces** are the houses the spawn and wool rooms are, with their foundations and contents, the walls, the
iron cubes, the defence chests and entrance lines, the build-zone outline, the goals with their sky markers, the
control points, the flags, the score boxes and the spawner pads. Then come the **paint**, the **caves**, a step to
each carve and one to its decoration, the **fluids**, and **populate**: the roads, houses, chests, boulders, trees, objects and clouds the
decoration places, the plants and the snow its paint rules lay, the observer platform and the soil under all of it.

A `ReadMap` holds the intent with every team's side made, the ground as `BuildGround`, and the `BuildOptions`: the room
shells, the paint of every column (`MapPaint`), the carves, the pieces, the cells kept clear, the stack's water and the
biome field. The ground is solved whole while the map is read, so its columns, its moves and what its
checks (`GroundChecks`) say of them are known before a block is laid. `BuildGround.Of` takes solid runs no sketch drew.

**A map's documents become one piece list before the first block is laid.** `PieceReader.Read` copies
the intent's statements onto every team's side and runs `ReaderTable`, one row for each field a piece is stated in:
the document, the field, the piece words it becomes, whether the symmetry copies it, and the function that lists its
pieces. The intent states the game pieces. The layout states the ground, the themes, the carves, the pieces and the
biomes.

A `Piece` holds its id, where it stands, its parent, its library recipe and its settings, which the record file leaves
out. The rows stand in build order, so the list does too. Every step of the log names a piece of the list or a part of
one.

**A piece word names a recipe and an operation.** `RecipeCatalogue` states the settings types of each word, its size
or how the size is found, and whether it takes its colour from a team. The reader refuses a piece whose settings are
of another type. `OperationTable` states the stage a word is built in, the operation the log records, and the function
that builds it. A test holds both tables to the same words and the list to the stage order.

A chest has a row for each document that states one: the wall chest of the intent and the placed chest of the layout.
Every word has a row in the ground stage as well, because a sketch may draw a thing of any word in layers of its own.

**One loop builds the list.** `BuildLoop.Run` opens a stage in the log and runs the operation of each of its pieces on
the `BuildSite`; what the pieces read and write of the dressed ground is the `PlacedSoFar`.

**Every piece with a recipe is built by one method, `RecipeOperations.Lay`.** It reads and builds the piece and its
copies before one is laid, asks the `Asks` of the recipe whether they may stand, lays them and runs its `Notes`. They
stand together or not at all. A copy of a fluid or a house therefore reads ground no other copy has changed.

**Some statements run together.** The themes are painted together,
because a column's theme is found for the whole map at once. The ground is laid together too, since
each of its moves reads the ones before it. A new kind of piece is a row in each table and its function.

**A refusal ends the build at the close of its stage.** When the last piece of a stage is built, every criterion that
refuses a map is judged on the build so far (`StageEnd.At`). A criterion whose measure needs something not built yet
is judged later. The walk is one, and it is judged on the finished map.

**The author is told why the build ended.** `BuiltWorld.Ended` holds the stage and each failed judgement. The export
answers it as its refusal, `GET /api/map/{slug}/criteria` answers those findings alone, and every other read of the
world carries it under `warnings` and in `Pgm-Warnings`. An export that overrides refusals builds to the last stage.

**One function sets a block, and it appends one step to the log.** `Commit.Write` takes a piece and its blocks per
part, writes them into the world and appends a `BuildStep` to the `WorldProvenance`. Nothing else sets a block of the
map or appends a step; the checker's `writers-set-block` and `writers-append-step` rules hold that. A piece with one
block above or below the world is not laid at all, and the criterion `piece inside world` names it (`EX11`). A piece
whose parent is not built is left out too, and the build names both (`EX12`).

**Grass turns to dirt under what stands on it.** The soil is the last blocks the build changes. Under every full block
of a piece on the ground, grass, podzol or another surfacing block becomes dirt. Leaves and snow leave it as it is.
Each piece that stands on grass gets one step, a `change` that colours the blocks.

**A house keeps its inside and its doors empty.** `StampParts.KeptClear` names those parts, and a house or room clears
them when it is built, ground included. When another piece lays a block there later, the commit appends a `change` of
the house that takes the block out again. A chest, pad or door already there stays as it is.

**Some pieces may stand inside a house.** They are what belongs to the house, a chest, and every piece laid in the stage
of the game pieces. A boulder or object that would lose more than a third of its blocks to a house is not placed. A tree is
placed all the same, and `piece keeps its blocks` complains of what it lost. The
criterion `inside kept clear` complains of a foreign block that is there all the same.

**The build says that it did so.** One report, `grass turned to dirt`, names the count, the blocks and the pieces. It is
no complaint, since nobody controls where a pattern puts its grass. The criterion `surface one course` complains of
grass that a theme or a drawn shape buries, because that was stated and the material can be changed.

**A step says its stage, its operation, its piece and what it did to the blocks.** The stage is a `BuildStages` word:
ground, game pieces, paint, caves, fluids or populate. The operation is a `BuildOperations` word: lay, change, solve,
paint, overlay or place. `Laid` holds the blocks of each part, `Coloured` the standing blocks each part gave another
material, and `Removed` the blocks each part turned to air. A part that sets a block names it, id and data, so a part of
three materials is three parts of one name; a part that takes blocks away names none. A door of a house is read there: the cells of the part
`house/door`, laid or removed.

**Every solid block has one owner, the piece that laid it last.** A later step that lays a block takes it, a step that
removes one leaves it to nobody, and paint keeps the owner. A ground block belongs to the shape, modifier, fix or
enclosure part that laid it, and falling water is a piece as well. Ground cut away for a seated layer is removed
by the piece seated there.

**The piece `ground` owns the laid ground no move names.** That is the bedrock course put under a shape whose floor is 1.

**A read asks a place in space.** `WorldProvenance.BlockAt` answers a block's piece and part, the step that laid it and
the step that coloured it last. `StackAt` answers a column's pieces with their courses, `TopAt` the piece owning its
highest course, and `BlocksOf` every block of a piece or of one part. `After(step)` answers the record as it stood then,
and `With(candidate)` as it would stand with one more step.

**A sketch's ground arrives as moves.** `SketchRasterizer.GroundHistory` answers a `GroundMove` for the drawn layers
(`shapes`), each standing shape, each modifier that ran, the rooms, each run of a fix, the seated things and each part of
an enclosure, comparing the ground before and after (`docs/tools/sketch.md`, *What the rasterizer makes of it*).

**Every piece of the ground carries the moves it lays.** `GroundPieces.Split` shares the solved moves out before a block
is laid. Each `PieceMove` holds the courses one piece lays and takes away, and its turn among the moves of all pieces.
They stand in the settings of the piece (`GroundSettings`, and `EnclosureSettings` for an enclosure).
`GroundOperations.Ground` lays them by turn through the commit, one step each. `BuildGround.WholeMoves` puts them
together again for a reader of the whole ground.

**The log keeps what a shape drew where another one wins.** The first move holds every flat shape as it was drawn
(`GroundMove.Drawn`). Each lays its own courses as a step, and a subtract removes the courses of its half as a step.
Then the shape that holds a column at the end takes it back.

**Two things have no step of their own there.** A copy lays nothing its own shape already drew. A shape on the layers of a thing is not logged as
drawn, since the thing is still seated on the ground. A column that is empty in the finished ground keeps the steps
that laid it and took it away. A step of the ground keeps the move that laid it (`BuildStep.Move`), a repeated one
counted (`fix:corners #2`), which is what `from` and `to` name.

**The record plays back to the blocks.** `WorldProvenance.Played(through)` sets the blocks of the first steps in their
order, removals before what a step lays, into an empty world. Played to the end it is the built map block for block.
Biomes and what a chest holds are not in the record.

**The paint is a step for each theme and team image of a layer.** Its piece is `paint:<theme>#<image>`: a theme id the
layout names, the map default's id or `default`, or `material:<shape>` for a shape stating what it is made of. Its parts
are the bands, such as `surface`. A course the paint left stone is coloured by it too.

**Each paint rule is a step of its own, after the caves and the water.** Its piece is `paint:rule:<id>#<image>`. The
rules run in the order of the list, so a later one lies over an earlier one. A rule lays on the top of the ground of a
column, a river bed included, and on nothing another piece covers. Its `depth` ends at the first course that is no
ground of its own: a gap, or a shape stating its own material, which keeps it. A rule with a `patchFloor` leaves out
each connected patch of it with fewer columns. A rule `of` a house, tree, boulder, cloud or recipe is a step of
`paint:rule:<id>` over its blocks, laid after everything stands with every rule after it; the piece's record takes the
painted blocks, so it still stands whole. The floor inside a house's walls is recorded as `floor` whether a surface is laid over the foundation or not.

**A paint rule that lays into the air is a step of the last stage.** Its piece is `flora:<id>#<image>`, which owns its
blocks. `Growing` lays these rules one after the other over the finished map, and `Growing.Stands` holds what
Minecraft asks of each plant and of a snow layer.

**The biome is a step that holds no block.** `biome:biome#0` says that the map or a paint rule states a biome and that it was laid.
The biomes themselves are in the region files, one for each column.

**The record file holds the pieces and the steps and nothing else.** `pieces` lists every thing that was placed, in the
order it was laid (`WorldProvenance.Pieces`): its kind, unit and image, the column, turn and height it stands at, the
library recipe it was built from, what a house is used for as `use`, and the piece it belongs to as `parent`. A wool
monument and a spawn's iron cube belong to the house of their spawn, and a marker to its goal (`WorldProvenance.ChildrenOf`). The height is stored as the placement
states it: `over` the ground under the whole footprint, `each` over the ground of every column, or `at` a course. A
piece nothing placed, such as a drawn shape or a road, is in the list by its name alone. `steps` holds each step with its
stage, its operation, its piece by its place in the list, the move of a ground step as `move`, and the blocks it laid,
coloured and removed as runs along each row. A part that sets a block holds it as `block`, id then data; a file written
before that reads without.

A path drawn as a line also holds that line, a list of points and half its width in map coordinates (`line`). A path owns no
block. The courses it still paves are the ones it was the last to colour, so two
paths crossing on one block give it to the later. A block a clipped piece did not land is the decoration's too
(`DressingPlacement.Clips`).

**A build can be read as it stood after any of its stages.** `StagedWorld.At(built, layout, stage)` plays the record of the
finished build up to the last step of the stage (`RecordStages.Through`), so no stage is built again. A name is a stage, one
carve as `carve:<id>`, or a move of the ground. A stage that changed nothing reads as
the one before it. The record holds no biome and no chest contents, so both come from the finished map. A build a refusal
ended has its stages up to the one it ended after (`StagedWorld.Reached`).

**The ground of an earlier stage names the layers again.** The record knows which piece owns a block, and
`StagedGround.ColumnsOf` puts each course on the layer that piece is drawn on. What a modifier or a fix raised takes the
layer of the ground under it. A block two layers share is on one of them.

**A map's stages can be walked side by side.** `GET /api/map/{slug}/stages?stages=shapes,modifier:hill,paint`
reads one build once per name (`StagedWorld.At`). A name is a stage, a carve or a move of the
ground: `shapes`, `shape:<id>`, `modifier:<id>`, `room:rooms`, `fix:<name>`, or `shape:<id> <part>` for a part of an
enclosure. A move that runs again is counted, and its `#` is sent as `%23`. `StagedWorld.StagesOf` lists a map's names. The
copies stand along x, sixteen blocks apart, each signed with its
number and stage two blocks past its south edge — on as many wall signs side by side, left to right, as the whole
name takes at four lines of fifteen characters (`StageCopyRecipe.Signs`), so a long name is read whole. The answer is a ZIP of the world folder — `level.dat`,
`region/*.mca` and `stages.json`, each copy's stage and how far along x it was moved — with the spawn on the first
copy's. No map is played on it: it is what a person or an agent walks to see what each step changed. 404 for a map
with no stored sketch layout, 400 (`RQ1`) for no stage named or a stage the map does not have, and 422 (`RQ17`) for a stage
the build ended before, naming the one it ended after.

**`wool=true` paints each copy's ground by the move that laid it.** `StageWool.Paint` gives each column of the laid ground the wool of the last move that raised
or cut it, over every solid block of its run but bedrock. The log takes it as one paint step, `paint:moves`, with a part
for each kind of move, so every block keeps its owner. The kind of a
move is a `GroundKinds` word (`GroundMove.Kind`): a standing shape is a loft, a crest, a road, a cliff, an override or a
place as its fields make it, and the other moves are the drawn shapes, a mesh, a modifier, a fix, the rooms or an
enclosure.
The query word's description in the schema names each kind's colour.

**The row is one method over any ground.** `StagedWorld.SideBySide(stages, buildAt)` stands whatever `buildAt`
answers for each stage — a world and its spawn (`StagedWorld.Stood`) — and the sketch form above is that method
over `StagedWorld.At(built, layout, stage)`.

**A copy is one piece of the row's own log.** `StageCopyRecipe` makes a stamp of the world it copies, with its tile
entities, its holders and its signs, and the placer lays it through the commit. The piece is a `schematic` named after its
stage. The log of the row (`Staged.Record`) names the copy a block belongs to, and the log of each build names the piece
of the map that laid it.

**The export runs one leg after the build, whatever the ground.** `MapExport.WriteBuilt(doc, built,
intent, layoutJson?)` projects the intent with every piece where the build log has it, asks `MapFileCheck` of
the document and the judge of the built map (`MapCriteria`), asks the reader what it finds in the stored documents
(`DocumentCheck`) and writes the XML, which it reads back (`MapFileReadBack`). `BuildAndWrite` is
the sketch's way in: it refuses a board past `SK2`, builds the layout and hands the world to `WriteBuilt`; a board script
that built its own world with `BuildOn` calls `WriteBuilt` directly, with no layout.

**Every render draws any stage, and the record reads as text.** The reads built on the world (`render/debug`,
`section`, `heightmap`, `render/isometric`, `render/xray`) take
`?stage=<name>` and draw the world as it stood after that stage; a name the map does not have is 400 (`RQ1`) naming
the ones it has, and a stage the build ended before is 422 (`RQ17`). `GET /api/map/{slug}/record` answers the build record as a table, one row a step with its stage, its
operation, its piece, the blocks it laid, painted and removed and where, then one row per route with its ends, the length
of its line and how many courses it still paves, so an agent sees
which stage changed what without drawing a picture.

**The record answers a question.** `piece`, `stage`, `did`, `from`, `to` and `box` narrow it to the steps and blocks
asked for. `format=json` answers them in the shape of the record file. `format=png` draws their blocks as solid cubes, the
last step that touched a block giving its colour, with a legend naming each colour and the blocks its steps list.
A block those steps lay and then take away is not drawn.

**The question takes masks.** `masks` is the list of a paint rule, as JSON, and only the blocks every mask holds for
are in the answer. A mask looks right after a step that laid or painted, right before one that removed, and at the end
of `to` for `did=stands`, which counts what the steps asked still hold. Depth and slope come from the ground of the
column at that moment. Add `{"kind":"depth","to":1}` to a paint rule tried as a question only where the rule itself
speaks of the top, since a shore under a deck is lost by it. The answer names the three
most frequent blocks of each step, and a picture of `stands` draws them in their colours on white ground.

**Some rules read like a mask and judge something else.** A question with the masks in the table names blocks near what
the rule names, and the rule stays the judge.

| Rule | What the masks miss |
|---|---|
| `bedrock where allowed`, `bedrock hidden` | which piece and part may hold or show bedrock |
| `fluid held` | a fall into fluid below is held |
| `fluid not alone` | `around` counts the block itself, so it cannot say there is no other |
| `surface one course` | the block over it counts when it is surfacing, or smothers it and is of the ground |
| `ice off snow` | the ice and the snow are seen from the same side |
| `path outside buildings` | the outer ring of a house's footprint is outside it |
| `road stays dry` | the paving a fluid withholds is never laid |
| `goal on a path` | a goal is asked as a whole, not block by block |
| `goal outside spawns`, `goal outside wool rooms` | only monuments and cores are asked, and `goal` names every kind |
| `fluid over kept clear ground` | the water is declined before it is laid |
| `glowstone light`, `house of ore`, `house of snow or ice`, `wall of a surfacing block` | the house style is read before anything is built, and the field is named |
| `house on gentle ground` | it only reports, and a placement line declines or complains |
| `trees apart` | a mask cannot leave out the tree it judges |
| `tree on soil` | it asks a share of the ground round the foot |
| `piece over ground` | a placement line passes a column without ground |

**One thing can be measured without a rule.** `GET /api/map/{slug}/measure` takes `piece`, `measure`, `against` and `within`
and answers one finding for each piece named. The measures are those a rule asks of a piece, spelled as
`GET …/criteria?format=text` prints them in brackets; one read of a block group is not offered. `against` is a kind, a
use, a region or an id, several with a comma.

Two measures need `own` or `enemy` before it, and every other one refuses both: `distance, fewest blocks walk, least` and
`extent, across, ratio, neck`. A part such as `object door` is named only where a rule of the measure names it.

A distance looks `within` blocks, 16 where unstated and at most 64. A question without an answer is 400 (`RQ1`) naming the word at
fault. Numbers of the whole map or of a region are under `GET …/criteria?met=1`, and what a piece is made of under
`GET …/record`.

---

## 1. Terrain

From `SketchRasterizer.RasterizeColumns` → `ColumnSegment` solid runs, `(X, Z, YFloor, YTop, Layer)`:

- **y = 0 = bedrock** (id 7), under a column whose ground reaches it and nowhere else. A slab standing over
  open void — a bridge across a strait, a deck overhanging a court — lays no floor beneath itself, so a fall
  off it meets the void and the column stays out of the Y0 set a void filter reads.
- The solid span above (`[YFloor, YTop)`) = **stone** (id 1).

**Ground that floats is marked at y = 0.** As the last step before the map is judged, every ground column with air at
y 0 gets a block 36 there, save under the roof of an enclosure. PGM then counts the column as ground, so players may
break and build in it. The block has no body in the game, so a walk passes it.

Flat materials for now — a later task may add a surface palette. Handle stacked disjoint segments per `(x,z)`.

**Structures sit on top of the existing terrain** — a cube/monument base rests on the terrain surface Y at its
footprint, never embedded in or floating above it.

**The surfaces of the ground are read from the log**, layer by layer, once the ground stage has laid it
(`TerrainBuilder.Read`). A layer cut down to nothing in a column is no ground there.

---

## 2. Room shell template (the shipped styles)

Both the **wool cage** and the **spawn cube** are one shell whose footprint comes from the room's resolved
frame — its plan piece inset one block, or the 8×8 marker-anchored default (the shipped 10×10 piece yields the original 8×8 shell) — finished by
a `RoomStyle` (that file's §7: a course stack per part, plus the pad and doorway stamped over them). Layers
are numbered **from the floor** (floor = layer 0, roof = layer 8).

What follows is the two **shipped** styles, not a law about shells: a cage and a spawn differ only in their
band material, their door and their contents (chests vs monuments), and everything below is one course stack
away from being something else.

| Layer (from floor) | Wool cage | Spawn cube |
|---|---|---|
| 8 (roof) | bedrock, **centred hole** (proportional, capped 4×4) | bedrock, **centred hole** |
| 7 | bedrock | bedrock |
| 6 | **missing** (light slit around all four walls) | **missing** (light slit) |
| 5 | bedrock | bedrock |
| 4 (colour strip) | **wool** (room colour) | **stained clay** (team colour) |
| 3 | bedrock | bedrock |
| 2 | bedrock | bedrock |
| 1 (doors begin) | bedrock + door opening | bedrock + door opening |
| 0 (floor) | bedrock, **wool pad** (room colour) — wool spawn point | bedrock, **wool pad** (team colour) — player spawn |

**Doors** (begin at layer 1; widths — 4 on a roomy even wall, 3 on an odd wall, 2 at
the 4-across minimum, or the width the room's house states):
- **Wool cage:** one door per **stated door** — the plan states one at each entry interface, a land seam or an
  abutting build zone (WX6) — **3 tall**
  (layers 1–3), made of **stained-glass panes (id 160) in the room's wool colour**. The marker-anchored
  default cage takes one door, on its face toward the middle. The material is one of the `Vocabulary.DoorMaterials` choices — air,
  cobweb, stained glass, panes, or an oak, spruce or dark oak door — and no more: the wool room's block rule is
  a whitelist, so a door it does not name cannot be broken, and a wooden door is opened by hand.
- **Spawn cube:** a door **4 tall** (layers 1–4) on each wall the hall opens through — one, or two where its
  piece meets the board on two sides (WX6) — **open (air)** — pinned
  there whatever the style says, since a player spawning in has to be able to walk straight out.

Colour: the layer-4 strip + the 2×2 floor wool follow the **room colour** (wool cage: wool, **no stained clay**)
/ **team colour** (spawn cube: clay strip, wool floor). Dye slug → data nibble (0–15) via `BlockColors`
(wool 35, clay 159, glass 95 all key off the same data value).

### 2a. Wool-cage chests

Each chest stack is **2 chests stacked** (bottom + top), one in each of the **4 interior corners** unless the room's
house states the cells they stand on. Both are the one chest recipe (`ChestRecipe.Chest`), holding the library
loadouts `wool lower` and `wool upper`: the map's own copy under the layout's `loadouts`, else the seed
folder's `loadouts.json`. A "row" = 9 slots. The stacks below are the seed's.

- **Lower** — row of **planks ×16**; row of **Speed I potions (3:00)**; row of **golden apples ×16**.
- **Upper** — row of **diamond leggings**; row of **Power I + Infinity bows**; row of **planks ×16**.

### 2c. The goal's buried plate, and the chest under it

Every monument stands over a **one-block-thick 5×5 bedrock plate**, buried **three courses** beneath the
surface block of the ground the goal resolved on, and centred on the goal's anchor. The depth follows the
goal's own box rather than the plate's square, because the square is fixed and reaches whatever is beside the
goal: a plate reading its own footprint takes the tallest column in it and lands under the street over a
sunken hall instead of under the monument in it. Its job is a shaft: the goal's foundation is
ordinary terrain, so without the plate a tunnel driven up from below reaches daylight under the monument and
the ground it stands on is mined out from under it. One course is the whole of the plate — a thicker slab
reads as a wall grown out of the floor rather than as a plate under it — and the span is fixed rather than
matched to the structure, because what it stops is a shaft rather than the goal.

**Every export reads the plate back** (`ST6`, two reports). The criterion `monument over plate` asks
`ObjectiveFootprint.PlateUnder` for the square the recipe lays and names every block of it that is no bedrock.
`monument on solid ground` names the air and the fluid between the plate and the top of the ground. A carve that cut
the plate after it was laid is heard there, and so is a goal whose ground is too shallow to bury a plate under, since
none is laid there.

**A core takes no plate** (the author's ruling). A core is won by digging under it until its lava leaks, so
bedrock at a fixed depth would be a floor laid across the goal's own rules: the dig a `height`/`leak`
pair asks for is bounded by the terrain the board has, not by a slab the stamper put there. The chest below
is a core's all the same.

**A defence chest stands on the ground under the goal** unless its `loot` is switched off, at the footprint's centre, in the air the goal
floats over, with the block over it left air so the lid opens (`ChestRecipe.Defence`, placed on the ground); a defender
reaches it from any side of the monument. It fronts south on the authored goal and turns with each copy. It is the loadout `defense`, the map's own copy or else the seed's, the same 27 slots an approach wall carries
(`docs/generator/rules-history.md` ST4): dark-oak and spruce planks and crafting tables to build with,
end stone and a redstone block to reinforce, and two Efficiency II iron pickaxes. Both places are ground a
team holds, which is why it is one chest rather than two designs.


### 2b. Observer stand (standalone — not a cube)

The observer/default spawn (`ObserverIntent.Point`) gets its own recipe, `ObserverRecipe`: a **2×2
bedrock pad** the observer stands on the middle of, and **one, two or four sign holders** beside it. The pad
covers the four cells round the integer corner the point snaps to, so a board whose middle is the corner (0, 0)
gets a pad on x and z −1..0.

**A map either takes the default stand or builds its own floor and states its sign holders.** `observer.signHolders`
in the intent decides it. Absent, the default below is laid: the pad, the holders and a stone platform under them.
Stated, only the pad and the listed holders are laid, so the default platform is gone, and an empty list lays the pad alone.

| Field | Says |
|---|---|
| `observer.point` | the corner in the middle of the pad; with stated holders `y` is the pad's course, unless `height` states another |
| `observer.height` | `{"over": n}` over the highest ground under the stand or `{"at": y}`; absent, the course of `point` |
| `signHolders[].point` | the corner between the holder's two blocks and its two signs; `y` is their course, one over the floor they stand on |
| `signHolders[].facing` | the side the signs face: `north`, `south`, `west` or `east` |

**The floor round a stated stand is any piece of the map.** It is an object built out of parts (`recipe`) at a stated
height, or an island drawn on a layer. A placement or a layer group states `mirrors: false` so that it stands once. The
criterion `observer floats` reports it where a player reaches it. On ground the players reach, the stand is the pad and its
holders alone, and the ground matches its image as everywhere. As long as no player does, `symmetry held` asks no
image of it and `piece held` lets it hang in the air. Where the floor holds blocks at the pad's four columns and course, the
pad takes their place.

**The default stand is placed at the observer's authored, floating Y**, *not* terrain-snapped,
§5 — and lifted above the highest block in its own footprint where the board builds something there, since the
floor course is bedrock written through whatever occupies those cells; the criterion `observer at height` complains of a lift.

**A stated `height` is kept and never lifted.** `observer point clear` reports a stand whose two courses a piece owns, and
`observer at height` reports `over` where no ground lies under the pad's column. The sign holders keep their place to the
pad: their `y` is counted from the course of `point`. A stand over the void takes `at` or no height.

**A holder is a 1×2 bedrock wall one row out from the pad, and the row between them carries its two signs.**
The signs hang on the holder's face toward the pad at the floor plus one. The pad lies level in a **default
platform** of stone, one block wider on every side than the pad, the sign rows and the holders, so the holders
stand on it and a stand over the void is walkable to its signs. The platform is a stand-in for a floor the map
builds itself, and the criterion `observer decorated` reports it wherever it is laid (`GET /map/{slug}/criteria`).
Top-down, a stand with a holder to the north and one to the south (`H` = holder, `s` = sign, `P` = pad, `.` = the
platform, the platform's course under the signs and holders too):

```
....
.HH.
.ss.
.PP.
.PP.
.ss.
.HH.
....
```

**Which sides of the default stand carry a holder is read off the map.** The observer is **on the middle** when every
image of its corner under the board's symmetry lies within a block of it — a mirror board's mirror line, a
turned board's centre. There:

- a **two-team** board gets two holders, toward the two teams: on the cardinal axis nearest the line between
  their spawns, so the holders stand across the mirror line and the view along it stays open;
- any other board gets **four**, one on every side.

**Off the middle the stand has one holder, on the side toward the board's centre**, and the observer's yaw is
turned to face it: the observer spawns looking at the signs with the middle of the map behind them, and the
`<default>` spawn's `yaw` carries that turn (`Standing.Observer`). A board with no symmetry has no middle
to read, so its one holder stands in front of the yaw the observer was given, and the yaw is kept.

Each holder's two signs are **split by role** — viewed from the pad, the **left sign = map name**, the
**right sign = author info** (map name + authors from the map meta):

- **Left sign:**
  ```
  ===
  [{gamemodes}]
  {map name}   (bold)
  ===
  ```
- **Right sign:**
  ```
  made by   (italic)
  {author 1}
  {author 2}
  {author 3}
  ```

Every holder carries the same pair; the stamper places each one's left and right sign and their facing from the
side of the pad it stands on.

**Both signs say what the map says, and neither invents anything.** The label is the map's own gamemode set —
`MapIntent.Gamemodes`, the one rule (`Gamemodes.From`) the `<gamemode>` elements are also written from — joined
with `/` where a board carries more than one, so a map with a wool and a monument reads `[CTW/DTM]` and a map
with only cores reads `[DTC]`. A board with nothing to win leaves the line out rather than naming a mode it
does not have. The authors sign is **left off entirely** when the map names nobody: a heading over three blank
lines reads as a map whose author is called nothing, and the studio has no name of its own to put there. That
silence is `EX6`, a complaint, so the omission is stated rather than merely visible.

(Spawn cube has **no chests**.)

---

## 3. Wool monuments

By default a monument is **part of the spawn cube**, placed in its **corners**. Geometry (bottom-up): a **bedrock
pedestal elevated one block** off the cube floor (it is *not* the floor) → an **air placement cell** above it
(the wool goes here) → a **stained-glass cap in that monument's wool colour** above that. A **sign** is mounted
against the pedestal side.

A monument with no `location` stated takes a seat of its team's spawn house. There is no manual monument authoring
step in the Configure wizard for sketch-origin maps.

**A stated `location` is where the monument stands**, inside the spawn or outside it. Its column is read, and it stands
on the ground there. A `y` that differs from the built block draws the complaint `wool monument built elsewhere`.

A column that is one of the spawn's seats takes that seat. Outside the spawn house the sign faces the team's spawn point,
and the sign and glass cap can be broken. The studio never picks a place outside the spawn by itself.

**Placement by wool count** (per capturing team):

- **1–2 wools:** corners **against the wall that has the door**; sign parallel to the door wall.
- **3–4 wools:** the **other** corners, mirroring the sign position — parallel to the **back wall**.
- **5+ wools (rare):** **fill the back wall** with monuments.

**Sign label** (always, 4 lines):

1. `Place the`
2. *colour name* — **bold**, in the wool colour (e.g. bold red "Red")
3. `Wool` — in the wool colour
4. `here!`

---

## 4. `level.dat`

Gzipped NBT `Data` compound: world spawn (`SpawnX/Y/Z`) at the observer/default spawn, flat generator,
`LevelName = {slug}`, and 1.8–1.12 version tags. **Gotcha: a correct creation timestamp** (`LastPlayed` / the
world's date field). Crib the exact tag set from a real 1.8-era CTW `level.dat` in
`OvercastCommunity/CommunityMaps/ctw/`.

---

## 4a. Credits in `map.xml`

**A map the studio builds credits the builders of its trees and objects, beside the people it states, and nobody else.**
`map.xml`'s `<authors>` and `<contributors>` are the map's own people, stated in Configure's Identity phase
(`docs/tools/configure.md`). The studio is a tool the author uses and is not one of them, so it never names
itself in the document. The contributors the export adds after the stated people are **the builder of every
stated recipe that stands in the world** (`BuilderCredits`), read off the map on its way out
and never stored.

The credit is `Original builder of the copied trees`, and it covers the copied trees only, since a vanilla
tree on the same map is not theirs. A recipe names who built it as
`builder`, and the decoration pass reports the builders of the trees that landed. A tree
declined everywhere credits nobody, since it is not in the map. The builder of a recipe with any other label is credited the same way
as `Original builder of the objects`, and a person who built both a tree and an object on one map is
credited once, for the trees. A corpus map is left as its authors credited it.

A person the map already credits, in either role and by name or account, is not credited a second time. A
builder whose name an account answers is written by `uuid`, which `GET /map/{slug}/xml` and
`GET /map/{slug}/export` look up before the build; one that answers nothing is written as a pseudonym. Both
routes are open to anyone and a map's recipes may name anyone, so one export looks up at most four builders
(`BuilderCredits.MaxResolved`) and the rest are credited by name. With the showcase's trees on a board, the
block reads:

```xml
<contributors>
    <contributor uuid="…" contribution="Original builder of the copied trees"/>
    <!-- rockymine -->
</contributors>
```

---

## 5. Placement anchoring & coordinate constraints

**Scope: this whole document applies only to maps that land from the sketch endpoint
(`POST /api/map/{slug}/sketch/finish`) into Configure.** Normal Configure-imported maps ship a real world and
export XML only — none of the structure synthesis or the constraints below touch them.

- **The room's plan piece sizes the structure; the marker places the pad.** A wool or spawn marker on a
  role piece takes the shell its piece resolves to (`RoomFrames`); a marker with no piece (hand-authored / sketch-origin intents) keeps the marker-anchored 8×8
  default shell. The exported spawn/wool point is the **pad centre**, following any clearance shift.
- **X / Z live on the half-block lattice.** A whole coordinate is a grid line (the 2×2 pad straddles it); a
  `.5` coordinate is a block centre (a 1×1/3×3 pad). Parity must match on both axes — the pad is always
  square (WX3). A marker that mixes them is moved half a block onto one parity, with a complaint.
- **Y snaps to the column top (`ymax`).** Player and wool spawns are forced to the **topmost layer** — the
  layer-segment `ymax` at that column (the DB blob is `ymin, ymax`) — so the cube floor rests on the terrain
  surface (structures sit *on top of* terrain, never embedded / floating).
- **Spawn yaw → door orientation.** The spawn cube's single 4×4 door must face the intended entry direction: the
  player spawns facing out through the door. The spawn `Yaw` and the door wall are derived together so the entry
  faces the right way; monuments then sit against that door wall / the back wall per §3.

## 5a. A stamp switched off, and the float check

**Every stamp the build lays for a piece runs unless the piece switches it off.** A piece states the stamps it
switches off in `stampsOff`, words of `StampSwitches`, and a piece stating none runs every one. Seven are switchable,
each on the pieces it belongs to (`StampSwitches.Of`): the **marker** hanging over a wool room, a monument, a
core or a control point; the redstone **outline** round a build area; a wall's own bedrock (**wall**); the
**loot** chests of a wool room, or the one chest under a monument or a core, and the redstone **line** at its edge; a monument's or a core's say in the kit's pickaxe (**kitPairing**,
`DestroyKitPairing`); and the **floatCheck** below. A switch is what a world built elsewhere asks for — its own
marker, outline or wall already stands — and the piece stays a piece: it is placed, moved and read by every rule
as before, and only the blocks of that one stamp are not laid. A control point with its marker off has no owner
display region, since the marker is what that region names.

**A drawn wool room is lined with redstone where ground meets its region** (`WoolLines`). The line lies on the
outermost blocks inside the region, beside every block outside that the map draws land on or a build area covers.
Each straight run is one line, wire with a torch at each end; a run of one block is one torch. A side on the void has
none, and a block the house stands on ends the run. In a hall the ground is the floor of the hall. A wool with a line
of `structures.redstoneLines` in its region or right beside it keeps that one and is given no other.

**A zone too tight for its line is reported, never widened.** The criterion *wool zone has room for its line* asks one free
block between each door and the line, so the zone reaches 2 blocks past the door. A door on the void is not asked. The
complaint names the fix: a smaller room, or the edge of the zone moved out.

**The float check asks the built world that every monument and core floats** (`OB37`). Under each
column of the structure there is at least its height of air before whatever stands below.
It is asked of the finished world, so a tree, a house or a wall standing under a goal is seen. Too little air is a
complaint of the criterion `goal raised as stated`. A goal the block rules keep from being broken, as over void outside every
build zone, refuses the export (`EZ3`). The goal's own defence chest (§2c) stands in that
air by design and is counted as part of it, and so are plants and snow layers. A vine, a sign or a ladder is not. A goal meant to rest lower switches its
`floatCheck` off.

Each switch is a setting of its piece, written by the rail's *Stamps* section or the settings route with a flag:

```json PATCH /api/map/{slug}/intent/pieces/{id}/settings
{ "key": "marker", "flag": false }
```

## 5b. Every stamp is a recipe, and one placer lays it

**A recipe builds a `Stamp` in the thing's own frame and lays nothing itself.** The frame runs x east and z south
from the middle column of the thing's footprint, with y 0 its lowest block; a `StampPart` is a name, its blocks and
their tile entities in that frame. A `Placement` says where the thing goes: its frame on the map and its height.
A `Piece` is one entry of the build list: its id, its placement, the piece it belongs to and its library recipe. A `Frame` (`PgmStudio.Geom`) is the column the origin lands on and one of the eight turns, so a turned
thing and a mirrored one are stated alike. `Placer.Place` carries every block and tile through the
frame (`StampPart.At`), commits them for the piece with each part under its name, and lists the piece. A recipe set into another with an id of its own is listed as that piece's child, at the
frame and course it landed on. A stamp that would reach out of the world is not laid at
all.

**A block enters a built world through the commit.** `Placer.Place` stands a stamp on the ground and commits it, and the
ground and the paint commit their blocks themselves. A piece gathers its blocks
in a `Laying`, which answers reads over what it set so far, and commits them when it is done. The house
stamper sets no block in a world: it answers a stamp, and the placer lays it.

**A part of a stamp can say what each of its blocks needs.** `StampPart.Masks` are asked block by block where the stamp
lands, one part after the other, so a later part sees the earlier ones. A carve leaves water, bedrock and held blocks
this way, and a ladder hangs only where the wall behind it stands. A part that `Colours` gives a standing block another
material, and the block keeps its owner.

**A fluid is a stamp of up to four parts.** `opened` is the ground it takes away, `bed` the blocks under it that lose
their grass, `fluid` the water or lava, and `fall` the water that runs off the edge of the ground. `FluidSite` reads the
columns and the level off the ground, and `FluidRecipe` builds the parts. Every copy is a piece of its own. The water of the
modifier stack is one piece over the whole map.

**A mask says where a rule lies, and the placer what it writes over.** `Placer.Lands` answers for a rule as for a
stamp. A mask reads its noise at the column's canonical image, so all images lie alike.

**Height comes from one procedure.** `Height.Area` puts the lowest block a height difference over the highest ground
under the whole footprint, so `Height.OnGround` (a difference of 0) stands a thing level on the ground and buries it
nowhere. `Height.Local` seats each column on its own ground, and `Height.Absolute` puts the frame's y 0 at a stated
course. An iron cube and a chest stand on the ground; an entrance line follows it column by column; the build outline, a
goal's plate, a wool monument and a spawner pad take an absolute course, as a marker and the observer stand do unless one states
its height.

**The ground a thing is placed on is read from the build record.** The placer asks `HeightDifference.Ground`
for the highest course a ground step laid in each column, kept under the surface of the layer a placement names, so
a thing placed on the ground measures a height difference of 0 by the same record its measure reads. A test builds
every fixture board and holds each iron cube, chest, flag banner and entrance line to that 0.

**The iron cube of a copy stands on the image of the authored cube.** A cube is three wide, so a marker on a block edge has no
middle block and its low corner is rounded away from zero (`RoomFrames.IronCube`). That is done once, for the authored
marker: an intent as it is played states the middle of each cube (`SymmetryExpander.Played`), on an image the middle of
the authored cube's image.

**The pad of a copy lies on the image of the authored pad.** A room's marker on a block edge along one axis and at a block
centre along the other moves half a block toward the low side before its pad is laid (`SpawnPad.SameParity`). The step is
taken for the authored marker, and an intent as it is played states the marker of a copy at the image of that place, for a
spawn and for a wool room.

**A goal stands at its stated height, and a hill is sunk into the ground.** A monument or a core stated `over` n is
laid `Height.Area(n)` over its ground, and one stated `at` a course takes that course. A flag's banner stands on the
ground, and a control point's pad is sunk one course, so `Height.Area(-1)` lays it in place of the ground's top block.

**A recipe builds a piece from what it states.** `RecipeCatalogue.Build` hands the settings of a piece and its material to
the build of its recipe and gets back the stamp: named parts in a frame of its own, front or back to the north. A seed is
one of the settings.

**A piece that depends on its surroundings reads them in one place.** The `Reads` of its recipe answers the settings to
build from, and where the piece stands if the site decides it: the ground under a wall, the floor and the foundation of a
room, the blocks round a score box, the clear height over the spawn of the observers. It asks the build record and writes
nothing. Every recipe piece is laid by the same call,
`RecipeOperations.Lay`.

**A stamp stands on its y 0.** What it holds under that lies in the ground, as a goal's plate and a control point's skirt
do, and the height of the piece is measured without it. Such a part is left out alone where the world ends above it.

**The placement turns a piece.** Each image of a symmetry is a piece of its own with its own frame, and no build takes a
turn or a symmetry.

**A block is named.** It is an entry of the block list, a dyed one through `TeamColours.Dyed`. Where a document states the
material of a piece, the piece carries it, as a monument and a spawner pad do.

**The recipes and their parts.**

| Recipe | Parts | Owner |
|---|---|---|
| `IronCubeRecipe.Build` | `cube` | the intent's `ironCube` stamp |
| `WallRecipe.Build` | `wall` | the intent's `wall` stamp |
| `RedstoneLineRecipe.Build` | `line` | the intent's `redstoneLine` stamp, or `redstoneLine` of the wool, its parent the house of the room |
| `ChestRecipe.Chest` | `chest` | a decoration chest |
| `ChestRecipe.Defence` | `chest`, `lid` | the intent's `chest` stamp, or `chest` of the goal, its parent the goal |
| `WoolSpawnRecipe.Build` | `pad`, `chest/lower/chest`, `chest/upper/chest` | `woolSpawn` of the wool, its parent the house of the room |
| `RimRecipe.Build` | `rim` | the enclosure |
| `HouseRecipe.Build` | `foundation`, `footing`, `floor`, `border`, `inlay`, `wall`, `head`, `post`, `bay`, `beam`, `window`, `door`, `wayUp`, `roof`, `verge`, `gable`, `gableWindow`, `canopy`, `canopyVerge`, `porchPost`, `rail` | the house, of a spawn, a wool room or the decoration |
| `MarkerRecipe.Build` | `marker` | `marker` of the goal |
| `OutlineRecipe.Build` | `outline` | `outline` `build` |
| `ObserverRecipe.Build` | `floor`, `platform` where the default is laid, `holders`, `signs` | `observer` |
| `PadRecipe.Build` | `pad` | the spawner, or `spawnPoint` of the spawn, its parent the house of the spawn |
| `DestroyableRecipe.Build` | `body`, `core`, `plate` | the intent's monument stamp |
| `CoreRecipe.Build` | `casing`, `lava` | the intent's core stamp |
| `ControlPointRecipe.Build` | `pad`, `air`, `skirt` | the intent's control point stamp |
| `FlagPostRecipe.Build` | `banner` | the intent's post stamp |
| `ScoreBoxRecipe.Build` | `wall`, `floor`, `air`, `door` | the intent's score box stamp |
| `WoolMonumentRecipe.Build` | `pedestal`, `cap`, `sign` | `woolMonument` of the spawn and its seat, its parent the house of the spawn |

**A recipe may hold another recipe.** A `StampInStamp` piece sets a recipe into the outer one by a frame and
the course its origin lands on, and `Stamp.Walk` walks every piece into the outer frame, the one recursion the placer lays from. A set-in recipe
with an id of its own is a piece of its own; one without belongs to the outer piece, its part names
prefixed by the piece's name. A wool room's contents are one recipe: its `pad`, with a chest
stack set in at each stack's cell.

**A house is a stamp of named parts.** The house stamper answers every block it set under the part that set it last (`Stamp.Of`). The parts go by kind over the whole house and
never by wing or storey. A room and a building of the decoration state their house in one form (`StatedHouse`) and lay what one
recipe builds from it (`HouseRecipe.Build`), under the name `house`, so the record holds its roof as `house/roof`.

**A spawn and a wool room are houses with a use.** The record lists the house of the spawn `spawn:red#0` as
`house:spawn:red#0` and states `spawn` as its use (`Piece.Use`, one of `PieceKinds.HouseUses`). The pad, the monuments and
the chests of a wool are pieces of their own with that house as parent. A room without a building is listed as a house of
that use whose only blocks of its own are the stone that levels its ground.

**A criterion names a use as it names a kind.** One on `Subject.Each(PieceKinds.Spawn)` is asked of every house of that
use, and one on `Subject.Each(PieceKinds.House)` of every house, a spawn and a wool room included.

**A building reads its site before a block changes there.** `HouseSite` answers the floor each copy gets, how far the ground
rises under it and how deep its site has to be dug. The catalogue row names what it is asked, in order (`Questions`): distances and masks are asked on its walls and eaves. The recipe of a building reads the same site (`HouseSite.Read`), and its
stamp carries the ground it digs as the part `opened`.

**Each part has one builder.** `HouseDesign` settles the style on the plan once: the storeys, the doorways, the front and
the roof. Every builder reads it and lays its own part through `HouseBlocks`, and `HouseStamper.Stamp` runs them in the
order a later part lays over an earlier one. The roof is one part over the whole house (`HouseRoof`), read column by
column from the height of each wing's roof (`RoofField`, `RoofSpot`).

**The part `house` answers for the whole house.** The record reads a part by its own name or by the name of the stamp it was set
in under (`StampParts.Within`), so a criterion asks for the house or for one part of it.

**A house is built in oak and painted afterwards.** The builders lay planks, oak stairs, slabs, panes, fences, logs and
doors, whatever the style states. `HousePaint.Of` reads the materials of the style as paint rules on the parts, and
`PiecePaint.LayStyle` lays them on the standing house, then the style's own `paint` over them. Of a material the
recipe reads one thing: a wall, a post or a floor is open where the material answers air.

**A painted block keeps its kind and the way it lies.** A stair or a slab takes the cut of the material, or a stair or
slab the rule names. A pane takes a pane, a fence a fence and a door a door. A log takes any whole block, and a log
painted over it lies as it did, unless the material lays its logs itself.

**A pattern runs along the part it is painted on.** `HouseDesign.PlaceOf` answers the outline a part follows and, for a
roof, the way its ridge runs. The height a band stack counts starts at the floor of the house. A noise or a checker
is read at the columns the house is drawn on and at the height in the world.

**A room's house stands on the room's floor.** The stone that raises the footprint to its level is the part `foundation`
of the room, beside the house's own `house/foundation`. Both belong to the room, block by block. A spawn lays no such
stone.

**The pad of a room is a piece of its own and is measured with the room.** It has the room as its parent and stands on the
room's floor. The record answers the room a pad belongs to (`WorldProvenance.WholePieceOf`) and the blocks of a room with its
pad (`WholeOf`), and every measure of a room asks those.

**A house is built once, as its author stated it, and its placement turns it.** The stamper takes the plan and the doors in
the authored place, and the frame of each image (`ReadMap.CarryTo` for a room, `PieceCopies.Carries` for a building) carries
the stamp there. The block list turns the stairs, logs, doors and ladders. A pattern reads its blocks at the authored
house, so every image holds the same stones.

**A monument's plate and its defence chest stand over the image of the authored middle.** An even side has no
middle block, so the authored piece takes the lower of the two and every copy takes that block's image (`Middle` in
`WorldBuilder`).

**A goal's region is read from the record.** A monument's and a core's box, a control point's capture box, and a
flag's banner box are the smallest box holding every course the build laid of the piece (`WorldProvenance.LaidBox`,
asked through `Standing`), and a wool monument's location is the cell over its `pedestal`. The pad box is the capture
box's lowest course, and a control point's skirt is laid under the pad's own columns after the pad.

**The sky marker sits on the middle of every goal.** A wool box in the goal's colour, or white over a control point, at the
fixed course over the build ceiling. It is 3 high, 3 wide along an odd side of the goal and 4 along an even one
(`MarkerSeat.Over`), so the markers of a mirrored board are images of each other.

**The enclosure's bedrock rim is the enclosure's part `rim`, one stamp over every image; a score box is a piece `scoreBox:<index>`.** The
rim lies under the roof's cover, and every read asks the course it means, so the cover stays ground to the decoration.

## 6. Resolved decisions

- **No stained clay in the wool cage** — clay is spawn-cube-only (layer-4 strip). Wool cage uses wool only.
- **Monument** — bedrock pedestal (elevated one block) · air placement cell · **stained-glass cap in that
  monument's wool colour** · sign against the pedestal.
- **Doors** — wool-cage doors are **stained-glass panes (id 160) in that wool's colour**; the spawn-cube door is
  **open air**.
- **Slit** — the layer-6 course is a true gap (air), not glass.
- **Layers numbered from the floor** — floor 0 (spawn + 2×2 wool marker), doors from layer 1, colour strip at
  layer 4, light slit at layer 6, roof hole at layer 8. Colour-strip size is identical across both variants; the
  only differences are door count/size and chests (wool cage) vs monuments (spawn cube).

- **Observer stand (§2b)** — a 2×2 bedrock pad in a default stone platform and one, two or four 1×2 bedrock holders, each one row out with
  its sign pair in the row between, read off the board's symmetry and teams; per holder the **left sign = map
  name**, **right sign = authors**; placed at the observer's **floating authored Y** (not terrain-snapped).
