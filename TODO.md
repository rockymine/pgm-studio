# pgm-studio — TODO (current focus)

The **Now & Next** board — only the *current focus theme* lives here. Everything not in the immediate
slice is in **`BACKLOG.md`** (the long tail); shipped capabilities are in **`FEATURES.md`** (the Done
column). The three move left → right: **`BACKLOG.md` → `TODO.md` → `FEATURES.md`**.

**Holds only open work:** `[ ]` to-do, `[~]` in progress — **never `[x]`.** When a task ships, a commit
lands (its message references the id), the task **leaves this file**, and a line is added to `FEATURES.md`.
Board rules live in `CLAUDE.md` (§ "Status & task board").

**Three numbers are the author's and are not to be re-derived.** A protection region is at most **20×30**
blocks (`ST10`), a building footprint at most **20×20** (`ST9`), and the smallest room with no building over
it is **4×4** (`WX2`). A dressed prop's 192-cell ceiling (`HP3`) and a room building's 20×20 measure the same
concept since `WE71`, and holding them apart is a deliberate not-yet.

**The author has paused new capabilities** (November 2026): the backlog's fixes are worked first, then
optimisation and the user experience. The generator's behaviour is frozen — a fix or a speed-up that changes
nothing it makes is welcome, a change to what it makes is not — and its layout entries move to
`docs/generator/ideas.md`.

**The author lifted the pause for one programme** (3 December 2026): one system for building a map. Every rule
and every game piece lives once, in this repository's C#; `pgm-studio-mapgen`'s Python library pgmvox gives up its
copies of them; the stepwise lofted ground is stated in the sketch document and built by the sketch's own ground
stage (`D38` to `D44`, 4 December); the faults the author walked on seven pgmvox maps become rules, raised as
complaints first. The design and the author's decisions are `docs/pgmvox-port.md`. The programme's order is the
point, so the board exceeds its cap on the author's call and takes nothing new until a step drains. The bugs and
fixes in `BACKLOG.md` wait behind it, save one group the author put beside it on 6 December 2026: what stands
in a covered lane, and what the build lays round it.

## Step 4. The walked faults as rules, raised as complaints
- [~] **WE187 — A spawn sees its objectives' approach.** `LayoutRules.SpawnSeesApproach` (`SP3`) is stated and no
  check raises it. Build a sight read of the built world, independent of the block textures (`EyeScene`'s private
  `Blocked` counts a plant as solid where its sprite is not loaded), and raise `SP3` from it at the `World` station as a
  complaint naming the spawn and what was not seen; then drop it from `RulesEndpointTests.StatedBeforeTheirCheck`.
  Waits on the author's ruling on what a spawn must see (`TS191`'s note). `docs/world-export/structures.md`.
- [~] **WE188 — The rest of the walked faults.** `SK32` cave mouths open with two exits waits for a
  record of what each carve opened, the carves stage filing one span set for all of them. `WL22` entrances too close waits for the author's distance.
  `HS25` corner pillars and `WX18` a symmetric middle wait for the author to say what they are asked of, rooms or
  every house. `docs/world-export/decoration.md`.

## Step 5. The sketch states the lofted ground
**A sketch map is the one way in, and the lofted ground is sketch shapes.** A road and a crest are polylines with
`anchor_heights`, a flat is a polygon stating `level`, a loft is any of those with further `frames`, and the
mesh is a polygon with `points`. No shape type is new. The entries are in build order, each accepted once against the pgmvox board it names. Three hybrid
maps stand on branch `claude/hybrid-map` of `pgm-studio-mapgen`, built over a hand-over by a script; that route
goes with `WE211`.

- [~] **WE227 — A cliff's form, on the author's look.** One built cliff waits to be looked at: a foot line
  at x 30 to 33, z 2 to 62, its right side stating `setback` 3 to 6, `rise` 9 to 13, `dramatic` and `shelf`,
  meeting a flat at course 16 down to z 37 and standing alone south of it. What the look settles is in
  `SideLoft`: `ShelfChance` 0.5, `ShelfLeast` and `ShelfMost` 0.3 and 0.7, and whether one draw a station is
  uneven enough along the line. `docs/tools/sketch.md`.
