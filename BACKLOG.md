# pgm-studio: open tasks

Open work only: `[ ]` to do, `[~]` started or waiting for a decision. A shipped or dropped task leaves this file, and
its commit names the id. The skill `backlog` files and closes tasks.

## Parked from the programme

- [ ] **TC23 — A world uploaded with its `map.xml`.** *Parked (author): a studio map starts from an unconfigured world, so a world arriving with its `map.xml` waits.* `POST /map/upload` takes a zip of a world's `region/` and
  its `map.xml` from any member, refused over a size cap, scanned as `import-url` scans. On export the studio
  composes its `map.xml` and returns the world as uploaded: nothing is stamped, painted or dressed into it. A map
  the studio builds in full may take its ground from a second ground source (`WE195`); that is not an upload.
  The `map.xml` is read into an intent, on the author's call: teams, spawns, wools, monuments, cores,
  control points and build regions become intent pieces, configured in Configure as a world read from a scan is
  (D13), and what the studio cannot state is refused by name (`docs/tools/configure.md`, `docs/tools/flow.md`).

- [ ] **TS212 — Dragging a solid out in the dock.** *Parked (author): new capabilities wait while the backlog's fixes are worked.* The dock draws a rectangle, polygon, polyline or lasso, and a
  solid is made by reading a drawn footprint with the inspector's Form row. Add dock tools that drag out a box,
  cylinder or sphere with the form already chosen (`SketchTool.razor`, `asSolid` in `geometry/shape.js`, `addShape`
  in `sketch-bridge.js`; `docs/tools/sketch.md`, *Solids*).

- [ ] **TS191 — `sight`: who can see whom on the sketch's ground.** *Parked (author): what must be seen depends on
  the map rather than on a rule — a player leaving spawn turns round to find the wool or the core, so it is rarely
  in view from the spawn itself, and anything a player can reach is in practice visible; a core or a monument
  built in, which nobody can reach, is the case that matters.* A line between an eye 1.62 blocks over the feet and
  a target's chest 0.9 over its feet is clear when every block it passes, sampled each quarter block, is above the
  ground the sketch builds and outside its houses (pgmvox `read/sight.py`). `docs/tools/sketch.md`.

- [ ] **TS201 — The canvas keeps its width across Draw's steps.** *Parked (author): kept apart from TS202 and not touched for now.* The
  Places step's inspector is wider than Ground's and Layout's, so stepping into it narrows the canvas and moves
  the board under the pointer. `docs/tools/sketch.md`.

- [ ] **TS202 — Ground and Layout as one step.** *Parked (author): kept apart from TS201 and not touched for now.* The two were
  split so the dock would not hold every tool at once; one step means the dock carries the shape tools and the
  piece families together. `docs/tools/sketch.md`.

- [ ] **WE218 — One layer of snow on a tree's crown.** *Parked on a decision.* pgmvox lays a single snow layer on
  exposed leaf tops (`snow_on_crowns`). The criteria `snow carried` and `snow shallow` allow snow on leaves, up to 2
  blocks of it. The question for the author: is one layer on a crown wanted. With a yes, a step after the `snow` stage
  lays it over the snow line. `docs/tools/sketch.md`.
- [ ] **G302 — A composed board's markers carry an id.** *Parked on a decision: it changes what the composer
  makes.* `BoardVoids.Declare` names the markers only when it adds a buffer (`ComposedBoard.WithBuffers`), so a
  composed board with an enclosed void stamps `spawn-1` and `wool-1` and one without stamps `0` (`BoardCompiler.Stamp`).
  `Composer.Assemble` would give each spawn and wool marker its `kind-n` id, so a composed intent's stamp ids do
  not depend on whether the board had a void to declare. `docs/generator/vocabulary.md`.
