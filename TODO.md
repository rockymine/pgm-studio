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
fixes in `BACKLOG.md` wait behind it.

## Step 4. The walked faults as rules, raised as complaints
- [~] **WE186 — An underground section is boxed in bedrock.** `ST13`: a section's walls and roof are bedrock, open
  only at its named openings; `ST14`: 1 to 2 blocks of other material over that bedrock. Two `World` checks in
  `WorldChecks`, once `BuiltWorld` carries each section's box and named openings (`WE205`); a built world alone
  cannot tell a hollow under the ground from the air under an overhang. `docs/world-export/structures.md` §10.
- [~] **WE187 — A spawn sees its objectives' approach.** `LayoutRules.SpawnSeesApproach` (`SP3`) is stated and no
  check raises it. Build a sight read of the built world, independent of the block textures (`EyeScene`'s private
  `Blocked` counts a plant as solid where its sprite is not loaded), and raise `SP3` from it at the `World` station as a
  complaint naming the spawn and what was not seen; then drop it from `RulesEndpointTests.StatedBeforeTheirCheck`.
  Waits on the author's ruling on what a spawn must see (`TS191`'s note). `docs/world-export/structures.md`.
- [~] **WE188 — The rest of the walked faults.** `SK32` cave mouths open with two exits waits for a
  record of what each carve opened, the carves stage filing one span set for all of them. `LN7` void beside a wool
  lane waits for a lane the build knows (`WE195` on). `WL22` entrances too close waits for the author's distance.
  `HS25` corner pillars and `WX18` a symmetric middle wait for the author to say what they are asked of, rooms or
  every house. `docs/world-export/decoration.md`.

## Step 5. The sketch states the lofted ground
**A sketch map is the one way in, and the lofted ground is sketch shapes.** A road and a crest are polylines with
`anchor_heights`, a flat is a polygon stating `level`, a loft is any of those with further `frames`, and the
mesh is a polygon with `points`. No shape type is new. The entries are in build order, each accepted once against the pgmvox board it names. Three hybrid
maps stand on branch `claude/hybrid-map` of `pgm-studio-mapgen`, built over a hand-over by a script; that route
goes with `WE211`.

- [ ] **WE224 — Each standing shape is a stage of the one build record.** `SketchRasterizer.GroundHistory` gains
  an entry per shape laid in `Erect`, in document order, after `shapes` and before the modifiers; a polygon
  with `points` is laid last whatever its place in the document. `StagedWorld.StagesOf` reads its names from
  that history and a sketch build stops after any of them, where today it re-derives them and cuts the
  document (`SketchSteps.Through`). A shape with `frames` or `points` is computed on the drawn half and its
  columns copied through `Symmetry.ApplyCell`. `docs/tools/sketch.md`.
- [ ] **TS242 — A place is taken over as a shape.** `POST /api/map/{slug}/places/{id}/shape` writes an approved
  place into the layout with its own geometry: a line as a polyline, a ring as a polygon, each point's height as
  its `anchor_heights`, the place's kind choosing only the operation (`enclose` for an enclosure). The result is
  an ordinary shape: its heights are edited point by point and it takes `frames` like any other (`WE200`). It
  keeps the place's id, so a later read says which place it came from; a place that is not approved is refused.
  `docs/tools/sketch.md`.