- [~] **WE201 — A stated point past the outline does not hold the mesh's edge up.** `ShapeMesh` leaves a
  derived point out within `OverrideReach` 4 of a stated one, so pgmvox's `edges`, stated 4 blocks past the
  outline every 6, leave every derived point of the board's edge in at the floor course. Evidence, on
  `map-snow-r8` so stated: top course 0 at (-46, 111) where the edge states 53. Stated on the outline's own
  columns every 3 the top course at (-47, 113) is 52. To decide: whether an edge's derived point gives way to a stated
  point past the outline, and by what reach. `feat-roads.json` step 7 is not yet compared. `docs/tools/sketch.md`.
- [~] **WE202 — Whether ground that is not a mesh's fades too.** `SketchTerraform.FadeFrom` 3 and `FadeTo` 10
  are pgmvox's own fade, and on `map-snow-r8` the six ridges stand within 2 courses of pgmvox's on 2,576 of
  3,476 columns. A pit stated as a `crater` is a bowl where pgmvox lays rings of ledges: 474 of 770 columns
  within 2 courses, the furthest 5. Open is the author's call on a modifier meeting held ground that no mesh
  lies beside, which keeps its hard edge. `docs/tools/sketch.md`.

## Step 5, the underground section: a polygon that encloses
**An underground section is a polygon with the operation `enclose`.** The author states the floor's outline,
its height, its cover and its entries; the build derives the air, the surround and the roof. pgmvox's
`stepwise/section.py` is the derivation, and the section's numbers are in
`pgm-studio-mapgen/freeform/lib/studies/dtm-plot/maps-feedback.md`.

- [~] **WE204 — A held room's footprint, accepted against the CTW board.** `boards/map-ctw-r5.json` has no
  sketch statement and no hand-over, so its step 7 has not been compared. State the board's ground as a sketch
  with its two wool rooms held (A centred (-57, 116.5), 11 by 10, floor 50; B centred (55.5, 90.5), 10 by 12,
  floor 38), build it, and list every column of the two footprints that differs from pgmvox's step 7.
  `docs/tools/sketch.md`.
- [~] **WE225 — One material per ground stage, switched on and off.** A paint setting read from the build record:
  a material stated per stage of the ground's history (`shape <id>`, `modifier <id>`, `enclose <id> <part>`), laid
  over the courses that stage wrote and switched on or off, so a board can be read in the colours of the steps
  that made it, as pgmvox's hand-over showed them. `docs/world-export/terrain-painting.md`.

## Step 5, a covered lane: what stands in a hall, and what the build lays round it

Every entry here reads or stamps a piece on the drawn layer's top where the piece stands on an enclosure's
floor, or leaves an author to state by hand what a room at a hall's end always wants.

- [ ] **WE232 — A structure stands on the layer it states.** `WorldBuilder.StampStructures` and `StampMarkings`
  stamp every approach wall, iron cube, defence chest and redstone line on `terrain.Ground`, and
  `StructureIntent.Layer`, documented as the surface they stand on, is read by nothing. Give `RedstoneLine`,
  `IronCube`, `WallStructure` and `ChestMarker` a `layer` each, stamped on `terrain.SurfaceFor(layer)` as a wool
  is, and remove the board-wide field. An approach wall in a hall tops out 3 over the hall's floor. Evidence, a
  composed board (seed 0, players 20, rot_180) with one lane enclosed at floor y 2: `wall-1` across x -4..8 at
  z 100 stands bedrock from y 0 to y 20 through the roof and seals the hall, the redstone line at x -4..7, z 112
  and the chests at (0, 98) and (4, 98) stand on the roof's cover at y 18. `docs/world-export/structures.md`.

- [ ] **TS247 — A wool room at a hall's end has its own roof and no void round it by default.** A wool whose
  `layer` is `enclosure <id>` makes its protection region a part of that enclosure: a lower roof whose slab lies
  one block over the room's shell (a clearance of 8 for the shipped shell, 6 for a 6-course house), and the void
  held back along every edge of the region that lies on the hall's outline, so the fill and the bedrock stand
  flush behind and beside the room. An `added_void` over those edges brings the void back. Evidence: the same
  board stated by hand as r5 states its room (a room polygon with `clearance` 8, `no_void` over x -20..23,
  z 112..131) builds flush, with no `ST14`; left unstated, 3 void columns stand behind the room at z 120..122.
  `docs/tools/sketch.md`.