- [ ] **RP139 — What the retired port phases held that the one-system port list does not carry.** *Parked
  (author's decision wanted): each item is kept as its own entry, or dropped.* The programme of 15 October
  listed capabilities the settled port list (`docs/pgmvox-port.md`, *What is ported*) neither ports nor rules
  out: recipes (D22) and mask bending by warp, rough, fray and lobes (D23); the look stated before review
  (palette, house style per area, tree and rock zones); rooms joined by stepped halls, galleries and bores, and
  the solid forms frustum, beam, prism, revolve and sheet; walls, hedges and fences along a line, paths in two
  layers, routes found to a grade; stalls, lamps, braziers, crop fields and rubble as props; the style grammar
  and its seven styles; made things (`place.made`); payload, free-for-all and arcade modes.
  `docs/pgmvox-port.md`.

- [ ] **RP152 — Ground presets: a form laid as one object, a style spread over an area.** *Parked (author):
  picked up with the programme's ground operations.* A preset expands into ordinary ground layers, as a grammar
  style expands into paint, so the Layers tab still edits its parts. A **form** is laid at an anchor: a caldera
  lake, a somma or a maar at a centre, turn and size, a fissure along a drawn polyline, each with a seed and its
  numbers as fields. A **style** fills whatever area it is given at that area's size: a snowfield's outcrops,
  drifts and crevasses, and an area may be stated against another layer (snow where the somma raised the
  ground). Both need noise sampled at world coordinates, so a seed gives the same ground wherever the area sits.
  `docs/pgmvox-port.md`. Evidence: `pgm-studio-mapgen/freeform/lib/studies/volcanoes/scripts/round2.py` lays
  the caldera lake, somma, maar and fissure as fixed stamps, the fissure's path constants in `fissure`, and
  `noise.fbm` seeds a lattice over the array's shape rather than its coordinates (`pgmvox/geom/noise.py:25`).

- [ ] **TS126 — A note's checkable claim, kept as a check.** *Parked (author): not yet.* Some notes state
  what a board must keep being — a path reaches the bridge (note 58), a bedrock wall has void on both sides
  (note 48), a wall does not float (note 54). A reply could carry the claim as a measured check over the note's
  anchor, kept when the author resolves the note, and raised as a finding naming the note when a later pass
  breaks it. `docs/tools/sketch.md` § Review.

## Walked faults raised as complaints

- [~] **WE188 — The rest of the walked faults.** `SK32` cave mouths open with two exits is raised per
  carve, from what that carve opened on its own `carve:<id>` step of the build record. `WL22` entrances too close waits for the author's distance.
  `HS25` corner pillars and `WX18` a symmetric middle wait for the author to say what they are asked of, rooms or
  every house. `docs/tools/sketch.md`.

- [ ] **WE277 — Ask the bedrock round an enclosure of each enclosure.** `enclosure in bedrock` is asked of the map and its
  reading names the enclosures itself (`UndergroundReadings.Rim`), while `enclosure void open` and its neighbour are
  asked of each enclosure. It can join them once the record holds the fill and the slab, which `StatedLayout.Enclosures`
  states today. `docs/tools/sketch.md`.

## The configure wizard: a map built from what an author states it is

The guided wizard at `/maps/{id}/configure` (UI label **Configure**) that builds a map from declarative
intent (`docs/pgm/new-map-authoring.md`; backend + every page-order step are landed).

- [ ] **TC31** The Build step draws a slanted build area. `BuildLayerStep` draws and resizes rectangles only and
  shows a stored slanted ring as a fixed outline, so a diagonal band is stated through `PUT …/intent`. Add a
  polygon tool that places, moves and deletes corners on whole blocks and saves `points`, with symmetry copies
  mapped per corner as `PieceArea.Mapped` maps them. Evidence: `BuildLayerStep.razor.cs` `AddBoxes`, a ring
  with more than four corners becomes a ghost.

**A monument sits inside its capturing team's spawn, and that settles which map each entry is about**
(author; `docs/design-decisions.md`). The studio's own maps derive it — `WorldBuilder` fills the location
from the air cell the spawn structure stamped, `OB25` says so, and `ConfigureTool.LoadOriginAsync` drops the
Monuments step for a sketch-origin map because there is nothing there to author. So what is left in this
group is the **imported** map: the one the scan reads a monument off, or fails to, and the colour an author
never gets to choose on either kind.

**And a drained programme's last entry lands here.** The hill and the shop are both built and both
answerable over the API; what neither has is a step, so `TC7` and `TC9` sit with the surface that owes
them one rather than with the contract work that shipped them.

- [ ] **TC7 — Configure states capture points on a map not drawn in the Sketch.** The Sketch's Layout step places,
  moves, resizes and tunes control points (`PlayPieceAdd`, `PlayPieceSettings`); a map that arrives by import has no
  such step. Add a Configure step stating a count and anchors and filling the tuning the Sketch's rail already
  shares; an imported map needs it (author). `docs/pgm/control-points.md`.

- [ ] **WS113 — The finders are measured on maps real players made.** An imported map is configured from their
  suggestions, and how often each finder names the real goal, spawn or wool source on a community map is not counted.
  Count it over maps with a `map.xml`, then mend where a finder misses most. Low priority (author).
  `docs/world-scan/objective-suggestion.md`.

- [ ] **WS114 — Nothing reads the door and lift runs of an imported map.** The scan writes `door_run` and `lift_run`,
  and no read asks either since imported maps are not walked. Drop both tables, their two extractors and parquet
  files. Waits for the author's word, since the migration deletes stored rows. `docs/tools/configure.md`.

- [ ] **TC9 — The configure tool cannot place a shop.** The API is the way in — an agent adds `shops` to the
  intent it already posts (`docs/pgm/shops.md` §9) — and the wizard has no step for it. What the step states
  is the menu: a name, a currency, and a list of material/amount/price rows. Where the keepers stand is
  derived unless one names a place of its own (`docs/pgm/shops.md` §9), so the step offers the place and
  fills nothing in where the board says nothing.

- [ ] **TC28 — An island's team follows the island, not its number.** `IslandAssignment.Assign` writes
  `intent.IslandTeams` once, when the composer hands a board over, keyed on the ids the islands feature numbers in
  scan order. An edit that changes which island scans first renumbers them and the stored
  teams swap. Key an assignment on a cell the island holds, so that a
  renumbering leaves it on the island it was made for. Evidence, the composed Clamp (seed 118, players 20,
  rot_180) with `wool-a-9` enclosed: the enclosure's surround widens the +z island to x -50, island 1 moves from
  x -48..44, z -112..-24 to x -50..48, z 24..112, so each
  stored team names the other island. `docs/tools/configure.md`.

- [ ] **TC16 — The Build phase offers the build mode.** `BuildIntent.Mode` (`void`, `never`, `only`, from
  `BuildModes`) and `Materials` are stated on the intent and nowhere in the wizard: a select beside Build
  height showing the default `BuildIntent.ModeFor` takes, and a material list where the mode is `only`.
  `docs/tools/configure.md` §*Build*.
- [ ] **PG24 — Jump pads.** `MapIntent.JumpPads`: a box, a velocity turned with the symmetry, a pad block and
  `safe`. `JumpPadGenerator` writes `<apply region velocity>`, which already round-trips
  (`XmlWriter.cs:879`); a safe pad adds pgmvox's fall variable and fall-damage deny (`play/rules.py:477`). The
  launch is checked against its landing with pgmvox's `solve_launch` (`core/move.py`), ported beside
  `PgmStudio.Minecraft.Movement.Jump`. 215 corpus maps write `velocity=`. `docs/pgm/new-map-authoring.md`.

## The sketch tool: shapes, islands, and the ground they become

The depth pass has shipped (select/drag, rotate, scale/squash, split, selection highlight);
what is gathered here is the parked and dormant slices of the same surface.

- [ ] **TS263** The seam check measures a slanted build area's width across its band. `SketchSeamCheck`
  `CorridorWidth` takes `RegionSpan.Blocks(zone.Bounds).ShortSide`, the bounding rectangle's short side, which
  overstates a diagonal band: a 45 degree band 10 blocks across has a bounding square of its whole length. Measure
  the narrowest width over the area's own columns (`PieceArea.Columns`).

- [ ] **TS268 — The canvas shows the blocks the map gets.** The blocks of a map are the ones C# lays, so a canvas that
  shows others is a fault of the script. The client project references `PgmStudio.Geom`: the scripts ask it for the
  blocks, and nothing is ported a second time. `rasterize.js` and `SketchRasterizer` differ in
  `tests/fixtures/browser-geometry/rasterize.json`, each case with its `why`:
  - An image whose edge runs through block centres: the triangle (2,2) (10,2) (2,10) under `rot_180` gets 8 blocks
    more in the browser, (-3,-10) to (-10,-3). A round cut of radius 3 at (7,7) shifts 4 blocks under `mirror_x`.
  - A line of radius 5 round the bend (0,0) (12,0) (12,6) (0,6) misses 22 blocks in the browser, (1,1) among them. A
    tapered line has 20 more there, a rough one 15 more and 1 fewer, a closed one 9 fewer.
  - A circle of radius 5.5 or with its centre between blocks: `Math.round` against C#'s round to even.
  - A box tilted 40 degrees lacks 24 blocks in the browser, a sunk sphere has 60 too many.
  - A centre a quarter block off the grid, a layer that states no groups.
  - *Waits for the author:* a line that states no radius lays nothing in C# and is drawn 4 wide in the browser.

- [ ] **TS269 — Picking and editing on the canvas answer as the server does.** *Waits for the author: which answer is
  right, case by case.* Before a script changes, one sheet of pictures shows both answers side by side. The cases with
  a `browser` field in `shape.json`, `outline-points.json`, `stroke.json` and `region-convert.json` of
  `tests/fixtures/browser-geometry`:
  - `withMidpoint` puts a point on a whole block, `InsertVertex` at the exact middle: 4 against 3.5 on an edge of 7.
  - `withoutPoint` lets a ring fold over itself, `RemoveVertex` refuses it.
  - `containsPoint` holds all four edges of a rectangle and measures a circle's radius.
  - `toBounds` leaves out the bulge of a curved edge, and `splitShape` drops the curves: 51 blocks of the example.
  - `snapShape` takes 0.5 to 1, `Rectangle.Rounded` to 0. It is the same half as the circle on half blocks in TS268.
  - `surfaceHeights` in `slope.js` has no C# answer: the browser alone turns a slope into heights. It holds the same
    least height of 1 and rounding to a block as the private `SketchGeometryEdit.Reheight`.
  - `strokeRing` rounds the ends of a closed line, `toRing` and C# outline a turned box differently, and
    `regionToBounds2d` keeps swapped corners.

- [ ] **TS270 — What makes two shapes one group.** *Waits for the author.* `boolean.js` and `polygon.js` join the
  outlines, `Columns.Components` and `ShapeRelation` the blocks. A neck under half a block wide joins two halves in
  the browser and no block stands in it. A gap of 0.4 blocks parts two squares whose blocks touch. Two squares at one
  corner meet in `polysOverlap` and do not join in `ShapeRelation`. Cases: `boolean.json` and `polygon.json` in
  `tests/fixtures/browser-geometry`.

- [ ] **WE294 — The build record names the modifier that moved a hall's floor.** A floor modifier moves a hall's floor
  blocks and the record still credits them to the hall alone, so a mask over parts cannot pick them out.
  `SketchTerraform.ShapeFloors` already reports each raised column with its modifier; lowered ones are counted only.
  Seen on a hall floor at y 8 with a `level` to 11. Task 10E needs it.


### Painting terrain

- [ ] **TS51 — A paint scoped to the shape being edited.** `POST /map/{slug}/sketch/paint` paints the whole
  board on every settled edit while the Blocks overlay is on (`PAINT_DEBOUNCE_MS`, `sketch-bridge.js`), and the
  cost tracks the board's painted area. A bbox or shape filter on the route would make a one-shape repaint
  proportional to that shape and would buy a scoped isometric preview of the selection in the inspector. Worth
  it only on the largest boards. Evidence, `TerrainPreview.SketchPaintCells` over the stored layouts that read
  on this branch: 35,782 painted cells at 0.4 to 0.6 s, 27,588 at 0.21 s, 12,000 to 16,500 at 0.09 to 0.15 s.

- [ ] **TS271 — A stage of the ground is read from the log, not from a cut document.** `SketchSteps.Through` removes
  modifiers, fixes and height words from the layout and solves the ground again to show how it stood after a step. The
  log holds each step, and `WorldProvenance.After` answers the state after one. Three callers cut: two posted ground reads
  in `SketchEndpoints` (query word `step`), which read no log today, and `StagedWorld.BuildAt`. `docs/tools/sketch.md`.

- [ ] **TS272 — The text of a sketch is opened by the reader alone.** `SketchImages` holds a sketch with every team image,
  and every read makes it once. Thirteen entries of `SketchRasterizer` and `ShapeEdges.Text` still take
  the layout's text and open it themselves. A door in `Build/Reading` that hands out the read sketch replaces them, and the
  debt list `writers-open-sketch` empties. `docs/tools/sketch.md`.

- [ ] **TS264 — A laid log lies across a thin wall near its corners.** `GridBoundary.RunAt` reads which way a wall runs
  from the chord between the cells five steps either side, so close to a corner, and on a wall one block thick whose
  loop doubles back, the chord crosses the wall and `laidLog` shows its cut end. The walk starts at the least z, so a
  mirrored copy can read the other axis. Read the run from the neighbouring cells first. *Evidence:
  `sonnet55-pippin-coomb`, the mill's west wall at x 28, y 42, z 50 to 54 holds data 4, 4, 8, 8, 8 where 8 lies along it.*

### The finished sketch's scan

### Water

- [ ] **WE238 — Ice does not form and grass does not spread; water still flows in a match.** The server is
  1.8. Grass is a random tick, so `randomTickSpeed` 0 stops it, and PGM keeps a world's own rule: it overrides
  only `doDaylightCycle` and the rules `<gamerules>` lists (`core/…/gamerules/GameRulesMatchModule.java`). The
  build server sets it there, and `LevelDatWriter.cs:23` writes the same rule for a world that skips that server.
  Ice forming in 1.8 is believed to tick apart from `randomTickSpeed` — confirm in game before building. If it
  does, the export writes a regionless `<apply block-place>` that denies ice the world makes:
  `<deny><all><cause>world</cause><material>ice</material></all></deny>`, the chain `SpawnOreProtection.cs:90`
  already writes for ores. PGM fires it from `BlockFormEvent` (`listeners/BlockTransformListener.java:279`), and
  flow, a `BlockFromToEvent`, is untouched. A map option turns it off. Evidence: `map-snow-r8`, biome 30.
  `docs/tools/sketch.md`; `docs/pgm/`.

### Dressing: what the pass can place

- [ ] **WE249 — A house door that opens onto ground is named.** The check before a door asks wool rooms and spawns only, so
  a house set as a prop may have a door with a wall of ground against it. Ask the same measure of a house's doors, as
  a complaint. *Evidence: `gc-interchange`, the north door of `kiosk-doors` at (46, 18, 44) behind the ground at z 43.*

- [ ] **WE250 — The dressing keeps props off the doors the house built.** `DressingScope.Approaches` works the lane before
  each door out from the room's frame, while the judged map takes the same region, `door approach`, from the doors in the
  build record (`DressingScope.BuiltApproaches`). Ask the record in the dressing too and delete the frame's rectangle.
  A spawn on an open platform has doors in its frame and none in the record, so its lane goes. Trees and boulders
  move: show pictures of the changed boards before the merge.

- [ ] **WE220 — *prop stands whole* reads a boulder on a slope as cut.** A boulder's stamp lists every block of its body,
  and on sloping ground the fan skips the cells below the uphill surface that are not flagged buried
  (`Placer.Lands`), so the measure (`Contents.Missing`) counts the ground there as missing rock. The
  comparison takes the stamp's blocks that stand above the ground it was placed on. Evidence, reproduced on
  this branch: a size-6 boulder at (30, 30) on a grass-over-dirt plane rising toward +x stands whole on the
  level and has 16 to 349 blocks missing on 15° and 30°, for every form and seeds 3 to 5; every missing
  position holds grass or dirt, the first at (29, 36, 30) on 30°.
- [~] **WE222 — A buried cell keeps off a road and off an earlier prop.** A boulder whose kind rests its edge
  on routes seats its outer ring on paving (`src/PgmStudio.Build/Place/PropChecks.cs`), and its buried cells
  there write over the paved course, as they write over a block an earlier prop set. Each prop is a step of the
  build record, so `WorldProvenance.BlockAt` answers whose a block is. The pass asks it before it buries a cell,
  and a buried cell writes only into air or the ground's own. To decide first: whether a ring held off the paving
  rests on the road and leaves its stamp short of those cells, or is declined. `docs/tools/sketch.md`.
- [ ] **WE216 — Ground a player walks on is marked at y 0.** *Author's ruling:* a layer a player can walk on
  is ground, not void, whatever is under it, so a bridge across the strait between two halves is ground with
  air beneath it. `WorldBuilder` writes block 36 (`Blocks.PistonMoving`) at y 0 under every column of a layer
  whose run does not reach y 0 and that draws no thing, and the rule in
  `docs/world-export/sketch-world-export.md` that a slab over open void lays nothing beneath itself changes with
  it. Before it lands, read what the walk, `Editability` and the column readers make of block 36 there.
  Evidence: `opus5-weirbank`'s `span` layer, a bridge decked at y 28 over x −10..9, z −5..4 and its image,
  floors 8 to 25, nothing at y 0.
- [ ] **TS241 — A paint rule is held to a place in the inspector.** `SketchPaintRuleInspector.razor` builds its
  `near` choice from `ModifierIds` alone, while `PaintNearJson` carries `Place`. Add a place picker beside the
  modifier's, fed from the map's places document, writing `near.place` and leaving `near.modifier` empty.
  `docs/tools/sketch.md`.
- [ ] **TS240 — A dressing preview counts every kind it placed.** `DressingCountsDto`
  (`src/PgmStudio.Api/Services/DressingPreview.cs`) reports plants, boulders, trees, paths and fluid, so a
  preview of a house, a chest, a cloud or an object draws the prop and answers zero of everything. The client
  shows no count; the caller who reads one is an agent on `POST /api/terrain/prop-preview`. `DressingPlacement`
  already holds those tallies: carry them on the DTO. `docs/tools/sketch.md`.
- [ ] **WE154 — A chest PGM refills.** A `chest` prop's stacks are written into the world and never
  refilled. PGM's `<lootables>` refills one: `<loot id>` states items the way a kit does, and `<fill loot=…
  filter=… refill-interval=…|refill-trigger=…>` fills every container its filter admits the first time it is
  opened and again on the interval or trigger, clearing it first unless `refill-clear="false"`
  (`core/…/loot/LootableModule.java`); each item goes into a **random free slot**
  (`LootableMatchModule.fill`), so a refilled chest cannot keep its stacks' order. Add `refill` to the prop —
  an interval or a trigger — carried through the codec as a `<lootables>` section beside `<kits>` (model,
  `MapParser`, both serializers, `XmlWriter.WriteItemSpec` for the items) with a cuboid region per image as
  the fill's filter. Item names differ by path: the world takes 1.8 ids (`minecraft:planks`) and a 1.8 PGM
  parses Bukkit's (`WOOD`), so the prop needs one table between them. `docs/tools/sketch.md`;
  `docs/pgm/`.

- [ ] **WE177 — A jetty, a setback and an eave per storey.** `Storey.Jetty` (reach 1, joists as a laid log
  course) pushes an upper storey out over the one below; `Storey.Setback` steps it in; `Storey.Eave` hangs a
  course out at its head. The tiered tower and the half-timbered overhang of the Brittlebush boards. A reach
  that leaves the 20×20 footprint (`ST9`) is refused as a new house rule.

- [ ] **WE178 — A chimney rises through the roof.** `HouseStyle` states none. pgmvox's houses carry one by
  default, one column at a quarter of the frame's length and width, rising from the floor to two blocks over
  the roof's crown there, cobblestone under a cobblestone-wall cap (`pgm-studio-mapgen/freeform/lib/pgmvox/built/build.py:521-528`); the stack
  against the gable is a style's opt-in and is not this. Add it to `HouseStyle` as what it is made of, its cap
  and how far it stands over the crown, seated clear of the ridge cap and of a roof cut. Evidence: the snowy DTM
  map's hamlet of five round the green at (24, 30), y 13 (`SNOW.md`), the hybrid maps' byre, inn, cottage,
  lodge and store (`HYBRID.md`, both in `pgm-studio-mapgen/freeform/lib/studies/dtm-plot/maps/`), and the author's own Millrace houses, cobble walls
  under a slab and cobwebs (`pgm-studio-mapgen/review/rockymine-ruediger-millrace.md`). `docs/tools/sketch.md`.

- [ ] **WE234 — A door is stated, not given to every narrow opening.** `DoorBuilder.Lay` hangs a wooden
  leaf in every one-wide opening, and `RoomFrames.DoorWidth` shifts a stated width by one to centre it on its
  wall. The author's ruling: a door is placed only where it is stated, one leaf per block of opening, and only in
  an opening at least two tall; an opening need not be centred and may sit off to one side of its wall. `HS2`
  (`HouseStyleValidation.CheckDoorClearance`) keeps one job: every opening stays passable, at least one wide and
  two tall, so a three-wide, three-tall opening hung with cobwebs is as valid as a door.
  `docs/tools/sketch.md`.

- [ ] **WE180 — A heading on a placed house.** `HouseProp.Heading` in degrees, so a hamlet stops standing in a
  row (the author's review of Slatefold). A second stamper path over a turned frame, as pgmvox's `Frame` and
  framed `RoofField` do; a turned roof drops to cubes and slabs, and the cell outside the door is kept clear
  at any heading. Measured against `HouseStamper` before it is promised.

### Shapes


- [ ] **TS156 — An outline can be bent into a coast from the canvas.** `POST /map/{slug}/sketch/shapes/{id}/bend`
  resamples long edges, wanders the cut points and fits Béziers, optionally only on named shore edges; the canvas has
  no control for it, so any polygon — a hand-drawn one or a plan import's rectangle — is roughened point by point.
  Add a *Bend* action on a selected polygon (edges and wander as two sliders, a preview, one undo step) in
  `SketchInspector`, calling the route. `docs/tools/sketch.md`.

- [ ] **S59 — Per-vertex height is the headline feature and is found by accident.** The path is: select a
  polygon, read the one conditional sentence in the inspector, click a vertex on the canvas without moving it,
  then type into a field that appears in the panel. On the canvas a vertex handle looks exactly like a drag
  handle and its height is a bare text label, so nothing says a click-without-drag does something a drag does
  not. Make the height labels read as interactive (a pill or a hover state), and ideally let the label itself
  be edited or scrolled in place rather than round-tripping to the inspector. The shift-click 2–3 vertices
  slope-fit has the same problem and the same fix. The 3-D preview is where a height edit is actually legible
  and it now draws the built world, but it is a modal swap rather than a companion view, so it
  confirms an edit after the fact rather than while it is being made.

- [ ] **TS276** **Noise on an outline that is its own symmetry copy breaks the symmetry.** `MaskArea.Fanned` drops the
  copy of an outline that lands on itself, and `ToDrawn` then answers the place as it is, so both halves read other
  noise. An ellipse round the centre of a half-turned map differs in 768 of its columns as a rough `butte`, 256 as
  `noise` and 494 as `lumps`. The whole board already reads one half for both (`FoldedBoard`), and an outline that is
  its own copy should do the same. No stored map has such an ellipse round 0, 0; other centres and polygons are not
  counted.

## The shop: buying things in the middle of a match

- [ ] **PG16 — A spawner's drop height is the author's and nothing checks it.** `SpawnerIntent.At` carries a
  `Y` and the slice writes it verbatim, so a generator stated a few blocks low drops into rock and one stated
  high rains its stack down a cliff — neither says anything. A capture point has the opposite shape and the
  right one for ground: `ControlPointIntent.Anchor` states no `Y` at all, and the pad is cut into whatever the
  world build solved under it. A spawner cannot take that wholesale, because a generator on a built plinth is
  a real shape, so what it wants is a way to say *on the ground here* — an absent `Y` resolved against
  `terrain.SurfaceTop` at export, beside where the capture point's pad is cut
  (`GoalOperations.ControlPoint`). Evidence: `SpawnerGenerator` runs in the document pass, before the
  terrain exists, and `docs/pgm/shops.md` §10's worked example has to state `"y": 12` from a `column` read.

- [ ] **PG15 — A spawner's rate cannot climb as the match runs.** `SpawnerIntent` states one delay, so the
  corpus's commonest generator shape after the plain one cannot be authored: the same drop on the same region,
  restated with a shorter delay behind a time filter. It wants a list of rungs on the spawner — a delay and
  the minutes it starts after — with the slice writing one `<spawner>` per rung over the one pair of regions
  and minting the `<after>` filter each names, since a filter id is a feature the intent does not author
  either. Evidence: 369 of the corpus's 1,432 spawners carry a `filter`, and
  `ctw/mame_i_shrunk_the_pvpers` states each of its two gold-nugget generators four times — `8s` plain, then
  `5s` behind `after-30m`, `after-60m` and `after-90m`.

- [ ] **PG45 — A shop keeper may stand in the wall of a small room, on two sides only.** `ShopGenerator.Reach` keeps
  a keeper one block off the room's walls to the north and west, and lets it stand one block further to the south and
  east. Around a spawn at block (0, 0) with a wall at block 3 on each side, the keeper stops at -2 to the west and may reach 3 to the
  east. Keep both sides the same. It moves keepers only where the room is smaller than the place wanted.

- [ ] **PG46 — An approach wall over a seam of odd thickness leans the other way at negative coordinates.**
  `ApproachWalls.OverSeam` cuts the middle of the box toward zero: a box from 2 to 5 has its wall at 3, one from -5 to
  -2 has it at -3 and not at -4. A seam is two blocks thick, so nothing built today shows it. `ColumnRect.Middle`
  answers it.

## A first-time reader: the words, the sizes, and the help a tool owes them
A reviewer new to mapmaking read the studio cold and reported what stopped them. The copy pass and the
text-size setting have shipped; what remains is what a sentence cannot fix — a term with nowhere to be looked
up, and controls that behave unlike every other tool. `docs/client/writing-for-the-ui.md`
is the standard the copy is held to.

- [ ] **RP99 — A term inside a sentence is defined where it stands.** A field's `?` already defines its term.
  Left: an inline definition — the term dotted, its definition on hover or focus, a link to `/glossary#slug` — for
  terms inside descriptions, notes and readouts, and a longer guide entry on a glossary term.
  `docs/client/writing-for-the-ui.md`.

- [ ] **TS151 — The notes overview and the change history, laid out for the work.** The World counts sit on one
  row. Left: tabs (This view · Whole map · All) and a status select in place of the notes column's four filter
  chips, and History's Restore pinned in the inspector's footer above its edit lines. `docs/tools/sketch.md`.
## The studio's own icons: one glyph for one thing
`docs/client/icon-map.md` is the map: 511 icon assignments, where one picture stands for several things and one
thing is drawn several ways, and the order the move to the studio's own glyphs takes.

- [ ] **C109 — The studio's own glyph for each thing that collides.** *Parked (author): choosing among the first
  drafts — 20 sketches across `pgm-` and `deco-`, one for each thing a reader picks among kinds, each beside the Lucide icons it replaces.* Then
  register the kept ones in `icons/terrain-icons.js` under their prefix, point every table in
  `docs/client/icon-map.md`'s collision lists at them, rename `terrain-hill` to `terrain-mound` with its modifier,
  and change the rule in `docs/client/ui-conventions.md` that names `terrain-*` alone.

- [ ] **C111 — The vendor scan takes only icon names.** The Lucide subset vendors every kebab-case literal in the
  client, so 37 of its 152 names are never drawn (*anchor*, *bed*, *road*). Scan only icon positions — `Icon=`,
  `data-lucide`, the icon tables — and regenerate. `docs/client/icon-map.md`.

## User Experience

**What the UX review of a recorded build found open.** Each entry was read off the recording and checked against
the client source.

- [ ] **TS219 — A paint rule row says what it does.** Rules are one row each, empty conditions read *Any*, and
  Coverage % replaced Bare share. Left: each row's summary built from what the rule sets (material · slope · y range
  · patches) rather than its name alone; only set conditions shown, with *+ Add condition* for the rest; and "all
  conditions must hold" said once. `docs/tools/sketch.md`.

