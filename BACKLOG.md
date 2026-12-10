# pgm-studio — Backlog (later)

The **long tail** — open work that isn't in the current focus. The active slice is in **`TODO.md`**;
shipped capabilities are in **`FEATURES.md`** (the Done column). Flow: **`BACKLOG.md` → `TODO.md` →
`FEATURES.md`**.

**Holds only open work:** `[ ]` to-do, `[~]` started-but-parked — **never `[x]`.** A task lives in
exactly **one** of the three files; pull one up into `TODO.md` when it becomes now/next (its id does not
change). Parked and deferred items stay here, flagged inline. Board rules live in `CLAUDE.md`
(§ "Status & task board").

**The sections below are concepts, not categories.** Each heading names one foundation — the house, the walk
every distance is taken with, what a gate fails to say — and gathers whatever entries spend it, whatever
their ids say. That is also how they are emptied: read the shared ground for duplication first, fix that, and
the entries above it come apart into work that fits in a paragraph. Pull a whole group up into `TODO.md`, not
a task at a time.

Task ids are a prefix + number, **globally unique and stable** across all three files; never renumber or
reuse. The prefix names the document the task must leave correct, catalogued in `CLAUDE.md`, and says nothing
about which section the entry sits in — the retired prefixes still on entries here (`B`, `S`) keep theirs
untouched.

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
  wedge, cylinder, sphere or torus with the form already chosen (`SketchTool.razor`, `asSolid` in
  `geometry/shape.js`, `addShape` in `sketch-bridge.js`), and inspector rows for an arch's rock `thick`, its easing
  powers and its `camber`, stated over the API today (`docs/tools/sketch.md`, *Solids*).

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

- [ ] **WE217 — Whether a schematic stands whole.** *Parked on a decision.* A `SchematicProp` goes through
  `Decorator.Fan` with the clip's allowance, as a tree does, so a hand-built body may lose up to 8 blocks or half
  of itself to what stands there and still be placed. A house and a boulder are held whole (`DR-CUT`,
  `WorldChecks.PropsStandWhole`). The question for the author: is a hand-built body held whole like a building.
  With a yes, its loop in `src/PgmStudio.Minecraft/Dressing/Decorator.cs` passes `whole: true` and files a
  `PropStamp`. `docs/tools/sketch.md`.
- [ ] **WE218 — One layer of snow on a tree's crown.** *Parked on a decision.* The stepwise Python lays a single
  snow layer on exposed leaf tops (`snow_on_crowns`); the author's walk names snow columns on trees as a fault,
  and `PT6` complains of any snow on a tree's block. The question for the author: is one layer on a crown wanted.
  With a yes, a step after the `snow` stage lays it over the snow line and `PT6`'s tree half allows exactly one
  layer on a leaf top. `docs/tools/sketch.md`.
- [ ] **G302 — A composed board's markers carry an id.** *Parked on a decision: it changes what the composer
  makes.* `BoardVoids.Declare` mints marker ids as a side effect of `BoardModel.Parse`, so a composed board with an
  enclosed void stamps `spawn-1` and `wool-1` and one without stamps `0` (`BoardCompiler.cs:622`).
  `Composer.Assemble` would give each spawn and wool marker its `kind-n` id, so a composed intent's stamp ids do
  not depend on whether the board had a void to declare. `docs/generator/vocabulary.md`.
- [ ] **WE214 — Which pass a schematic's columns are recorded under.** *Parked on a decision.* `Decorator`'s
  `Cover` records a schematic's columns as `ProvenancePass.Prop`, so the `?subject=made` render leaves a
  hand-built body out while it shows a made thing drawn out of layers (`WorldProvenance.cs`,
  `RenderCategories.cs`). The question for the author: is a hand-built body a prop or a made thing in the
  build record and its pictures. `docs/tools/sketch.md`.