- [ ] **TS248 — `WL11` measures a room under a lower roof against the ground over the hall.**
  `SketchSeamCheck` reads the top course of every column, so a wool room on an enclosure's floor under a roof of
  its own is measured from the roof over it to the roof over the lane. Measure the seam at the floor of the
  layer the wool names. Evidence: the board above with the room's `clearance` 8 raises "the room of wool
  'wool-red-red' steps 7 blocks to the ground of 'team' at its -z entry", where the room's floor and the lane's
  are both at y 2 and the walk reaches the room with no step. `docs/tools/sketch.md`.

- [ ] **WE229 — `WX11` measures a room under a roof against the ground over the roof.**
  `MapExportComposer.CheckStructureSites` reads `BuiltWorld.Surface`, the terrain's top, so a wool room standing on
  an enclosure's floor is measured against the hill over the roof and raised as on a plinth. Measure a room
  against the surface of the layer its stamp names (`enclosure <id>` for a room in a hall) and leave a column the
  enclosure roofs out of the drawn layer's surface for it. Evidence, on `map-hybrid-r5` as stored: the room's floor
  at y 10 under the lower roof at y 17, `WX11` "stands 7 blocks above the ground beside it at (-18, 81)" where the
  hill over the roof tops out at y 35 to 41. `docs/world-export/structures.md`.

- [ ] **TS249 — A hole cut into an enclosure's floor is not floor.** `SketchRasterizer.EnclosuresOf` takes each
  enclosing shape's floor from `RasterShape(shape)` alone, so a `subtract` the layer's ground algebra applies to
  the shape is not applied to its floor, and the hole becomes hall floor. Apply the same rule
  `AddsOverSubtracts` states — a same-layer subtract beats a plain add where their courses meet — so a hole is
  outside the outline and the surround stands in it from every side: void 3, fill 2, bedrock 1. An `added_void`
  over the hole makes it a void hole under the roof instead (author). Evidence, the composed Donut (seed 214,
  players 20, rot_180) with `wool-a-9` enclosed: at (-46, 56), inside `void-1-cut` (x -52..-40, z 48..64), the
  open board has no block and the enclosed one has floor from y 0 to 8; drawn as two touching enclosing
  polygons round the hole, the same column is a bedrock core. `docs/tools/sketch.md`.

## Step 5, the rest of the lofted ground
- [ ] **WE208 — A pgmvox cave is a carve.** `boards/design16.json`'s caves are stated as `tunnel` and `chamber`
  carves. What a carve cannot state is added to `CarveSpec`: floor waves of 13, 21 and 34 blocks at amplitude
  3.5, a rise of at most 0.8 a block, a slope of at most 0.45, a mouth laid with the flats. `GS5`: a cave's
  roof keeps its cover of 3. Its mouth dressing is `WE191`'s boulder. `docs/tools/sketch.md`.
- [ ] **WE209 — A path's end place is exempt from stand-offs.** `GroundClaims` exempts the cells of the place
  a path ends in (a cave mouth, a door, a monument platform, a spawn), so the route reaches it, and a path
  claims per span rather than per stroke. `DR-END` (`WE188`) complains of a path that stops short of its end
  place. `docs/world-export/decoration.md`.
  A road that ends on its own image across the board's symmetry ends validly (`map-hybrid-r6`, (0, 9) and (0, -10)).
- [ ] **WE210 — An island board is a layer with an underside.** `boards/map-isles-r4.json` is stated with the
  layer's `underside` (`Relief/Underside.Floors`) and compared once with its Python world.
  `docs/tools/sketch.md`.
- [ ] **WE211 — One way in: the hand-over, the script route and the stepwise Python are gone.** Rocks go to
  the layout's props as `WE191`'s boulders. Deleted: `StepwiseHandover`,
  `StepwiseGround` and `Pgm/Stepwise/`, `BuildGround.OfSteps`, `GroundSpace`, the stepwise overloads of
  `StagedWorld`; in `pgm-studio-mapgen`, `specs/map-hybrid-r5/build.cs`, each `finish.json`, the hand-over
  directories, `pgmvox/ground/stepwise/`, `arceon.py`, `sym.py`, their tests and `studies/dtm-plot/scripts/`.
  `docs/pgmvox-port.md`.