- [ ] **TS220 — Every modifier row says its type, and the list scrolls to its pick.** Each op has its own glyph.
  Left: a muted type word on every row (the type is only the icon's tooltip), a scroll region for the Modifiers
  list, and the picked row scrolled into view as `SketchDressingList` does. `docs/tools/sketch.md`.

- [ ] **TS221 — Deleting a modifier says how to undo.** Delete sits at the inspector's foot (`TS229`). Left: after a
  delete, a notice "*name* deleted · Undo" whose Undo is the bridge's `history.undo`. `docs/tools/sketch.md`.

- [ ] **TS222 — The tree picker searches.** The picker is split into In use · Generated · Hand-built, hand-built
  folded behind *Show more*. Left: a search box with Species and Size chips over the grids, a height caption under
  each generated card, and a check mark on the picked card distinct from hover. `docs/tools/sketch.md`.

- [ ] **TS224 — Ground cover shows its density before a field is drawn.** The inspector draws no picture of a
  ground cover, because the plan view the pass rendered read as a flat green square, and four plants (cacti, dead
  bushes, mushrooms, lily pads) offer sliders on boards with no ground they grow on. Draw a density swatch from the
  sliders that reads at a glance, and show the plants the board can grow first. `docs/tools/sketch.md`.

- [ ] **TS225 — Review and the map.xml are reached by name from where a map is finished.** Decoration's way out is
  an icon-only rail glyph and an icon-only Download; the XML is read only in Configure. Add labelled *Preview as
  player* and *View map.xml* beside Download, and a legend under the eye picture naming monuments (which float by
  design), cores and the build area. `docs/tools/sketch.md`.

- [ ] **TS228 — Each modifier parameter shows what it does, as a short animation.** A `?` on a modifier field
  explains a parameter in words; a Ridge's *Wander* or a Butte's *Apron* reads better as the ground moving while
  the number sweeps. Render one looping vector animation per parameter from the build itself — the section
  through a sample patch at a few values — and open it in the field's help. `SketchModifierInspector`,
  `docs/tools/sketch.md`.

- [ ] **C107 — Drawing the land shows its fill and its mirror while it is drawn.** The lasso trace fills. Left: a
  fill on the polygon tool's in-progress preview, the symmetry images drawn at 40% during any draw, and the
  polygon's close target a 14 px ring that grows on hover. `docs/client/canvas-interaction.md`.

- [ ] **TL43 — Textured cards of one kind share a scale.** `StructureCard.Once` frames each tree, boulder and
  house part to its own bounding sphere, so a shrub and an oak fill their cards equally. Bound a library kind's
  set once and draw every card of it at that scale. `docs/tools/library.md`.

- [ ] **TL44 — The boulder picker draws with block textures.** The tree picker uses the library's textured cards.
  Left: `GET /api/terrain/boulder-forms` (`DressingPreview.BoulderFormCards`) still draws flat side-view SVG; route it
  through `StructureCard` with the studio's sprites. `docs/tools/library.md`.

- [ ] **C89 — A map can be deleted from `/maps`.** `DELETE /api/map/{slug}` ends a map and everything under it
  (`docs/tools/flow.md`), and the maps list has no control for it, so abandoned drafts and variants pile up.
  Add a delete action on a row for its owner and admins, behind a confirm naming the map, greyed with the reason
  for anyone else (the `WriteGate` pattern). `docs/client/routing-and-ia.md`.

- [ ] **RP105 — An admin can issue a token that acts as another member.** `POST /api/users/{uuid}/tokens`
  exists and `Tokens.razor` only issues the caller's own (`/users/me/tokens`). Add the member picker to the
  admin's Tokens page. `docs/access.md`.

- [ ] **B9 — Re-import a world from a zip or folder into its map.** *Parked (author): imports are not a priority.*
  Re-import from a URL, keeping intent, document, notes and changes, shipped (`POST /map/{slug}/import-url`,
  Configure's *Replace the world*). Left: re-import from an uploaded zip or a folder, and telling the author when the
  re-scan changes the island set, so the island-to-team map is checked again. `docs/tools/configure.md`.

## The tool hosts and their bridges: one shape for save, feed, selection and the verb table

## Refactoring and cleanup

The layout generator is frozen (author): a change to its code stays here only where every composed board comes
out byte-identical, and the rest of its work waits in `docs/generator/ideas.md`.

- [ ] **RP163 — The camera of a suggested view has its own sight line.** `WorldViews.Clear` samples the line from the eye to
      a room four times per block and keeps its own list, `SeenThrough`, of blocks a camera sees through. Ask
      `Sight.FirstBlocker` and `BlockRead.StopsSight` instead, and drop the list. Another camera can be picked, so show
      the views before and after to the author.
- [ ] **RP167 — Two answers to which columns a line passes.** `Column.PassedTo` reads a line three times a step and names
      the columns a jump passes over; `Shape.Centreline` answers the same question for a drawn line. For the jumps of a
      walk the two name other columns in 16 of 80 offsets. Keep one. It changes which jumps are possible, so draw those 16
      jumps with the columns each answer passes, and wait for the author's word on them first.
- [ ] **RP170 — One convention for a block centre on the upper line.** `RegionSpan.Blocks` counts a centre that lies on the
  upper of two lines, as PGM does for a region. `Span.Between` and `Shape.Inside` leave it out, so two outlines that share an
  edge share no block. They part only where an upper line ends on a half: from 3 to 6.5 a region holds 3 to 6 and an outline
  3 to 5. No stored enclosure has such an edge. Settle whether drawn outlines keep their own convention; with one
  convention, one of the two members goes. `docs/pgm/new-map-authoring.md`.

- [ ] **RP171 — A code check counts the measures that ask for a piece alone.** A measure of a room asks
  `Subject.BlocksIn` or `WorldProvenance.WholeOf`, which hold its pad too. `BlocksOf` leaves the pad out. Six calls are
  left in Measures: five ask for one named part, which no pad has, and `Relations` joins neighbouring pieces one by one.
  Add a rule to the readings family that counts `BlocksOf(` in Measures and Criteria without a named part.
  `docs/project-structure.md`.

- [ ] **RP169 — Two members answer the place beside a line.** `Shape.PointBeside` turns off a direction smoothed over a
      reach, which `Build/Brushes/Tunnel.cs` asks. `Shape.PlaceAlong(arc).Beside` turns off the leg the arc lies on, which
      `SideLoft` and `ShapeEdges` ask. Along a straight leg the two agree, and at a bend they name different points. Decide
      whether one member with a stated reach answers both. It moves blocks at the bends of a tunnel or of a lofted side,
      so draw both answers and wait for the author's word on them.
- [ ] **RP172 — Ground rounds a height to a course in three ways.** `Column.CourseNearest` takes a half up, in
      `SketchTerraform` and for a region in `SketchRasterizer`. `Math.Round` takes a half to the even course, for the floor of a
      shape in `ShapeLoft` and for a layer's `BaseY` in `SketchRasterizer`. `MidpointRounding.AwayFromZero` stands in
      `ShapeMesh` and `SideLoft`. They differ only where a height sits on a half. Keep `CourseNearest`, list the stored
      boards whose blocks move with coordinates, and wait for the author's word on the pictures.
- [ ] **RP165 — A point edit at every image asks Geom.** `Refinement.AtEveryImage` in `Export/Authors` holds the last three
      geometry hits of the composer's clean-up. Two order the points inserted on one edge by the sum of their distances
      along x and z, and one asks the fold for the image of a stated point. Give Geom how far along an edge a point lies,
      and the image of a loose position. Show that the points land in the same order for every stored refinement.
- [ ] **RP175 — Two answers to how high and how wide a region reaches.** `RegionBoxes` in Pgm answers the blocks of a
      region as boxes with their heights, for the declared places and the blocks a map erases; `RegionFootprint` answers
      the span of heights beside the columns, for the walk and the goals. `RegionFootprint.Reach` and `RegionBoundsDeriver`
      both answer the rectangle round a region, one over the document and one over the typed regions. Let the boxes ask
      the footprint, keep one rectangle, and list every stored map whose declared places or erased blocks change. A sphere
      is read at its widest: in 74 published ones, 488 rim columns hold no block centre, since the centre lies between courses.
- [ ] **RP180 — The middle cell of a ground artefact asks Geom.** `GroundArtefacts.Artefact` takes the cell nearest the
      mean of the artefact's cells by summing squares in place, the one geometry hit left in `Build/Render`. `Columns.Middle`
      rounds that mean to a block, so of two cells side by side it names the second, where the read names the first. Let one
      member of `Columns` answer the held column nearest the mean, or let the read take the other cell, and count the
      artefacts on the stored boards whose named cell changes.
- [ ] **RP181 — The middle of a box asks Geom.** `GridReads.Markers`, `MapReport.OfAsync` and `MapReport.Pictures` take
      `(Min + Last) / 2` rounded toward zero, 8 places. That middle keeps mirrored boxes alike: columns -10 to -7 give -8
      and their image 6 to 9 gives 7, which mirrors to -8. `ColumnRect.Centre` answers the lower middle, -9 and 7. Let one
      member of `ColumnRect` answer the middle that mirrors, and let the 8 places ask it. It is another question than RP180,
      which takes the held cell nearest the mean of a group of cells.
      Three places in `Export/Request/WorldViews.cs` belong to it, and the code check does not see them: `Middle` shifts a
      rectangle by half a block to get its centre, `MiddleColumn` cuts that centre toward zero, and `Framed` rounds the eye's
      place with `Math.Round`. The honest form is `Column.Holding` of the true centre moved along the way. It differs only
      where a half is exact, and there the camera moves by one block.
- [ ] **TS273 — The suggested views ask the one line of sight.** `WorldViews.Clear` reads the way to a thing at four places a
      block, and it passes over the corners of some blocks. `Sight.FirstBlocker` walks every block on the line. With that
      walk 30 of 2,037 suggested views on 226 stored boards take another stand: `spec-tour-composer` looks at its first wool
      from (-9, 84) in place of (-9, 87). `Clear` also asks the eye's own block, which `Sight` leaves out. It waits for
      Michael, with the other walks of a ray through blocks.
- [ ] **TS274 — The theme census of a large board takes most of a minute.** `ThemeCensus.ThemeOf` goes through every paint step
      for every column. On `spec-gc-frostvault` it took 51 s with four boards at work at once, on `spec-fable-millrace-revamp`
      5 s, and 39 ms on the median of 226 stored boards. Let the build record answer the last paint step under a column's
      top, and hold the census to the same rows.
- [ ] **RP183 — The last places that read a sketch ask Geom.** Four are left. `Refinement.AtEveryImage` turns a point edit by
      `Fold.Point` and orders the inserts of one edge by the sum of both axis spans; `Polyline.Length` would order two points
      beside the edge otherwise. `SketchLayoutCheck.TooLarge` images a box and `PropPieces.Copies` a frame and a line: both are
      the reader, which the rule `geom-symmetry` names and its list of callers lacks. `FootprintProbe.Request` names
      `SketchLayout` to declare the schema of its route, as 16 places in the Api do. The author decides whether the check
      allows the reader and a declared schema. The rule on sketch types counts written names only: 21 members of
      `SketchRasterizer` and two of `SketchTerraform` (`TopsOf`, `RunStack`) still walk the layers or modifiers of the sketch
      they are handed. The author decides too whether the build may do that.
- [ ] **RP176 — The outlines of a map with many open regions take seconds.** The editor's region tree of `the_funky_queen`
      (559 regions, 1.5 million columns in its frame) takes about 4 s, where the median map takes 7 ms. It reads 238 regions
      that cover 22 million columns: 1 s goes into the reading and 2.5 s into `RectilinearUnion.Rings`, which walks the rim block
      by block through a set of edges. Let `Rings` go run by run, and read a region once where the tree names it twice.
- [ ] **RP177 — The recorded corpus goldens are out of date.** `PgmStudio.RoundTrip -- --goldens` reports 442 of 1,147 maps
      moved and 11 new on an unchanged main, so the net catches nothing. Find the changes that moved them, and record the
      file again once each is known to be meant.
- [ ] **RP178 — A goal without a height is looked for on the lowest floor.** `NavPoint.Seat` takes the lowest place of a
      column where the region states no height. In `koth/sandy` the middle of Hill B is the column -892,-642, which has the
      hill at 17 and a closed pocket at 2, so the hill is reported as cut off. Ask for the place that joins the other goals.
- [ ] **RP179 — Two answers to the mirror image of a point.** `HalfPlane.Image` rounds as PGM's `MirroredRegion` does, and
      `RegionFootprint` asks it for the columns of a mirror region. `Reflection.Point` divides by the normal's square, and two
      places in Pgm ask it: `RegionBoundsDeriver` for the bounds of a mirror region and `MapParser` for the block a monument
      stands on. For a mirror at an angle they differ in the last digits, which decides a block whose centre lies on an edge.
      A board's own symmetry asks `Fold`, not these. Keep one, and list the monuments and bounds of stored maps that move.
- [ ] **G306 — The gate asks for the size of a room as a criterion.** `BoardGate.Dropping` picks one finding of `RoomCheck` by its
  rule beside the criteria of `Asked`. Let the space of `BoardReading` carry the stated rectangles of the rooms, ask
  `SizeCriteria.RoomWideEnough` in `Asked`, and take the pick out.
- [ ] **G305 — Two teams of a four-team board share ground.** The composer turns one team's ground by a quarter and never asks
  whether the images touch. On 9 of 40 four-team boards a wool room lies against another team's ground or over it: 30 players
  seed 5 lays two teams' wool rooms over each other by 8 by 8 blocks. Drop such an attempt in `BoardGate`, on a criterion
  that keeps the ground of two teams apart; the author says how far. No board of the library has four teams.
  `docs/tools/generator.md`.
- [ ] **G303 — One fixture too many.** Fold the fixture `two-teams-one-wool` into `two-teams-two-wools`.
- [ ] **RP146 — An imported map's includes are not stored.** `Serializer.ToDict` writes no includes key, so a
  stored map's XML is composed without the `<include>`s its source named, and `XmlChecks.UnresolvedIncludes`
  (`ED5`) can report only the standard includes `MapXmlFile.Includes` adds. Store the ids on the document,
  with a migration that re-reads every stored source so no row is left without them, write them back in
  `XmlWriter`, and hand them to the check. Evidence: `grep -rn "\.Includes" src` finds `MapParser`, `XmlWriter`,
  `MapStandards` and the water-lane pair, and nothing under `Data`. `docs/pgm/include-resolution.md` §5 states
  what holds.

- [ ] **RP182 — Saving the intents of two maps at once can answer 500.** `MapWriter.ClaimAsync` rewrites all entity
  rows of a map, `DeleteEntitiesAsync` first and `WriteEntitiesAsync` after it, inside one transaction. Two maps saved at
  the same moment can lock each other's index ranges, MariaDB ends one of them as a deadlock, and nothing tries again.
  Run the claim again when MariaDB answers with a deadlock, and test it with two maps saved in parallel. Evidence: met
  three times on main while a script saved several maps at once over `PUT /api/map/{slug}/intent`.
- [ ] **RP173 — Where a player stands in a column is answered twice.** `Cover.LowestStanding` in Measures reads
  the blocks that are in the way, and `Walk.Standing` reads solid runs and never stands on what a prop laid. The
  reach report asks the first, the walk the second. Give both one answer and list the columns of the reach report that
  change on the stored boards. Evidence: `GroundReach.Read` and `Walk.cs` line 223.

- [ ] **WE269 — The settings of a cave are data.** `CarveGround`, `CaveDressingSettings.SampleOf` and
  `FluidSettings.SampleOf` are functions inside settings, so the record cannot say what a cave or a fluid was built from. Hand over columns with courses, as a wall does with
  `ColumnCourse`.

- [ ] **WE293 — Kept clear ground is a keeper that has a name.** A fluid that finds its bed kept clear raises "fluid held
  dry" itself (`FluidOperations.HeldDry`), while a road that loses blocks is read off the record (`WithheldBlocks`). The
  kept clear mask is a region grown by a margin, and it holds built cells too, so no piece or region of the record names it.
  Give the mask a name in the record, then read the dry columns as blocks not laid and drop the complaint in the operation.
  `docs/world-export/sketch-world-export.md`.

- [ ] **WE253 — The site checks of a building are criteria.** `HouseSite.Declines` asks whether the site is level by hand,
  and `SiteDig` how deep it is dug. The seat query (`ClaimRaster`) reads its own mask, where ground kept for a spawn hides
  the lane before its door, so it offers a building a seat the build declines. Let both ask one list. A house's recipe names no foot, so
  `PropChecks.OnFoot` asks through a made step with two feet, walls and eaves, and the finished map asks a laid house none of the
  prop criteria. `PropLanding.Cut` reports by hand what `prop keeps its blocks` measures, and `PropOperations` still asks for the kind to leave a boulder and a house out of it. The region `drawn object` goes once drawn
  structures are pieces of a recipe. `docs/world-export/sketch-world-export.md`.

- [ ] **WE287 — The goal read names what laid blocks in its own words.** `GoalAnswer` writes "mostly by <step>, such as (x, y, z)"
  from `Contents.LaidMost`, while a finding names its causes through `Causes`, copies folded and with shares. Let the goal
  read answer the same causes, then `Contents.LaidMost` goes. `docs/refusals.md`.

- [ ] **WE288 — A road that ends at a door under the eaves counts as inside the building.** `stroke outside buildings`
  leaves out only the outermost row of a house's columns, so a roof two blocks past the wall puts the doorstep inside.
  Michael: a road that paints neither the roof nor the inside is fine. Spawns and wool rooms are left out of the rule
  for this. Part of the task that folds it with `road laid whole` (architecture page, tab "Feature by feature").

- [ ] **WE289 — `house stands out` counts the roof with the walls.** The spawn of `spec-opus5c-culvergate` at (0, 57) has
  walls of brick and white under a roof as grey as its ground, and is reported at 68 percent, 65 being the most. Michael:
  walls of another colour are enough. This is likely a double: Michael says a check that reads
  the ground beside a floor and the blocks against it exists already. Look for it first, and drop this task if it answers.

- [ ] **WE290 — A house sunk behind a wall of ground is found by the wrong reading.** `house on gentle ground` takes an
  angle half the shorter side from the middle. It finds spawns that stand in a pit: on `spec-opus5-garsdale` the floor at
  (55, 83) is at 9 and the hill at (51, 83) at 18, on `spec-fable-millrace-revamp` the floor at (-91, 112) is at 30 and
  the terrace at (-80, 112) at 40. Michael calls both a fault of the map. It also reports a level floor beside a dyke
  three blocks high, (32, -81) on `spec-opus5-gallowsholt`. Read how far the ground beside the walls stands over the
  floor, and say that in the finding. Start from `StepReadings.SunkFloors`, which `floor not sunk` asks of objects, and
  widen it to houses and to more than one block. `docs/world-export/sketch-world-export.md`.

- [ ] **WE295 — A house, a chest and a stated recipe carry a `seed` that nothing reads.** `HouseProp`, `ChestProp` and
  `RecipeProp` store it and the schema offers it, so an agent who changes it gets the same piece and no word about it.
  Drop the field from the three records, take it out of the stored maps with a migration, and take the seed out of
  their inspectors. A fluid lost its own the same way. *Evidence: `Seed` of a tree, a boulder, a cloud and a ground
  cover is read in `SiteReadings.cs` and `FloraOverlay.cs`; no line reads the other three.*

- [ ] **WE291 — The distance of a house to a goal is asked per kind of goal.** One limit holds for monuments, cores, control
  points and flags, and a seal is left out by two region words of its own (`PlayRegions.GoalNoSeal`, `GoalMarkerNoSeal`).
  Michael expects other numbers per objective. Ask each kind with its own limit, a seal being a kind without one, and
  take the two words away. Until then no third word joins them. `prop off goal` asks an
  ordinary house too and refuses to place it beside a seal, so the limit per kind covers the prop rules as well. `docs/world-export/sketch-world-export.md`.

- [ ] **WE263 — The rim of an enclosure is one piece per image.** `RimRecipe` lays the bedrock round every image as one stamp
  under `enclosure:<id>#0`, because the ground parts of an enclosure share that id over all its images. Every other recipe
  has one piece per image with a frame of its own. Waits for the ground to be made of pieces, and is part of that task.
  `docs/world-export/sketch-world-export.md`.

- [ ] **WE254 — A block without an owner is no stand-in for the ground.** `PropChecks.Kept` lists what stands in a tree's
  way by the piece that owns it, and gives a block the record does not know to `GroundSteps.Rest`. Once every course of the
  ground is a piece, the fallback goes and an ownerless block is a fault. `docs/world-export/sketch-world-export.md`.

- [ ] **WE274 — A copy of a boulder reads the ground at its own place.** `SiteReadings.Boulder` takes the height of a copy over
  its bed from where the boulder was drawn, so a copy on ground of another height stands too high or too low. Read at each
  copy's own place, one of 127 stored boards changes: on opus55-sootcombe the boulder `mid-1` moves in 76 columns and
  a symmetry complaint goes. Show a picture of it before the merge. `docs/world-export/sketch-world-export.md`.

- [ ] **WE275 — Two copies of a tree on one trunk are one piece for every kind.** `PropOperations.Owned` gives a tree's copies
  that stand at one place the id of the first, so that both turns of its crown are recorded under one tree. The other
  kinds list each copy. The reader states it once for all kinds: copies with one origin share an id, or the second is not
  made where it is the same body. The proof is the record of the boards with a prop on the centre. `docs/world-export/sketch-world-export.md`.

- [ ] **WE280 — A copy in a row of stages is laid without a list of all its blocks.** `StageCopyRecipe` states a copy as one
  list of every block of its world. On `spec-gc-hollowcrown`, four copies, that costs 350 MB at the peak (1310 MB, 964 MB
  before) and 3.3 s. The deployed studio builds three at once on 4 GB, so three such rows need about 3.9 GB. Laying a copy
  chunk by chunk ends it, or a stamp read from the runs of the world. Take it up when a row is refused for memory, or when
  the limit of three is raised. `docs/world-export/sketch-world-export.md`.

- [ ] **WE276 — A drawn wool taken from a chest is asked whether the chest is there.** The studio writes a spawner for
  every wool except one whose `supply` is `chest` (`WoolGenerator`), so only such a wool can be without a source or run
  dry. Write the criterion over the built world the day a stored board states one: on 24 Dec none of the 84 wool boards
  and no mapgen spec did. Until then only `GET /api/map/{slug}/wool-availability` asks `WoolSources`.
  `docs/world-export/sketch-world-export.md`.

- [ ] **WE284 — The readers of whole ground moves ask the pieces.** `BuildGround.WholeMoves` puts the moves of the pieces
  together again for two readers: `StageWool`, which asks what moved a column last, and `OwnCourses`, which asks what a
  standing shape added to it. A `PieceMove` holds both answers. `OwnCourses` counts the courses a shape draws and not the
  ones it lays, so a shape that overlaps its own team image needs a look first. The ground checks read the solver's own
  moves. `docs/world-export/sketch-world-export.md`.

- [ ] **WE281 — Every finding names its piece by the record's id.** On 78 boards the findings name about 2,750 subjects, and
  some 65 percent are ids of the build record (`house:kiosk#0`). About 40 rules name the author's id alone (`spawn-red`), a
  zone (`build-17`) or a coordinate (`8,-33`). A reader who sorts findings by piece therefore sees one piece under two names.
  `PieceNames.Called` joins the two names for the filter only. `docs/refusals.md`.

- [ ] **WE282 — A finding about a build zone without an id says which zone.** `ZoneAt` in `RegionReadings` names a zone by its
  id, and an empty id gives an empty subject. "zone ends with land" on `tour-crossing` reads "fails , 20 blocks from
  (-31, 0, -32) to (-31, 0, -13)", three times for three zones, and the filter by piece cannot reach them. Either the reader
  gives every zone an id, or the finding names the zone by its place in the list. Ask it of every finding about a zone.
  `docs/refusals.md`.

- [ ] **WE279 — The size of a board is asked once.** An export and a pre-flight call `SketchLayoutCheck.Check` twice for one
  layout: `MapExport.TooLarge` before the build, and `SketchLayoutCheck.Judge` again among the findings of the stored
  documents. Each call walks the ground of the whole layout. What the second walk costs is not measured. The project thread
  "Measure what resuming builds saves" looks up the time of the checks and takes this with it. The findings stay the same.
  `docs/world-export/sketch-world-export.md`.

- [ ] **WE261 — A wool door and the redstone line ask one land.** `WoolDoors.Over` rasterizes the whole layout, so a
  boulder or an object beside a wool room counts as ground for the side its door opens on. `WoolLines` leaves the layers
  of things out (`BuildGround.Land`). Read the door from the same land, and count the stored rooms whose door moves.
  `docs/world-export/sketch-world-export.md`.

- [ ] **RP168 — A line from a block to itself is that block.** `Shape.Line` over two equal points holds no block, so
  `StructureRecipes.RedstoneLine` answers a line of one block itself. Let the line of Geom answer it, with a test, and
  take the case out of the recipe. `docs/project-structure.md`.

- [ ] **WE256 — Snow stacks in layers and moves with the terrain.** `SnowDepths` works out one depth for each column before
  `OverlayOperations.Lay` lays it, so the snow is a single material. Layered snow needs three things: entries that stack in
  one column with a depth each, a depth that follows the slope below through the ground's shape, and a mask that asks what
  the layer beneath is. The author named it as the harder half of the cover. Waits for the ground to become pieces, since
  the layers ride on them. `docs/world-export/sketch-world-export.md`.

- [ ] **WE257 — The record lists every piece of cover.** `OverlayOperations.Lay` lists a stroke, which has a line for its
  shape. Flora and the snow of a theme lay blocks under a piece the record's list does not hold, because the list wants a
  shape. Give both the area they cover as their shape and list them, then drop the test for a line.
  `docs/world-export/sketch-world-export.md`.

- [ ] **WE258 — A cover's material is the one material format.** `CoverEntry.Material` is a function from a position to the blocks
  of a stack, because the format of `Build/Paint` lacks two things: a material that answers several courses, such as a
  cactus or a tall plant, and a pick among block lists by noise, such as the flowers of a meadow. Add both to the format
  and state every entry of `FloraOverlay`, `SnowOverlay` and `StrokeOverlay` in it. `docs/world-export/sketch-world-export.md`.

- [ ] **WE260 — Small ends of the cover.** `MaskPosition.Around` may be null, so a mask that looks beside its position throws when
  the paint asks it: such a mask says what it needs. `DressingPalette.Stamped` is a block list made by a predicate over
  ids and belongs with the named block groups. `SnowOverlay.LayerAt` and `SnowOverlay.OpenGround` are readings of the site
  written in the cover. `docs/world-export/sketch-world-export.md`.

- [ ] **WS108 — The isometric's faces ask `Shape.Area` for their pixels.** `BoardIsometric.Spans` fills a face by hand.
  Both test a pixel at its centre and differ only where a centre lies exactly on an edge: at scales 1, 3, 7, 11 and 15 of
  1 to 16, by a few pixels a face. 3 is the default scale, so every picture changes slightly. Look at one before and after,
  and check that two adjoining faces leave no gap. The hand fill is half open the other way round, which the rule for a
  shape drawn once over the centre leaves alone. `docs/world-scan/read-backs.md`.

- [ ] **RP130 — A scale word is read once.** The isometric reads
  (`BoardIsometricEndpoint`) and the terrain preview (`TerrainPreviewEndpoints`) each clamp `scale` by hand. Give them one
  reader that takes the least, the most and the absent value. `docs/world-scan/read-backs.md`.

- [ ] **RP166 — An island's bounds end one block past the island and are read as its last block.** `IslandDetector.SerializeJson`
  writes the exclusive maximum into `islands.json`; `IslandDto` documents it as inclusive. Of 75 maps on the studio, 53 have
  islands, 266 in all. The wizard shows an island's middle half a block too far on x and z, and scans one row and one
  column too many for wools and monuments; the review step reads the maximum right. Every stored file has the same end, so
  correcting the documentation and `AuthoringContext` (`CentreX`, `CentreZ`, `MapBox`) is enough and needs no migration.

- [ ] **WS107 — An island joined at a corner is outlined by one of its parts.** `IslandDetector` counts landmasses
  that meet only at a corner as one island, then outlines the largest edge-joined part alone. Of 10,407 islands on 1,265
  scanned worlds 722 lose ground that way, 38,060 columns on 186 worlds. tallow_weirgate shows 8,745 of the 20,921
  columns of its island (x -71 to 70, z -95 to 94). The wizard draws the outline and the symmetry is read from it, so
  both miss that ground. Write every part (`RectilinearUnion.Rings` answers them) as a `MultiPolygon` and let
  `islands.js` and `SymmetrySupport.ParseIslands` read it. A detected symmetry may change; list the maps.

- [ ] **GP1 — What counts as dead ground is defined anew.** The author, 24 Dec: it "has to be reworked from the
  ground up", and the footprint of a tree, a house, a stone or a painted path, "where players walk in the end to reach a
  monument from the spawn", is not dead. `WayGround` holds the second part: ground is dead that lies on no way between
  two spawns or goals (10 blocks of detour, 10 blocks round each place) and under nothing placed. `ground off ways`
  complains over 12 percent, which 107 of 201 boards are. On wide destroy boards the open width between the ways is
  dead (sciara 40 percent, russetford 47). On the six boards of 24 Dec what is left is ground beside objects, the rim,
  hills and rivers. Water does not count, or a map of nothing but water would read as fully used. Ground within 3
  blocks of a tree, boulder, house or object counts. Collect his verdicts on pictures of such boards first; the definition is his.

- [ ] **TS275 — The masks of the ground solve ask Geom at every column.** `MaskArea.E` asks `Ellipse.Out`,
  `Polyline.Nearest` and `Polygon.Contains` per column, each over a list of points, where it had one loop of its own.
  Ground solve on five stored boards, in ms, before and after: cinderhowe 16,085 and 17,757, frostvault 301 and 341
  (its part is the correction passes), hollowcrown 430 and 435, kettlemoor 59 and 65, tarnstead 49 and 51. Runs of
  one version differ by up to a fifth. A member of Geom that answers a whole box at once, as `Polygon.CentresInside`
  does, would win it back. `docs/tools/sketch.md`.

## Opening the studio to other people: sign-in, a server, and what a caller may ask for

The access rules, the Discord sign-in, tokens for callers without a browser and the read-only client are in
place (`docs/access.md`), and the studio runs at pgmstudio.de (`docs/deployment.md`). What remains is the
server's backups.

- [ ] **RP84 — The server's backups leave the machine, and a failed deploy says so.** Every dump in
  `/var/backups/pgm-studio` is taken before a deploy and sits on the disk the database is on, and nothing takes
  one nightly. A nightly timer beside `pgm-studio-deploy.timer` dumps the database and
  `/var/lib/pgm-studio` (the data-protection keys and the texture cache) to a Hetzner Storage Box over SFTP,
  keeping a week of nightlies and a month of weeklies. The same pass gives `autodeploy.sh` somewhere to say a
  deploy failed — a GitHub issue opened with a fine-grained token scoped to issues, or mail — since today a
  failure is only in the journal and `/var/lib/pgm-studio-deploy/failed`. `docs/deployment.md` *Limits*.

## The remainder: work no concept above has claimed

- [ ] **RP184 — A block in the sky hides the ground under it from `ground painted`.** `Relations.GroundPainted` judges the
      topmost block of each column, so a goal's marker takes its columns out of the count: 14 blocks fewer on the spec
      `map-bowl-ctw` and 28 on `sonnet55c-quarterhold` once markers over even goals are 4 wide. Judge the topmost block of
      the ground. The task that takes things in the air out of the ground may settle it.
- [ ] **WS109 — The ten small shapes of a ground are measures.** `GroundArtefacts` finds holes, lone blocks, spur tips, indents,
      ridges, trenches, fingers, gullies, straight edges and even stairs, and only its text and its picture ask for them. Lips
      and flat faces already stand in `GroundJoins`. Move the ten beside them once a criterion asks for one, so that a verdict and the
      text cannot differ. Decide first which of the ten a map is ever judged by.
- [ ] **WS110 — No reading answers a column made of other blocks than its image.** `Images.Unlike` compares air, fluid and solid
      with the first image, and only `MirrorReport` compares the blocks, with every image. On 53 stored boards 43 hold such
      columns, 7,544 together. Let `Images` answer both, every column named, and let the report ask it.
- [ ] **WS111 — One member answers the highest step to a neighbour.** `SlopeGrid.Build` and the relief table of `SurfaceReport`
      each loop over a column's four neighbours for the highest step between two heights of a surface. `Steps.Off` asks it of
      walked places only. Give `GroundJoins` the reading over a surface and let both ask it.
- [ ] **WS106 — A road beside a wall that took the whole column is read two ways.** `GET /stroke` prints the height the
  ground was shaped to under the wall, and `path walked along` judges no step there, because `HeightDifference.Standing`
  answers nothing where no ground is left. Give the station the word `wall`, as `GET /walk` does, and leave its step out
  of the worst one. Evidence: `opus55-rimeholt`, stroke `path-wool-a`, a wall at (-21, 74) and a step of -2 at (-22, 74).

- [ ] **WE231 — A layout write refuses a room style that does not read.** `PUT /map/{slug}/sketch/room-styles/{part}`
  and the intent write refuse an unreadable house (`not a house`, `RQ1`), but `PUT /map/{slug}/source` and
  `PUT /map/{slug}/sketch` store a `roomStyles.<kind>` that `HouseStyleJson.DeserializeOr` cannot read, and the
  build stands the bedrock box and says nothing. Refuse it at those two
  writes with the same refusal, naming the path that failed (`roomStyles.wool.doorway.door`). Evidence: a
  `roomStyles.wool` whose `doorway.door` is the slug `stained-glass-pane` (the JSON word is `stainedGlassPane`)
  was stored, and the export stood the wool rooms in the bedrock box. `docs/tools/sketch.md`.

- [ ] **TS245: A side's setback and rise drift along the line.** `SideLoft.Frames` draws each station's
  setback, whole-block rise and shelf on its own, so a side stating rise 0 to 2 stands 0, 2, 0 on neighbouring
  frames and lays a sawtooth of steps, juts and spurs. A side states stops along the line, each a station and its
  two ranges, and between two stops each station is drawn within a fifth of its range from the last; a cliff's
  shelf (`ShelfChance`, `ShelfLeast`, `ShelfMost`) drifts the same way. Evidence, from the author's walk of 8 and 9
  December (`pgm-studio-mapgen`, `studies/dtm-plot/walk-2026-12-08-feedback.md`): on `map-bowl-ctw` drifting sides
  move 31% of the hand-edited columns toward the author's heights and 5% away; on `map-snow-r8`, more away. `docs/tools/sketch.md`.

- [ ] **TE2 — Write `docs/tools/edit.md`.** The `TE` prefix obliges a document that does not exist. The region,
  filter and apply-rule editors (`RegionEditor`, `FilterEditor`, `ApplyRuleEditor` under `Pgm/Editing/`) and
  their two rules (`ED1`, `ED2`) are described nowhere, and the filter and apply-rule editors have no HTTP
  route, only the generators reach them. The document follows the seven in `docs/tools/`.

- [ ] **RP97 — The sketch layout's words are published sets.** `GET /api/kit.py` checks a word only where
  the schema lists it, and 44 of 574 string fields do: the layout an author writes most has none, so
  `SketchShape(relief_scope="hld")` is built and sent. Mark `[WordSet]` on `SketchShape.operation`,
  `relief_scope`, `stroke_edge`, `SketchLayer.kind` and
  `BoardGlobals.symmetry`, declaring each set in `Vocabulary` where it is not already; and publish `minimum`/
  `maximum` for the 0–1 shares (`FloraSpec`, `RoofStyle.Wear`) so the kit refuses `coverage=5`.
  `docs/architecture.md`. *Evidence: a constructor sweep against schema `a095aa2c71059f2c`.*

  *Evidence: 11 build specs in `pgm-studio-mapgen/specs` (`opus5-flintwick`'s `library_tree`, the
  `opus5b`/`opus5c` commons) copy a library tree's body inline, which a cut-carrying rule would still allow;
  the hand-written bodies among the specs' 37 inline bodies are the ones it would refuse.*

- [ ] **PG19 — The `resize` region is refused.** PGM's `<resize min max relative>` (`RegionParser.parseResize`,
`ResizedRegion`) moves a block-bounded static child's bounds out to `oldMin − min` and `oldMax + max` — `min` and
`max` read as fractions of the old size when `relative` — and stretches the child onto that box axis by axis, so a
circle becomes an ellipse rather than a ring around it. The parser does not read it, and `MapParser.EnsureSupported`
refuses the five corpus maps using it. Read it with that stretch in `RegionParser` and `RegionFootprint`, and take
it off the refused list. `docs/pgm/supported-maps.md`.

- [ ] **PG47 — The reader asks a core for its height and its leak together.** A core that states a `leak` and no `height`, or
  a `height` and no `leak`, gets the default for the other without a word, although the two decide one dig together. Add a
  `FieldRow` over `placements.cores` that raises `ObjectiveRules.PairedKnobs` (`DC2`), and give that constant its name,
  group and category. `docs/pgm/destroyables-and-cores.md`. *Evidence: nothing in `src/` raises `DC2`.*

- [ ] **RP155 — The plan migration writes a kind of piece that no longer exists.** `M0110/BoardCompiler.cs` builds each
  wool room's entrance line as `new PieceId("redstoneline", …)`, and `PieceId` refuses any word outside `PieceKinds`,
  where the line is `redstoneLine`. A database still holding a plan with a wool room entrance therefore stops at M0110;
  one migrated before the word check is not affected. State the kind as `PieceKinds.RedstoneLine`, with a case in
  `PlansBecomeSketchesMigrationTests` whose plan has such an entrance. Found by reading, not run.
