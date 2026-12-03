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

## Step 1. The seam: the engine builds on ground it is given
- [ ] **WE181 — `WorldBuilder.Build` splits after the ground stage.** `Build(layoutJson, intent)` becomes the
  sketch's ground (`SketchRasterizer` → `TerrainBuilder`) followed by `BuildOn(ground, intent, options)`, which
  runs every later stage. The eight reads of the layout after the ground (room styles, symmetry, theme, carves,
  props, kept-clear, stacked water, biome) move into the options record, which the sketch fills. Nothing a build
  makes changes: the seed-world tests and `--goldens` hold. `docs/world-export/sketch-world-export.md`.
- [ ] **WE182 — Writing a world folder moves to `Export`.** `MapExportEndpoint.BuildWorldZip` is private to the
  web host; region files, `level.dat`, `provenance.json`, the dressing report and `map.xml` are written by one
  `Export` call the endpoint and a board script both use. `docs/world-export/sketch-world-export.md`.

## Step 2. One record of the build, and claims by kind
- [ ] **WE183 — Every stage writes an entry to the build record.** `WorldProvenance` keeps, per stage, the spans it
  placed (floor and top per column), so a later stage reads what an earlier one laid and heights stay apart.
  Paint and route entries join it; all of it is persisted in `provenance.json` and turned with the world through
  `Symmetry`. One block has one owner. `docs/world-export/sketch-world-export.md`.
- [ ] **WE184 — Claims decide overlaps by kind.** The overlap table becomes data in `GroundClaims`, held per span:
  path paint never inside a building; a building touching a path is fine; a boulder may overlap a path by one
  block at its edge (`DR-ROAD` amended from 2); a path's end place, a cave mouth among them, is exempt from
  stand-offs. `docs/world-export/decoration.md`.

## Step 3. One check runner, and the rules from code only
- [ ] **RP134 — Checks attach at five stations.** `Checks.Run(station, input)` finds `[Check(station)]` methods the
  way `RuleCatalog` finds rules: documents, ground after each step, built world with its record, composed
  `map.xml`, the walk. `MapFindings` and the export gates call it instead of hand-kept lists. `docs/refusals.md`.
- [ ] **RP135 — Every check answers `Findings`.** `Preflight.Check`, `MapValidity.Issue`, `Traversability` and
  `KitReach` results, the report's headline, and the gates returning `IReadOnlyList<Finding>` fold into
  `Findings` with a rule id. `docs/refusals.md`.
- [ ] **RP136 — The code is the one source of the rules.** `GET /api/rules` is the list; `docs/generator/rules.md`
  becomes a frozen history file; the families table in `docs/refusals.md` is generated from the catalogue and
  gated; rule tags are dropped; `CLAUDE.md`'s rules.md row is rewritten. `docs/refusals.md`.
- [ ] **RP137 — The rules audit lands.** `PL2` and `PL8` go (`EX2`, `WX17` stay); the live `PL` rules and `SP11`,
  `OB14`, `SK27`, `RuleConcern.Plan` stop speaking of a plan; retired `WL8`, `EL6`, `MD3` leave the list; each
  never-coded id becomes a backlog proposal or is deleted. `docs/refusals.md`.

## Step 4. The walked faults as rules, raised as complaints
- [ ] **WE185 — Trees claim their blocks.** `DR-CLAIM` moves from a crown disc to the tree's block outline: no block
  of one tree on or face-beside another's; diagonal contact allowed. `docs/world-export/decoration.md`.
- [ ] **WE186 — Three kinds of bedrock.** `EZ5`: no bedrock under void; `EZ6`: block 36 or unbreakable blocks under
  floating ground; `ST12`: defence walls only on open-air approaches; `ST13`: an underground section is enclosed
  in bedrock; `ST14`: 1-2 blocks of other cover over that bedrock. `docs/world-export/structures.md`.
- [ ] **WE187 — Every build runs its objective rules.** `OB34` and a minted `ST6` on every build, `EX7` a spawn per
  team, a minted `SP3` that the spawn sees its objective's approach. `docs/world-export/structures.md`.
- [ ] **WE188 — The rest of the walked faults.** Houses whole (`DR-CUT` zero for buildings), boulders whole,
  `DR-END`, `SK32` cave mouths with two exits, `LN7`, `WL22`, `PT6` snow, `HS23`-`HS25`, `WX18`, from
  ARCHITECTURE.html's table. `docs/world-export/decoration.md`.

## Step 5. The stepwise ground in C#
- [ ] **TS239 — Places gain a kind and a height**, both optional, and nothing else; `docs/tools/sketch.md`'s "places
  make no terrain" is amended for stepwise boards. `docs/tools/sketch.md`.
- [ ] **RP138 — `docs/pgmvox-port.md` states the settled programme**: one language, no parity tests beyond one
  acceptance reading, complaint-first, the port list, pgmvox by its name. `docs/pgmvox-port.md`.
- [ ] **WE189 — The stepwise ground stage.** Road, flats, first-pass lofts, crests, mesh, caves, underground
  spaces, rocks and water, read from places and fanned through `Symmetry`, as a second ground source for
  `BuildOn`. Broken into entries before it starts. `docs/world-export/sketch-world-export.md`.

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
