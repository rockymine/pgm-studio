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
- [~] **WE209: A claim holds a span, not a column.** `GroundClaims` keys a claim on `(layer, x, z)`, so whatever
  holds a column holds every course of it, and a wall's claim closes the opening cut through it. Key a claim on
  the courses it holds, as the build record files them, so a cave mouth or a door stays open where the wall round
  it is claimed. `docs/tools/sketch.md`.
- [ ] **WE210: An island board is a layer with an underside.** `boards/map-isles-r4.json` is stated with the
  layer's `underside` (`Relief/Underside.Floors`) and compared once with its Python world.
  `docs/tools/sketch.md`.