- [ ] **WE213 — Nothing keeps a cloud out of reach.** *Parked on a decision.* A `cloud` prop states its own
  course `y`, and `DR-CUT` only turns it away where it would meet something standing. A cloud stated four blocks
  over a hill is glass a player stands on, and no walk or objective
  rule stands on one. The question for the author: the least clear height between a cloud's underside and the
  ground beneath it, and whether it is measured from the ground or from the build ceiling. With the number, it
  is one check at the `World` station over `WorldProvenance.AloftAt`.
- [ ] **WE212 — Where the studio holds a stepwise board's steps.** *Parked on a decision.* A stepwise map's
  ground is stated by a board script in `pgm-studio-mapgen`, so `GET /map/{slug}/stages`, `?stage=` and
  `GET /map/{slug}/record` cannot rebuild it: the studio holds no steps. Three ways: the map stores the ground's
  runs and its record, and the views replay those; the map stores the step list as a document the studio runs;
  or the per-step views stay the script's (`WE198`) and a stored stepwise map shows the build's nine stages
  over a ground it takes as given. `docs/world-export/sketch-world-export.md`.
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

## The configure wizard: a map built from what an author states it is

The guided wizard at `/maps/{id}/configure` (UI label **Configure**) that builds a map from declarative
intent (`docs/pgm/new-map-authoring.md`; backend + every page-order step are landed —
`FEATURES.md`).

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

- [ ] **TC9 — The configure tool cannot place a shop.** The API is the way in — an agent adds `shops` to the
  intent it already posts (`docs/pgm/shops.md` §9) — and the wizard has no step for it. What the step states
  is the menu: a name, a currency, and a list of material/amount/price rows. Where the keepers stand is
  derived unless one names a place of its own (`docs/pgm/shops.md` §9), so the step offers the place and
  fills nothing in where the board says nothing.

- [ ] **TC28 — An island's team follows the island, not its number.** `IslandAssignment.Assign` writes
  `intent.IslandTeams` once, when the composer hands a board over, keyed on the ids the islands feature numbers in
  scan order. An edit that changes which island scans first renumbers them, the stored teams swap, and `OB35`
  then puts every wool on the other team's island. Key an assignment on a cell the island holds, so that a
  renumbering leaves it on the island it was made for. Evidence, the composed Clamp (seed 118, players 20,
  rot_180) with `wool-a-9` enclosed: the enclosure's surround widens the +z island to x -50, island 1 moves from
  x -48..44, z -112..-24 to x -50..48, z 24..112, and four `OB35` complaints follow; swapping the two stored
  teams clears them. `docs/tools/configure.md`.

- [ ] **TC16 — The Build phase offers the build mode.** `BuildIntent.Mode` (`void`, `never`, `only`, from
  `BuildModes`) and `Materials` are stated on the intent and nowhere in the wizard: a select beside Build
  height showing the default `BuildIntent.ModeFor` takes, and a material list where the mode is `only`.
  `docs/tools/configure.md` §*Build*.
- [ ] **PG24 — Jump pads.** `MapIntent.JumpPads`: a box, a velocity turned with the symmetry, a pad block and
  `safe`. `JumpPadGenerator` writes `<apply region velocity>`, which already round-trips
  (`XmlWriter.cs:879`); a safe pad adds pgmvox's fall variable and fall-damage deny (`play/rules.py:477`). The
  launch is checked against its landing with pgmvox's `solve_launch` (`core/move.py`), ported beside
  `PgmStudio.Geom.Jump`. 215 corpus maps write `velocity=`. `docs/pgm/new-map-authoring.md`.

## The sketch tool: shapes, islands, and the ground they become

The depth pass has shipped (`FEATURES.md` — select/drag, rotate, scale/squash, split, selection highlight);
what is gathered here is the parked and dormant slices of the same surface.

### Painting terrain

- [ ] **TS51 — A paint scoped to the shape being edited.** `POST /map/{slug}/sketch/paint` paints the whole
  board on every settled edit while the Blocks overlay is on (`PAINT_DEBOUNCE_MS`, `sketch-bridge.js`), and the
  cost tracks the board's painted area. A bbox or shape filter on the route would make a one-shape repaint
  proportional to that shape and would buy a scoped isometric preview of the selection in the inspector. Worth
  it only on the largest boards. Evidence, `TerrainPreview.SketchPaintCells` over the stored layouts that read
  on this branch: 35,782 painted cells at 0.4 to 0.6 s, 27,588 at 0.21 s, 12,000 to 16,500 at 0.09 to 0.15 s.