- [~] **WE195 — A road is a polyline.** `boards/feat-roads.json`'s road is stated as a `polyline` with
  `anchor_heights` (a thickness over `floor`, so each knot's height less the floor) and laid by the sketch's
  own band, which is not made to match pgmvox's width or spline. Its columns are compared once with
  `Stepwise/Road`'s 958 and the differences counted. `docs/tools/sketch.md`.
- [~] **WE199 — Flats, tilted flats and the middle.** A plain flat is a polygon stating `level` and a tilted one
  a polygon with `anchor_heights`; a written pad is a shape with `frames` (`WE200`). The middle's frames are
  joined into one chain across the centre line before they are lofted. pgmvox's `rings` generator, corner
  tilts and frame jitter are not carried: 2, 0 and no effect on a level flat over 61 boards. Accepted against
  `boards/map-ctw-r5.json` after its flats step. `docs/tools/sketch.md`.
- [ ] **WE227 — A cliff is a loft of few frames, uneven along its line.** A polyline states a foot line, a rise
  and a setback, each as a range; the build derives a top line whose setback and height vary along the line
  and at most one shelf between, so a section across has three points at most, with stations 3 to 5 apart as a
  road's side has. A pit is a `Hollow` modifier over the mesh and no cliff. **Waits on the author's look at one
  built cliff**: pgmvox's rows of equal ledges read as regular and are not the form. `docs/tools/sketch.md`.
- [ ] **WE200 — A shape with further frames is lofted, and a road's sides are.** A polygon or a polyline with
  `anchor_heights` is one frame. It gains `frames`, further point lists with a height per point, and a shape
  stating any is laid as the surface through all of them by `Loft.Blocks`, in the erected pass; one stating
  none is laid as it is today. A polyline also states that its sides are lofted, and the build derives those
  frames from the road's edge as pgmvox's first pass does: stations 3 to 5 apart, clicks never crossing nor
  crowding (far 3, near 2.5), a climb of at most 0.8 a block between neighbours and 1.6 on a dramatic side, the
  last three blocks before a flat graded to its rim. The canvas has no control for `frames`: it draws the
  shape's outline and writes the field back as it was read. Accepted against `feat-roads.json` steps 3 and 4.
  `docs/tools/sketch.md`.
- [~] **WE201 — The mesh is a polygon with points, filling what nothing laid.** A polygon gains `points`,
  unordered, each with a height. The build adds derived ones (one per 3 by 3 on the rim of laid ground, the
  board's edge) and a stated point overrides a derived one near it. The surface is `Delaunay.Triangulate`
  rastered by `Triangulation.Raster`, laid columns pinned, eased up to 0.6 toward a blur of σ 1.0 by distance
  from laid ground, raising only. A crest is a polyline laid first, read as rim. Accepted against
  `feat-roads.json` step 7. `docs/tools/sketch.md`.
- [ ] **WE202 — Noise fades in from held ground, and water stands in closed hollows.** A shape states whether
  the modifier stack may move it; a road, a flat and a shape with `frames` are held by default and a mesh is
  not. A modifier's change is weighted 0 within 3 blocks of held ground and 1 from 10 in
  `SketchTerraform.RunStack`, where today held ground is a hard edge. Closed hollows hold water through
  `HoldWater`. Accepted against `boards/map-snow-r8.json`. `docs/tools/sketch.md`.
- [ ] **WE197 — The `Ground` station runs after every ground stage.** `BuildGround.OfSketch` asks
  `Checks.Run(CheckStation.Ground, …)` once per `GroundHistory` stage, and the findings ride on `BuildGround`
  into `BuiltWorld.Declined`. A family `GS`, all complaints: `GS1` a stage cuts only ground of a stage it
  reads; `GS2` the record and the columns agree on every span's stage; `GS3` no run lies off the board's land.
  `docs/refusals.md`.
- [ ] **WE203 — The first lofted map is a stored sketch map.** pgmvox's `map-snow-r8` is stated as a layout,
  its places and its intent, stored through the API and built by the export with no script. Its world is
  compared once with the Python world, column by column, and each difference is listed with its coordinates.
  The world goes to `pgm-studio-mapgen/maps/dtm/<name>/` with its `maps/INDEX.md` row and `BOARDS-BUILT.md`
  entry. `docs/world-export/sketch-world-export.md`.

## Step 5, the underground section: a polygon that encloses
**An underground section is a polygon with the operation `enclose`.** The author states the floor's outline,
its height, its cover and its entries; the build derives the air, the bands and the roof. pgmvox's
`stepwise/section.py` is the derivation, and the section's numbers are in
`pgm-studio-mapgen/freeform/lib/studies/dtm-plot/maps-feedback.md`.

- [ ] **WE205 — `enclose`: the air, the bands and the roof from a drawn floor.** A third `operation` on a
  polygon. `Pgm/Sketch/Enclosure` derives void 3 round the floor inside, fill 2, bedrock 1, one flat roof 13 or
  more clear of the run's highest point with 2 of cover, and a lip 2 to 3 down across each entry, the bands
  ending 3 past each entry's face. The cut is laid in the rasterizer, before paint, on a made layer of its own
  under the ground layer, each part a stage. Accepted against hand-over `map-hybrid-r5` steps 10a to 10e.
  `docs/tools/sketch.md`.
- [ ] **WE207 — A shape is laid as bedrock.** The bands and the roof slab an `enclose` derives are written as
  bedrock from a floor to a top, before paint, and recorded as structure; the lane stays solid down to the
  bedrock course the paint lays. `ST13`, `ST14` and `LN7` (`WE186`, `WE188`) read the enclosure from the
  layout. Accepted by no finding from the three on `map-hybrid-r5`. `docs/world-export/structures.md`.
- [ ] **WE206 — An entry's flight, its flat place and its cheek walls.** Each entry of an `enclose` states its
  side and width; the build lays a tilted flight bridging at most 7 with treads 2 deep, the flat place at its
  outer end, and a cheek wall beside a flight cut into risen ground. `SK26` walks every flight. Accepted
  against hand-over `map-hybrid-r5` steps 10f and 10g. `docs/tools/sketch.md`.
- [ ] **WE204 — A room's footprint is closed to the loft and the mesh.** The erected pass leaves the cells a
  held room stands on (`SketchRasterizer`'s `Held`) as the ordinary shapes laid them. Accepted against
  `boards/map-ctw-r5.json` step 7. `docs/tools/sketch.md`.
- [ ] **WE225 — An enclosure's lining is the theme's wall, with one team band.** The lining an `enclose` lays
  is stone, and the shape's own theme paints it through the `wall` bucket: a `layered` material on the `height`
  axis with one `teamTint` band. No face type, no face-scoped paint rule and no new band axis is added; a
  `PaintRule` reads a column's top and is null for a covered column. First, one build settles whether
  `TerrainProfile.Classify` gives the inner ring under a roof the wall bucket. One material per ground stage,
  switched on and off, is a paint setting read from the build record. `docs/world-export/terrain-painting.md`.
- [ ] **WE226 — The three hybrid maps are stored sketch maps.** `map-hybrid-r5`, `-r6` and `-r7` are each
  stated as a layout, places and intent, stored through the API and built by the export; `-r7`'s build gap is a
  subtract across the lane with its build area. Each world is compared once with the one on `claude/hybrid-map`
  and the differences listed with coordinates. `docs/world-export/sketch-world-export.md`.

## Step 5, the rest of the lofted ground
- [ ] **WE208 — A pgmvox cave is a carve.** `boards/design16.json`'s caves are stated as `tunnel` and `chamber`
  carves. What a carve cannot state is added to `CarveSpec`: floor waves of 13, 21 and 34 blocks at amplitude
  3.5, a rise of at most 0.8 a block, a slope of at most 0.45, a mouth laid with the flats. `GS5`: a cave's
  roof keeps its cover of 3. Its mouth dressing is `WE191`'s boulder. `docs/tools/sketch.md`.
- [ ] **WE209 — A path's end place is exempt from stand-offs.** `GroundClaims` exempts the cells of the place
  a path ends in (a cave mouth, a door, a monument platform, a spawn), so the route reaches it, and a path
  claims per span rather than per stroke. `DR-END` (`WE188`) complains of a path that stops short of its end
  place. `docs/world-export/decoration.md`.
- [ ] **WE210 — An island board is a layer with an underside.** `boards/map-isles-r4.json` is stated with the
  layer's `underside` (`Relief/Underside.Floors`) and compared once with its Python world.
  `docs/tools/sketch.md`.
- [ ] **WE211 — One way in: the hand-over, the script route and the stepwise Python are gone.** Rocks go to
  the layout's props as `WE191`'s boulders. Deleted once `WE203` and `WE226` hold: `StepwiseHandover`,
  `StepwiseGround` and `Pgm/Stepwise/`, `BuildGround.OfSteps`, `GroundSpace`, the stepwise overloads of
  `StagedWorld`; in `pgm-studio-mapgen`, `specs/map-hybrid-r5/build.cs`, each `finish.json`, the hand-over
  directories, `pgmvox/ground/stepwise/`, `arceon.py`, `sym.py`, their tests and `studies/dtm-plot/scripts/`.
  `docs/pgmvox-port.md`.
