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
copies of them; the stepwise lofted ground moves in as a second ground source; the faults the author walked on
seven pgmvox maps become rules, raised as complaints first. The design and the author's decisions are
`pgm-studio-mapgen/freeform/lib/studies/dtm-plot/ARCHITECTURE.html`. The programme's order is the point, so the
board exceeds its cap on the author's call and takes nothing new until a step drains; **no maps are made until
step 5 lands**. The bugs below wait behind it.

## Step 2. One record of the build, and claims by kind
- [~] **WE183 — Paint and route entries join the build record.** The paint stage files, per column, the band
  stack and rule that decided its surface, and the dressing files every path's stroke as the route it laid, so
  a later stage or a check reads what was painted and walked rather than re-deriving it.
  `docs/world-export/sketch-world-export.md`.
- [~] **WE184 — Claims decide the overlaps that remain.** Path paint is never inside a building: a check over the
  build record and the claims (lands with RP134's stations); a path's end place, a cave mouth among them, is
  exempt from stand-offs so a route reaches it (`WE209`).
  `docs/world-export/decoration.md`.

## Step 3. One check runner, and the rules from code only
- [~] **RP134 — Every station is run, and the gates move onto the runner.** The `Document` and `World` stations
  are run: `GET /findings` asks Document, and the export asks World right after the build and Document after its
  gates, refusing only on the board's play rules and carrying the rest as complaints; each check names its gate.
  Still to do: an `Xml` station (the map-file lint) and a `Walk` station (traversability, kit reach, dead ground)
  that the export and the pre-flight both ask; `Ground` is `WE197`.
  `docs/refusals.md`.

## Step 4. The walked faults as rules, raised as complaints
- [ ] **WE186 — Three kinds of bedrock.** `EZ6`: no bedrock under void; `EZ7`: block 36 or unbreakable blocks under
  floating ground; `ST12`: defence walls only on open-air approaches; `ST13`: an underground section is enclosed
  in bedrock; `ST14`: 1-2 blocks of other cover over that bedrock. `docs/world-export/structures.md`.
- [ ] **WE187 — Every build runs its objective rules.** `OB34` and a minted `ST6` on every build, `EX9` a spawn per
  team, a minted `SP3` that the spawn sees its objective's approach. `docs/world-export/structures.md`.
- [ ] **WE188 — The rest of the walked faults.** Houses whole (`DR-CUT` zero for buildings), boulders whole,
  `DR-END`, `SK32` cave mouths with two exits, `LN7`, `WL22`, `PT6` snow, `HS23`-`HS25`, `WX18`, from
  ARCHITECTURE.html's table. `docs/world-export/decoration.md`.

## Step 5. The stepwise ground in C#
**No hybrid map is planned or generated until the author has looked at a stepwise build stage by stage.** The
entries are in build order, each accepted against the pgmvox board it names and deleting the Python it replaces;
the first whole map is `WE203`.

- [ ] **WE195 — The stepwise ground's frame, and the road as its first step.** A new `PgmStudio.Pgm/Stepwise/`:
  `StepwiseBoard` (symmetry, centre, the drawn part as a `CellRect`, the places), `GroundVolume` (one owner per
  block over the drawn part, every read and write folded through `Symmetry.Cell`), `GroundStep` (a name and a
  function of the volume, the record so far and a `StepWriter`), `StepEntry` (name, what it read, the
  `ColumnSegment` runs it placed and the runs it cut), `GroundRecord`, and `StepwiseGround.Run(board, steps,
  stopAfter)`. `BuildGround.OfSteps` fans the drawn part with `Symmetry.ApplyCell` and files one `History` entry
  per step. `Geom/Algorithms/BezierSpline` is the curve. Two steps: `Floor.Rectangle(top)` and
  `Road.Lay(placeId, RoadParameters)`, a `road` line place with heights laid 4 wide, 2 thick and bedded, a branch
  snapped to the road it leaves. Accepted against pgmvox's `boards/feat-roads.json` after its road step: the same
  path columns and heights, `MirrorReport` 0 across the seam. Deletes `arceon.py`'s spline and `road`, `road.py`'s
  laying half and `sym.py`. `docs/world-export/stepwise-ground.md`, new.
- [ ] **WE196 — A board is a C# script, and every one under `specs/` compiles.** `pgm-studio-mapgen`'s
  `specs/<slug>/build.cs` opens with `#:project ../../../pgm-studio/src/PgmStudio.Export/PgmStudio.Export.csproj`,
  reads `places.json` and `intent.json` as the API answers them, refuses a place that is not `approved`, states
  its steps in order with parameters keyed by place id, builds through `BuildGround.OfSteps` and
  `WorldBuilder.BuildOn`, and writes `maps/<mode>/<name>/` with `WorldFolder.Write`. `tools/specs-check.py`,
  beside `boards-check.py`, builds every `specs/*/build.cs`. First board: `specs/feat-roads/`.
  `docs/pgmvox-port.md`.
- [ ] **WE197 — The `Ground` station runs after every step.** `BuildGround.OfSteps` asks
  `Checks.Run(CheckStation.Ground, …)` with a `GroundAfterStep(volume, record, step)` after each step, and the
  findings ride on `BuildGround` into `BuiltWorld.Declined`. A family `GS` in `Pgm/Stepwise/GroundStepRules`,
  all complaints: `GS1` a step cuts only blocks of a step it names as read; `GS2` the record and the volume
  agree on every block's owner; `GS3` no run lies off the board's land. `docs/refusals.md`.
- [ ] **WE198 — Every stepwise step is a stage the views draw.** `StagedWorld.SideBySide` and `StagesOf` take
  a builder and a step list beside the fixed stage list, so a board script draws its steps in a row, the
  ground's steps before the nine the build already has. `docs/world-export/sketch-world-export.md`.
- [ ] **WE199 — Flat areas: written fabrics, shaped flats and the middle.** New in `Geom/Algorithms`: `Loft`
  (Arceon's `//loft -d`, four samples a block), `Morphology` (dilate, close, open, fill holes) and
  `DistanceTransform.Nearest`. Steps `Flats.Lay`, `Shaped` (flat, cliff, rings, wall, face cells) and
  `Middle.Lay`, over `flat` box and ring places and their floors. Accepted against `boards/map-ctw-r5.json`
  after its flats step. Deletes `flats.py`, `shaped.py`, `arceon.loft` and `road.middle_plan`.
  `docs/world-export/stepwise-ground.md`.
- [ ] **WE200 — The first pass: two-click lofts from the path's edge, seated on the flats.**
  `Stepwise/FirstPass.Lay`, per side of a road: stations 3 to 5 blocks apart and a frame at each bay; a far
  click ends on a flat's rim, past the land's edge or at the band's distance; clicks never cross and never
  crowd (far 3, near 2.5); neighbouring far clicks climb at most 0.8 a block, 1.6 where the board asks for a
  dramatic side; lofted in runs of seven; the last three blocks before a flat graded to its rim. Accepted
  against `feat-roads.json` steps 3 and 4. Deletes `first_pass.py` and the rest of `road.py`.
  `docs/world-export/stepwise-ground.md`.
- [ ] **WE201 — Crests and the mesh fill what nothing laid.** `Geom/Algorithms/Delaunay` (Bowyer–Watson,
  barycentric heights, the nearest point outside the hull) and `Gaussian`. Steps `Crests.Lay` over `crest`
  line places, `Mesh.Fill` (a point every 3 blocks, eased 0.6 toward a blur of σ 1.0), `Mesh.Bowl` (1.4 radii,
  σ 2.2) and `Mesh.Tidy`. Accepted against `feat-roads.json` step 7. Deletes `mesh.py`.
  `docs/world-export/stepwise-ground.md`.
- [ ] **WE202 — Landforms in the mesh, and water in closed hollows.** `Mesh.Fill` takes the changes of
  `Relief/Landforms` as points, weighted 0 within 3 blocks of laid ground and 1 at 10, faded from 6 to 18;
  `Water.Of` answers a `StackedWater` for `BuildOptions.StackWater`. Accepted against `boards/map-snow-r8.json`.
  Deletes `stepwise/landforms.py` and `finish.water`. `docs/world-export/stepwise-ground.md`.
- [ ] **WE203 — The first stepwise map, built in full.** `specs/map-snow/build.cs` builds pgmvox's `map-snow-r8`
  from places: `BuildOptions.OfStepwise` carries the theme, the dressing and the objectives over a stepwise
  ground, and `MapExportComposer` composes over a built world. The world goes to `maps/dtm/<name>/` with its
  `maps/INDEX.md` row and `BOARDS-BUILT.md` entry. Deletes `objectives.py`, `flats.mark_places`, `finish.paint`
  and `maps.py`. `docs/world-export/sketch-world-export.md`.

## Step 5, after the author's look: underground sections, and the map that has both
**These wait for the author's review of `WE203`'s stages.** A hybrid map is a destroy map over the ground above
with a wool section under it: rooms, halls and lanes held through the ground, boxed in bedrock, void beside.

- [ ] **WE204 — A held box keeps a room's ground.** `Stepwise/Boxes` over a `room` box place: the footprint is
  `WorldBuilder.WoolFrame`'s, held from the first step so no later step lays into it. Accepted against
  `boards/map-ctw-r5.json` step 7. Deletes `boxes.py` except `undersides`.
  `docs/world-export/stepwise-ground.md`.
- [ ] **WE205 — Underground halls and lanes, held through the ground and carved last.** `Stepwise/Spaces` over
  `hall` and `lane` places: the space is held while the ground is laid over it and carved by the last ground
  step, with its openings named (gate, door, void, hole) and a lane's clear height at least 13. `GS4`: the sky
  reaches a space only through an opening it names. Deletes `spaces.py` and its `HeldSpace`.
  `docs/world-export/stepwise-ground.md`.
- [ ] **WE206 — A stair climbs from a lane into a room.** A `stair` place: a flight 2 wide round a solid core,
  from the lane's floor to the room's. Deletes `HeldSpace._spiral`, `held.open_in` and the rest of
  `volume/held.py`. `docs/world-export/stepwise-ground.md`.
- [ ] **WE207 — An underground section is boxed in bedrock, and its lane floats over void.** An `enclosure`
  layer writes the bedrock ceiling and walls of a section and the 1 to 2 blocks of cover over them; `ST13`,
  `ST14` and `LN7` (`WE186`, `WE188`) read it. Accepted by no finding from the three on `map-ctw-r5.json`'s
  section. `docs/world-export/structures.md`.

## Step 5, the rest of the stepwise ground
- [ ] **WE208 — Caves: mouths with the flats, cover in the mesh, carved after it.** `Stepwise/Caves` over cave
  places: floor waves of 13, 21 and 34 blocks at amplitude 3.5, a rise of at most 0.8 a block, a slope of at
  most 0.45, cover 3 over the roof. `GS5`: a cave's roof keeps its cover. Its mouth dressing is `WE191`'s
  boulder. Accepted against `boards/design16.json`. `docs/world-export/stepwise-ground.md`.
- [ ] **WE209 — A path's end place is exempt from stand-offs.** `GroundClaims` exempts the cells of the place
  a path ends in (a cave mouth, a door, a monument platform, a spawn), so the route reaches it, and a path
  claims per span rather than per stroke. `DR-END` (`WE188`) complains of a path that stops short of its end
  place. `docs/world-export/decoration.md`.
- [ ] **WE210 — Islands and undersides from the studio's own taper.** `Stepwise/Islands` cuts the land's
  outline and hangs `Relief/Underside.Floors` under it. Accepted against `boards/map-isles-r4.json`. Deletes
  `islands.py` and `boxes.undersides`. `docs/world-export/stepwise-ground.md`.
- [ ] **WE211 — A board's rocks are boulder props, and the stepwise Python is gone.** Rocks go to
  `BuildOptions.Props` as `WE191`'s boulders rather than into the ground. Deletes what is left of
  `pgmvox/ground/stepwise/`, `arceon.py`, their tests and `studies/dtm-plot/scripts/`. `docs/pgmvox-port.md`.

## Step 6. The finish in C#
- [ ] **WE190 — Cumulus clouds in white glass**, not stacked discs. `docs/world-export/decoration.md`.
- [ ] **WE191 — The Arceon boulder**, laid at the slope's angle up to 45°. `docs/world-export/decoration.md`.
- [ ] **WE192 — Snow on ground only**, smoothed, never stacked on trees. `docs/world-export/terrain-painting.md`.
- [ ] **WE193 — Paint by place, and patches under 12 columns dropped.** `docs/world-export/terrain-painting.md`.
  The jettied storey and its posts (`WE175`, `WE177`), the chimney (`WE178`) and a heading on a placed house
  (`WE180`) wait in `BACKLOG.md` and are pulled up with this step.

## Bugs: what the studio does wrong now
**The author put the bugs first**: each entry is the product doing something wrong today, on a page a person
uses or in what a build writes. They are worked before the fixes and the user experience that wait in
`BACKLOG.md`.

- [ ] **WE134 — A map's own dressing registry still takes a hand-written `copied` body.** The tree library
  refuses a `copied` save carrying no cut (`DR-COPY`), but a map's `dressing.styles` takes
  `{"kind":"tree","form":"copied","body":…}` as written and nothing asks where the body came from.
  **The author's ruling:** "hand-built props are not wanted" is the library's rule only. A map builds whatever
  prop it needs, and a hand-built one is marked as such: it is a **schematic** (`docs/pgmvox-port.md`, D17), so
  an inline body that names no library tree is stored and served as a schematic rather than as a `copied` tree.
  `docs/world-export/decoration.md`.