- [ ] **WE46 — A building is told when it is walled in its ground's colour.** Ore walls are refused (`HS5`). Left:
  a complaint for a house whose wall material and the ground ringing its footprint resolve to one `TerrainPalette`
  family — the house analogue of `DR-TONE` (`RockTone.cs`), raised where `SketchMaterialGate` reads the ground.
  `docs/tools/sketch.md`.

  *9 of 50 buildings on the spec boards are walled in the ground's own family — `opus5-siderite-bowl` puts
  three grey-stone houses on grey stone, `sonnet-gantry` two brick houses on brick.*

- [ ] **WS93 — The column read says what chose each block.** The build record keeps, per column and layer,
  the theme, the band of the surface course and the paint rule that laid it (`ProvenancePaint`,
  `GET …/record`). Nothing records what chose a block under the surface, so a wrong block in a wall or a fill
  can be read and not traced. Record the paint's choice per course (theme, band and the pattern entry it
  resolved to) in the build record beside the stage that laid the course, and print it beside each block in
  `GET …/column?format=text`. `docs/world-scan/read-backs.md`.

### The finished sketch's scan

- [ ] **WE235 — The build record names the drops each ground step makes.** `GET /map/{slug}/record` gives each
  step of the ground's history its columns, courses and reach, and says nothing of where a step leaves its ground
  3 or more blocks above or below the ground beside it, the threshold the pgmvox comparison was read at. Under
  each step's row, list every drop of 3 or more along the border between the columns it wrote and a neighbour it
  did not, with the surface as it stands after the step: one line a straight run of equal drop, naming the
  neighbour's stage, the cells, both heights and the drop, as `drop 5 at x -3..8, z 99|100, 18 → 13, against shape
  land`. It lands beside `BuildStage` in `WorldProvenance`, filled where `ground.History` is built, and
  `RecordReadEndpoint` prints it. Evidence: on `map-bowl-ctw` (`pgm-studio-mapgen`) `enclose lane flights` lays
  its flat place 5 under the hub at x -3..8, z 99|100 and 5 to 9 under it along both sides, and `enclose lane cheeks` stands its foot 9 under it at
  x -6..-4 and 9..11, z 109|110; the record names neither. `docs/world-export/sketch-world-export.md`.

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

### A made thing is a third kind, and it is drawn out of layers

- [ ] **WE74 — Why a made thing on shared ground cannot wear a team's colour.** *Investigate before building;
  no new field is expected.* A `teamTint` resolves through island ownership (`TeamTerritory.DamageAt`), which
  is why an enclosure's walls under a team's island take its colour. A made thing whose images stand on one
  neutral or shared island resolves no team, so the restated Millrace states its statue twice with the blues
  swapped by hand (`specs/fable-millrace-revamp/build.py`). The sketch already gives every cell the team of
  the spawn image nearest it (`SketchGround`, `docs/tools/sketch.md`): find whether the painter can read that
  for a made layer, so one statue fans into a red one and a blue one. `docs/tools/sketch.md`.

### Dressing: what the pass can place

- [ ] **TL49 — The library seeds an `arceon` boulder.** `src/PgmStudio.Minecraft/Library/boulders.json` holds
  recipes of the four lobe forms and none of the fifth, so a fresh library offers no Arceon rock to place. Add
  one seeded recipe (`form: "arceon"`, size 4, the stone palette its neighbours use) and its line in
  `docs/tools/library.md`.
- [ ] **WE219 — The Arceon boulder takes the brush's height and width.** `Geom.ArceonBoulder.Body` scales its
  icosphere by `size` alone, so the port draws only the brush's round rocks. The brush also states `height` and
  `width`, which is what makes a flat slab (size 13, height 3, width 11) and a standing stone (size 3, height 8
  to 9). `BoulderStyle` and the library's `boulder_style` row gain both as optional numbers, read by the
  `arceon` form, with the migration that carries every stored row. Evidence:
  `pgm-studio-mapgen/freeform/lib/studies/dtm-plot/boards/design16.json`, `rocks.items`: 10 of 17 brushes state
  a height.
- [ ] **WE220 — `DR-CUT` reads a boulder on a slope as cut.** A boulder's stamp lists every block of its body,
  and on sloping ground the fan skips the cells below the uphill surface that are not flagged buried
  (`Decorator.cs:2014`), so `WorldChecks.PropsStandWhole` counts the ground there as missing rock. The
  comparison takes the stamp's blocks that stand above the ground it was placed on. Evidence, reproduced on
  this branch: a size-6 boulder at (30, 30) on a grass-over-dirt plane rising toward +x stands whole on the
  level and has 16 to 349 blocks missing on 15° and 30°, for every form and seeds 3 to 5; every missing
  position holds grass or dirt, the first at (29, 36, 30) on 30°.
- [~] **WE222 — A buried cell keeps off a road and off an earlier prop.** A boulder whose kind rests its edge
  on routes seats its outer ring on paving (`src/PgmStudio.Minecraft/Dressing/Decorator.cs:2211`), and its buried
  cells there write over the paved course, as they write over a block an earlier prop of the same pass set
  (`:2017`): the build record holds neither until the props stage closes. The pass keeps the blocks it has laid,
  and a buried cell writes only into air or the ground's own. To decide first: whether a ring held off the paving
  rests on the road and leaves its stamp short of those cells, or is declined. `docs/tools/sketch.md`.
- [ ] **WE223 — A build area under a roof gets its marker lines.** The lines stand where they stand on any
  map: redstone at y 1, two blocks out from the build area, round it. `BuildMarkerStamper` decides which sides
  face the void by column against `terrain.Ground` (`src/PgmStudio.Export/WorldBuilder.cs:394`,
  `BuildMarkerStamper.cs:74` and `:85`), so a gap in a lane under a roof has no side that counts and no line is
  drawn; the sides of such a gap are read from the build area itself. Evidence: `map-hybrid-r7`, `build-area-2`
  x 18..26, z 59..63, no redstone within x 10..34, z 50..72. `docs/tools/sketch.md`.
- [ ] **WE239 — An enclosure's cheek walls, both flights and the face over a lower roof are structure.**
  *Author's ruling:* made marks a structure, not a roof. Cheek walls of every form, level or angled, and the
  attackers' and defenders' ramps into the hall are the enclosure's, painted by its theme and never the ground's;
  the flat place stays ground. `Enclosure.Columns` lays the treads past the surround and the cheeks in the drawn
  layer's slot, and the column over a lower-roof room from its slab up, whose face the hall sees, likewise; each
  moves to `MadeLayer`, the last needing a second made run per cell beside `under`. Snow lies on a structure open
  to the sky, so the `SnowCover.Lay` predicate in `WorldBuilder` takes a made column too, not ground alone.
  Evidence, a lane floored at 8 with `rise` 4 under land 24, a room with `clearance` 6 touching it at x 4|5:
  treads (0, 16..12) take the land's grass and dirt, the cheek face (-3, 16) y 10..15 its sandstone wall, and
  (5, 44) y 15..20 its dirt over the hall's air at (4, 44). `docs/tools/sketch.md`.
- [ ] **WE216 — Ground a player walks on is marked at y 0.** *Author's ruling:* a layer a player can walk on
  is ground, not void, whatever is under it, so a bridge across the strait between two halves is ground with
  air beneath it. `WorldBuilder` writes block 36 (`Blocks.PistonMoving`) at y 0 under every column of a layer
  whose run does not reach y 0 and that is not a made thing, and the rule in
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
  preview of a house, a chest, a cloud or a schematic draws the prop and answers zero of everything. The client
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

- [ ] **WE234 — A door is stated, not given to every narrow opening.** `HouseStamper.StampDoors` hangs a wooden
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

- [ ] **TS251 — An entry's place and cheeks are held to the ground beside them.** `SketchRasterizer.PlacesCuttingShapes`
  (`SK33`) names a drawn shape the flat place cuts and never the mesh, so a place levelled 9 blocks into a mesh
  raises nothing. Raise a complaint, under an `SK` rule of its own, wherever an entry's flat place, a tread past the
  surround or a cheek ends against ground of another stage 3 or more blocks above or below it: the entry's shape
  and edge, the part, the other stage, the run's cells, both heights and the step, read off the same border as
  `WE235`'s drop list. `SK33` keeps naming the shape a place cuts. Evidence: on `map-bowl-ctw`
  (`pgm-studio-mapgen`) the place stands at 13 on x -3..8, z 100..110 against the land mesh at 18 across z 99|100
  and 18 to 22 along x -4|-3 and 8|9, the cheeks' foot at 13 on z 110 against 22 across z 109|110, and the
  cheeks at 16 and 18 against 22 and 23 across x -7|-6 and 11|12; `GET …/findings` names none of it.
  `docs/tools/sketch.md`.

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
  and it now draws the built world (`FEATURES.md`), but it is a modal swap rather than a companion view, so it
  confirms an edit after the fact rather than while it is being made.

## The shop: buying things in the middle of a match

- [ ] **PG16 — A spawner's drop height is the author's and nothing checks it.** `SpawnerIntent.At` carries a
  `Y` and the slice writes it verbatim, so a generator stated a few blocks low drops into rock and one stated
  high rains its stack down a cliff — neither says anything. A capture point has the opposite shape and the
  right one for ground: `ControlPointIntent.Anchor` states no `Y` at all, and the pad is cut into whatever the
  world build solved under it. A spawner cannot take that wholesale, because a generator on a built plinth is
  a real shape, so what it wants is a way to say *on the ground here* — an absent `Y` resolved against
  `terrain.SurfaceTop` at export, beside where the capture point's pad is cut
  (`WorldBuilder.StampControlPoints`). Evidence: `SpawnerGenerator` runs in the document pass, before the
  terrain exists, and `docs/pgm/shops.md` §10's worked example has to state `"y": 12` from a `column` read.

- [ ] **PG15 — A spawner's rate cannot climb as the match runs.** `SpawnerIntent` states one delay, so the
  corpus's commonest generator shape after the plain one cannot be authored: the same drop on the same region,
  restated with a shorter delay behind a time filter. It wants a list of rungs on the spawner — a delay and
  the minutes it starts after — with the slice writing one `<spawner>` per rung over the one pair of regions
  and minting the `<after>` filter each names, since a filter id is a feature the intent does not author
  either. Evidence: 369 of the corpus's 1,432 spawners carry a `filter`, and
  `ctw/mame_i_shrunk_the_pvpers` states each of its two gold-nugget generators four times — `8s` plain, then
  `5s` behind `after-30m`, `after-60m` and `after-90m`.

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

- [ ] **TS218 — A paint rule says how much ground it takes.** Palette's rule cards show no result: nothing tells one
  rule's columns from the ground before it, or says an earlier rule shadows it. Answer a count per rule from the
  paint read (`sketch/paint`) and show it in each card's header — *claims 1,240 columns*, or *claims none: an earlier
  rule wins* in the warning colour — and tint that rule's columns while its card is hovered. `docs/tools/sketch.md`.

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

- [ ] **G303 — The composer gates on the sketch, and the plan stage goes.** The board is already stated by the
  sketch it compiles to, and the evaluator reads it twice: `Composer.cs:102` gates a `BoardModel` through
  `EvalContext.Build(plan)`, and `SketchMeasures` asks the same terms of the sketch through `EvalContext.OfBoard`.
  Gate the candidate on its compiled sketch, then retire `BoardModel` as a stored shape: the `/api/plans` routes,
  `/plans/{id}/svg|ascii|png`, the map's `PlanJson` artifact, with a migration that carries every stored plan
  row's map forward. The plan fixtures in `tests/fixtures/boards/` become sketch fixtures or inline boards, and
  `two-teams-one-wool` folds into `two-teams-two-wools`. Every composed board must come out byte-identical.
  `docs/generator/model.md`, `docs/tools/generator.md`.
- [ ] **G304 — A soft term states its own band.** The bands live in `Evaluate/seed-envelopes.json`, loaded by
  `SeedEnvelopes.Default`, and nothing regenerates them. Move each band next to its term as an authored value,
  the way `goal-spawn-ratio` already states `[3.0, 4.0]`, delete the JSON and its embedded resource, and drop
  `TermDto.LearnsFromTraced` and the `envelope` band source from `GET /api/rules/terms`. `docs/refusals.md`,
  `docs/generator/evaluator.md`.
- [ ] **RP145 — The board compiler loses what the composer cannot reach.** `BoardCompiler.Compile` compiles
  destroyables and cores and fuses by height where `shapeOf` is null; `Composer.Assemble` writes neither goal
  kind and always states shapes. Delete both paths where every composed board comes out byte-identical, rename
  `SketchEndpointTests.Compiled_plan_drives_the_full_create_layout_finish_intent_loop`, and reword
  `docs/tools/configure.md`'s "an intent compiled afresh from a plan" to what stores a source today.
  `docs/generator/vocabulary.md`.
- [ ] **RP146 — An imported map's includes are not stored.** `Serializer.ToDict` writes no includes key, so a
  stored map's XML is composed without the `<include>`s its source named, and `XmlChecks.UnresolvedIncludes`
  (`ED5`) can report only the standard includes `MapXmlComposer.Includes` adds. Store the ids on the document,
  with a migration that re-reads every stored source so no row is left without them, write them back in
  `XmlWriter`, and hand them to the check. Evidence: `grep -rn "\.Includes" src` finds `MapParser`, `XmlWriter`,
  `MapStandards` and the water-lane pair, and nothing under `Data`. `docs/pgm/include-resolution.md` §5 states
  what holds.
- [ ] **RP129 — A read of a world in memory does not encode it as NBT first.** Seven renderers take
  `IEnumerable<AnvilRegion.Chunk>` so one path reads both a `.mca` file and a built world, and the built one
  arrives through `AnvilRegion.FromWorld`, which runs `AnvilRegionWriter.BuildLevel` over every chunk on every
  call: `TopDownRender:130`, `SectionRender:81`, `SectionText:64`, `SurfaceReport:80` and `:98`,
  `StructureFinder:124`, `HeightProfileRender:65`, `MirrorReport:51`, and `WorldReads.Reach`
  (`WorldReadEndpoints:123`). Give the renderers one section reader both sources answer — the file's decoded
  sections, or `VoxelWorld`'s own — so a built world is read where it stands; measure a board's `report` before
  and after. `docs/world-scan/read-backs.md`.

- [ ] **RP130 — A scale word is read once.** Outside `WorldRenderEndpoint.ScaleRange`, three routes clamp their
  own `scale` by hand: `render/walk` 1–8 default 2 (`WorldReadEndpoints:1134`), the change diff 1–16 default 4
  (`MapChangeEndpoints:144`) and the terrain preview (`TerrainPreviewEndpoints:124`). Give them the same range
  reader, so the word is declared and clamped in one place. `docs/world-scan/read-backs.md`.

- [ ] **G143 — the board deriver calls segments "edges", which is the one word the model reserves.**
  `model.md` fixes the vocabulary: an **edge** is one full side end to end, a **run** is a contiguous
  stretch along a boundary, an **interval** is where two things touch. `BoardStructure` breaks it —
  `FrontEdges`, `IntraEdges`, `SelfEdges` and `RedstoneEdges` are all `List<(X1,Z1,X2,Z2)>` of
  **cell-boundary segments**, not edges, and the deriver's own comments already call the grouped result
  a *run* (`GroupFrontlineRuns` → `FrontlineRuns`). So the code contradicts itself in one file: the raw
  list is named for a full extent, the grouped one for what it actually is. Rename the four to
  `FrontSegments` / `IntraSegments` / `SelfSegments` / `RedstoneSegments` (or `…BoundarySegments`), and
  sweep the comments that call a segment an edge. Mechanical — the type is a tuple list with a handful
  of consumers (`BoardDeriver`, the deriver gallery, the evaluator terms reading front edges) — but it
  has to land in one commit with the doc, or `model.md` will assert a rule the code visibly breaks.
  Check `BoxEdgeInterface`/`EdgeInterval` in the same pass: those name a genuine full edge
  and its sub-intervals, so they are correct and should stay, which is exactly why the deriver's misuse
  is worth removing rather than tolerating.

- [ ] **G289 — One measure per question, in `PgmStudio.Geom`.** Rectangle overlap, touch and clearance are
  written six or seven times. One rectangle relation (apart, corner, edge, overlap, with the gap), one
  "nearer than N" over a set of cells with the edge stated (a thing exactly at the limit stands), replacing
  `GroundClaims.NearerThan`, `NearRoute` and `DressingScope`'s rect lambdas. It moves no number; the rulings
  that would (`G285`–`G288`) wait in `docs/generator/ideas.md`. `docs/generator/`.

- [ ] **RP153 — A rectangle of blocks is a `BlockRect`.** The named rectangles each state which end is in:
  `CellRect`, `BlockRect` and `RoomFrame` hold their far edge out, `Rect` and `BlockBox` hold it in. Beside
  them, 57 bare `(int MinX, int MinZ, int MaxX, int MaxZ)` tuples in 25 files state nothing, so every call site
  decides afresh, and `WE221` is one that decided wrong. Every integer block rectangle becomes a `BlockRect`
  and every cell rectangle a `CellRect`, asked through one `Contains` on each; `RectilinearUnion`, `MapReport`
  and `SketchLayoutCheck` hold the most. It goes before `G289`, whose rectangle relation is asked of these
  types. The 31 `double` tuples are `Rect`'s and are read after. `docs/project-structure.md`.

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

- [ ] **WS94 — The combined top-down names every colour it draws.** `TopDownRender.LegendEntries` gives the
  combined picture ground, structure, foliage, water and void, and `Paint` also draws a made thing in
  `RenderCategories.MadeRgb` wherever a made layer tops its column, with nothing naming it. Add the made entry to
  the combined legend. Evidence: `RenderCategories.cs:75` colours `RenderCategory.Made` yellow, which every
  column claimed `ProvenancePass.Made` reads as (`:135`), and the combined branch of `LegendEntries`
  (`TopDownRender.cs:185-193`) lists five entries. `docs/world-scan/read-backs.md`.

- [ ] **WE231 — A layout write refuses a room style that does not read.** `PUT /map/{slug}/sketch/room-styles/{part}`
  and the intent write refuse an unreadable house (`not a house`, `RQ1`), but `PUT /map/{slug}/source` and
  `PUT /map/{slug}/sketch` store a `roomStyles.<kind>` that `HouseStyleJson.DeserializeOr` cannot read, and the
  build stands the bedrock box with `WX14` saying the rooms "have no house of their own". Refuse it at those two
  writes with the same refusal, naming the path that failed (`roomStyles.wool.doorway.door`). Evidence: a
  `roomStyles.wool` whose `doorway.door` is the slug `stained-glass-pane` (the JSON word is `stainedGlassPane`)
  was stored, and the export raised `WX14` for the wool rooms. `docs/tools/sketch.md`.

- [ ] **TS245 — A side's setback and rise vary along the line.** `SketchSide` states one `setback` and one
  `rise` range for the whole line, where pgmvox's band states them by distance along it (r5's west side rises 0
  over its first 15 blocks and up to 2 past 45). Let a side state stops along the line, each a station and its
  two ranges, read by `SideLoft.Frames` at every station between the two stops it lies between, and the
  single-range form stays a side of one stop. Evidence: on r5 the studio's west side stands at 19 where pgmvox's
  stands at 13, x -2..1 and z 22..29, 16 columns off by 4.4 on average. `docs/tools/sketch.md`.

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
refuses the five corpus maps using it. Read it with that stretch in `RegionParser` and `RegionGeometry2d`, and take
it off the refused list. `docs/pgm/supported-maps.md`.
