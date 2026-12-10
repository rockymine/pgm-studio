# pgm-studio — TODO (current focus)

The **Now & Next** board — only the *current focus theme* lives here. Everything not in the immediate
slice is in **`BACKLOG.md`** (the long tail); shipped capabilities are in **`FEATURES.md`** (the Done
column). The three move left → right: **`BACKLOG.md` → `TODO.md` → `FEATURES.md`**.

**Holds only open work:** `[ ]` to-do, `[~]` in progress — **never `[x]`.** When a task ships, a commit
lands (its message references the id), the task **leaves this file**, and a line is added to `FEATURES.md`.
Board rules live in `CLAUDE.md` (§ "Status & task board").

## Step 4. The walked faults as rules, raised as complaints
- [~] **WE187 — A spawn sees its objectives' approach.** `LayoutRules.SpawnSeesApproach` (`SP3`) is stated and no
  check raises it. Build a sight read of the built world, independent of the block textures (`EyeScene`'s private
  `Blocked` counts a plant as solid where its sprite is not loaded), and raise `SP3` from it at the `World` station as a
  complaint naming the spawn and what was not seen; then drop it from `RulesEndpointTests.StatedBeforeTheirCheck`.
  Waits on the author's ruling on what a spawn must see (`TS191`'s note). `docs/tools/sketch.md`.
- [~] **WE188 — The rest of the walked faults.** `SK32` cave mouths open with two exits waits for a
  record of what each carve opened, the carves stage filing one span set for all of them. `WL22` entrances too close waits for the author's distance.
  `HS25` corner pillars and `WX18` a symmetric middle wait for the author to say what they are asked of, rooms or
  every house. `docs/tools/sketch.md`.

## Step 5. The stepwise ground, stated in the sketch
- [ ] **WE204: A room's image stands at its authored room's height.** A spawn or wool room stating a height is
  held, so its footprint is a place, which is what the stepwise ground needs of it. The layout's `rooms` record
  states a room's ground for the authored team only (`BoardCompiler.AuthoredRoom`, team 0), and
  `RoomShapes.Of` draws every team's rooms from the expanded intent, so an image's room shape carries no height
  and rides. `ClosedToStanding` still closes the image's cells as a held room's, so over a fused outline and a
  mesh nothing lays ground under it while pre-flight reads it as standing on solid ground. Over the composer's
  boxes the box under it lays the ground and it stands right. Give each image the authored room's record,
  carried through the symmetry. Evidence: `pgm-studio-mapgen`, `specs/placed-moor/composed.layout.json`, where
  `spawn-red`, `wool-red-red` and `wool-red-orange` state `height` 9 and the three blue rooms none (blue wool at
  x -2, z -120 to -113). `docs/tools/sketch.md`.
- [ ] **WE225: A debug world painted by the stage that laid each column.** `GET /map/{slug}/stages` builds a map
  at the stages asked for, side by side. Add a switch that paints every column's ground in one wool per kind of
  stage (mesh, loft, crest, road, cliff, place, override, modifier, fix), the stage read from the build record,
  which the artefacts read already names as `LaidBy`. `pgm-studio-mapgen` does this by rewriting a layout's
  materials (`specs/terrain-lab/lab.py`, `wool()`), and its four `*-stages` boards are rebuilt through the switch
  and their specs deleted. `docs/tools/sketch.md`.
- [ ] **WE208: A pgmvox cave is a carve.** `boards/design16.json`'s caves are stated as `tunnel` and `chamber`
  carves. What a carve cannot state is added to `CarveSpec`: floor waves of 13, 21 and 34 blocks at amplitude
  3.5, a rise of at most 0.8 a block, a slope of at most 0.45, a mouth laid with the flats. `GS5`: a cave's
  roof keeps its cover of 3. Its mouth dressing is `WE191`'s boulder. `docs/tools/sketch.md`.
- [ ] **WE209: A path's end place is exempt from stand-offs.** `GroundClaims` exempts the cells of the place
  a path ends in (a cave mouth, a door, a monument platform, a spawn), so the route reaches it, and a path
  claims per span rather than per stroke. A road that ends on its own image across the board's symmetry ends
  validly (`map-hybrid-r6`, (0, 9) and (0, -10)). `DR-END` (`WE188`) complains of a path that stops short of its
  end place. `docs/tools/sketch.md`.
- [ ] **WE210: An island board is a layer with an underside.** `boards/map-isles-r4.json` is stated with the
  layer's `underside` (`Relief/Underside.Floors`) and compared once with its Python world.
  `docs/tools/sketch.md`.
- [ ] **WE211: One way in: the hand-over, the script route and the stepwise Python are deleted.** Rocks go to
  the layout's props as `WE191`'s boulders. Deleted: `StepwiseHandover`, `StepwiseGround` and `Pgm/Stepwise/`,
  `BuildGround.OfSteps`, `GroundSpace`, the stepwise overloads of `StagedWorld`; in `pgm-studio-mapgen`,
  `specs/map-hybrid-r5/build.cs`, each `finish.json`, the hand-over directories, `pgmvox/ground/stepwise/`,
  `arceon.py`, `sym.py`, their tests and `studies/dtm-plot/scripts/`. The hybrid maps r6 and r7 on branch
  `claude/hybrid-map` are built over the hand-over and go with it; r5 is a stored sketch map. `docs/pgmvox-port.md`.
