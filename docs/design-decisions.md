# Design decisions that read as bugs

Non-obvious invariants and conventions in this codebase that repeatedly trip up reviewers
(human or agent): each looks like a defect at the point of use, but is deliberate and enforced
elsewhere. Collected from review passes (most recently the P9 sketch-world-export review, where
most refuted findings traced back to one of these). When a review candidate matches an entry
here, check the cited enforcement point before filing it.

Format per entry: **the decision** — *why it looks wrong* — **where it's enforced/proven**.

## Geometry & regions

### Rect/box max coordinates are exclusive (cell-centre sampling)
Rectangles and cuboids treat `min` as inclusive and `max` as exclusive: a single block cell is
`[x, x+1) × [z, z+1)`, sampled at its centre `(x+0.5, z+0.5)`.

- *Looks wrong:* a rect built as `anchor ± half` around a `Size`-wide structure appears one
  column too large on the +X/+Z sides (e.g. `WorldBuilder.CubeRect` returns `cx±4` for a
  cube whose blocks span `[cx-4, cx+3]` — exactly right under this convention).
- *Enforced:* `Analysis/Region/RegionGeometry2d.cs` maps `rectangle` to `Box(min, max)` with no
  `+1` and a single `block` to `Box(x, z, x+1, z+1)`; `RegionAuthoringEncoder` writes a block as
  `max = min + 1`. The degenerate-box comment in `RegionGeometry2d` documents the cell-centre
  convention.

### Wool `<location>` is floored; monument `<block>` is not
The intent generator floors the wool location but passes monument block coords through raw —
PGM itself floors `BlockRegion` but keeps wool locations as raw vectors. Already documented in
`CLAUDE.md` ("Wool-location flooring asymmetry is intentional") and
`docs/pgm/new-map-authoring.md` §4; kept here as a pointer because it keeps resurfacing.

## Authoring intent model

### Orbits are materialized at authoring time — the stored intent is already per-team complete
The Configure wizard *stores* the full orbit: `SpawnStep.PlaceAndOrbit` orbit-fills spawns for
every team, `ProtectionStep` writes every team's rects, and the wool sub-steps write one wool
per owner. `SymmetryExpander.Expand` at export time is a **fill-in for missing entries only**
(it seeds a `have` set from what's authored and skips existing teams), so for wizard-authored
intents it is a no-op.

- *Looks wrong:* a consumer that iterates only `intent.Spawns`/`intent.Wools` (e.g.
  `WorldBuilder`) appears to miss the mirrored teams that `SymmetryExpander` "will add
  later" — but those teams are already present in the stored intent, so world and XML agree.
- *Enforced:* `SpawnStep.razor.cs` (`PlaceAndOrbit` + `WriteIntent`),
  `SymmetryExpander.FillSpawns`/`FillWools` dedup guards, and the orbit note in `CLAUDE.md`
  ("Spawn/Protection still compute orbit in C# via `OrbitAssignment` because they *store* it").

### At most one `SpawnIntent` per team
Every producer of `intent.Spawns` dedupes by team: `SpawnStep.PlaceAndOrbit` guards with
`spawns.All(s => s.Team != tk)`, `SymmetryExpander.FillSpawns` skips teams already in its
`have` set, and `LaneMapGenerator` emits exactly one spawn per team slot.

- *Looks wrong:* code keyed on team id alone (e.g. `WorldBuilder`'s
  `monLoc[(woolIndex, team)]` indexer) appears to lose data if a team had two spawns — the
  overwrite is real but the state is unreachable.
- *Enforced:* the three producers above; no other code path appends to `intent.Spawns`.

### A monument stands inside its capturing team's spawn, and the studio derives it there
A wool's monument is a **standalone stamp tied to the spawn**, and it sits inside that spawn's structure.
`WorldBuilder` fills every monument's `location` from the air cell the capturing team's spawn stamp left, so
an authored location on a map the studio built is replaced, and `ConfigureTool.LoadOriginAsync` drops the
Wools · Wool monuments step entirely for a sketch-origin map.

- *Looks wrong:* three write paths accept a monument `location` — `POST …/wools/{woolId}/monuments`,
  `PATCH …/monuments/{monumentId}` and `PUT /map/{slug}/intent` — and every read answers it, so a stated
  location that comes back replaced reads as a write being swallowed. PGM itself puts no such limit on where
  a monument may stand; near the spawn and discoverable is the whole of the rule.
- *Why it stands:* it is the author's ruling, and its subject is **agent authoring**. A monument that may
  stand anywhere near a spawn is one more position an agent has to choose well, judge for discoverability and
  defend in review; a monument inside the spawn is a position the build already knows. The freedom PGM allows
  is real and is not wanted here, so the studio spends it on having nothing to state.
- *Enforced:* `OB25` reports the replacement rather than performing it silently, and its remark says what to
  do — read the location back off the exported intent instead of stating it. On a map the studio did **not**
  build the stored location is authoritative: `GET /xml` renders the document, and `WoolEditor` moves the
  `<block>` with the region that names it, and the Wool monuments step is where an author places one by hand.

## Analysis / export pipeline

### The traversability gate is geometry-based; post-gate coordinate snapping can't flip it
The export gate (`Traversability`) derives navigation points from **region centres** and the
rasterized column map, not from the spawn/monument point coordinates that
`IntentGenerator.Apply` later rewrites. `PositionSnap.SnapXZ` moves a point ≤ 0.5 block, and the
gate's point→component resolver (`LabelAt`) already searches a radius-3 neighbourhood.

- *Looks wrong:* "gate checks the doc, then `Apply` mutates it" reads as a classic
  check-then-mutate race — but the mutated fields are not the fields the gate certified, and
  sub-block movement is far inside the resolver's slack.
- *Enforced:* `Analysis/Playability/NavPoints.cs`, `Traversability.cs` (`ComponentOf`),
  `Minecraft/Stamping/PositionSnap.cs`.

### A destroyable/core gates traversability the way a wool does
`NavPoints.Of` reads destroyable and core region centres alongside spawns and wools, and every goal
kind gates `Connected`/`Isolated`: an isolated destroyable refuses the export with the same `EX1` an
isolated wool does. It is the one reader every playability derivation takes its places from, so the
verdict, the coverage read and the kit budget cannot disagree about which journeys a match requires —
and they are handed the **ground** as one `WalkGround` — the built world's (`BuiltWalk`) on a board the
studio builds, the scan's (`WorldWalk.Ground`) on a map that ships its own world — so they cannot disagree
about where those journeys can go either.
`FeatureData.WalkAsync` is the one place that choice is made: the pre-flight asks its whole answer and every read of
the ground takes its `.Ground`.

- *Where a goal comes from:* the document where it carries one, and the authored intent where it does not.
  A destroyable's region is the box the stamper built its blocks from, so a goal whose box is not cast yet
  is kept out of the document rather than given a guessed region — right for the contract, and it would
  otherwise leave every read taken before a build blind to that goal. The document's copy wins where both
  name it, since that one has been placed.

- *History:* the gate was spawn/wool-only for one release, held open deliberately because whether a
  destroy goal *should* be required reachable the way a wool is was a gameplay question the corpus and
  the code could not answer. The author answered it (2026-08-16): an unreachable goal is a match nobody
  can finish, so it refuses — a hard 409, not a warning.
- *What is judged:* not the goal's own column — a destroyable and a core float a few blocks above the
  terrain by design — but the nearest navigable ground around its centre (the snap radius in `LabelAt`),
  which is the approach ground an attacker actually needs.
- *Enforced:* `Analysis/Playability/NavPoints.cs` (reads all four kinds, each with its owner);
  `Traversability.Check`'s `gating` list is spawn/wool/destroyable/core.

### The resolved intent is a build output and is not stored
`WorldBuilder` returns a `MapIntent` with every goal box cast, spawns snapped to the structures it
placed, monument locations filled in, `Build.MaxHeight` measured off the terrain, stamp seeds derived
and a goal's `materials` corrected where its size made the authored one wrong. None of that is written
back over the authored intent, and nothing caches it beside one.

- *Looks wrong:* the build resolves all that and throws it away, so a read taken before the next build
  cannot see a destroyable at all — the document skips a goal whose box is not cast, and that is what
  left the early playability reads answering over a destroy map's spawns alone (`TC5`).
- *Storing it buys the places nothing:* a goal's footprint is `ObjectiveFootprint.Centred(anchor, style)`
  — anchor and style, no terrain. Only `baseY` reads the surface. On `elderwold-10` the authored anchor
  is `(-20, 90)` and the cast region is `min="-21,25,89" max="-17,29,93"`: the X and Z were knowable all
  along and the **Y** is the whole of what the build added. A navigation point has no Y, so it reads the
  anchor and gets the same place.
- *And it would have no reader:* every consumer of `ResolvedIntent` — `MapExportComposer.BuildAndCompose`,
  `WorldReads.LoadAsync`, `SketchEndpoints` — is inside a call that has just built the world. A stored
  copy would be a cache with nothing to serve and a staleness to manage.
- *The cost of storing it is the level separation:* over the authored intent it replaces what the author
  asked for with what the build did, so Configure would show a corrected material nobody typed and the
  next compile would flip it back; in an artifact of its own it goes stale the moment the layout moves.
- *Enforced:* `Api/Services/DeclaredGoals.cs` reads the authored anchor; `WorldBuilder` writes no intent
  artifact.

### Protection regions gate traversability per team, and a defender is asked for the border
One navigability map cannot see the one way a small floating goal genuinely becomes unreachable: an
`enter` rule barring the attacking team from the ground its approach crosses — a goal tucked behind an
oversized spawn protection (the author's ruling; the same conversation that settled goal gating). So
where a map's apply rules provably deny a team entry somewhere, `Traversability.Check` walks that team's
own navigable set — the shared one minus its denied cells — from its spawns to every goal, and an
unreached goal refuses with the team named (`IsolatedPoint.For`).

**A goal asks two different journeys of two different teams** (the author's ruling). A team that must take
the goal has to stand on it, which is the walk above. A team that *defends* it never stands on it — its
wool room's `enter=not-<owner>` rule is what makes defending it mean anything — so what its own goal asks
of it is the **border**: the ground it may stand on has to reach the barred patch the goal stands in.
`Traversability.Approaches` walks it over its own ground plus that one patch, taken as the goal's
4-connected area of the team's denied cells together with the innermost union the author named around the
goal (`EntryDenials.Protection`), so a second protection on the way is a wall and not a way round, while a
wool room drawn as a room and its lane with a row missed between them is still one protection. A defender walled off from its own wool room refuses exactly as an attacker cut off from the wool
does, and the wiring every CTW map carries passes.

- *Which team defends a wool is not in `map.xml`:* `<wool team>` names a capturing team, one element per
  monument, so the document's `wool.team` is the team the monuments leave over (`WoolEditor.DefendingTeam`,
  written by the codec and by the editor alike). A wool every team captures has no defender and is stated
  as null.
- *A spawn protection admitting only its own team is not a fault:* it cannot cut off the team it admits.
- *The filter reader is deliberately permissive:* a team filter answers by its team, the boolean wrappers
  compose, and anything unresolvable answers "allowed" — an exotic wiring can only under-refuse, never
  invent a barred region that is not there.
- *Enforced:* `Traversability.TeamIsolations` + `Approaches` + `EntryDenials.Allows`; the entry-denial
  rasterization is `Editability.RegionMask`, the same one the block rules read, so two rule readers cannot
  disagree about which cells a region covers.

### A water lane is not a route; an open build zone over void is
Before the lane timer fills it, a water lane is a void a player falls into — the water arrives
(y0→y1) at the 45-minute mark, and a map that needs the lane to reach an objective would be
unplayable for the whole match a public server actually runs. The navigability map already says
this without a special case: a lane's columns have no Y=0 ground and its `deny(void)` rule makes
them `sealed`, which is not navigable, so a lane-only route reads disconnected and refuses.
The same gap with no rule over it reads navigable on purpose — a bare build zone over void is
*meant* to be crossed, block by placed block.

- *Looks wrong:* an unwired map (no `apply_rules`) reads its void gaps as navigable and passes.
  That is truthful, not lax: without a deny rule PGM lets players bridge the gap, so the map as
  wired genuinely connects. The wiring, not the gate, is what such a map is missing.
- *The author's ruling (2026-08-16):* a lane counted traversable pre-timer would ship a map that
  is never loaded on a public server; lane-only routes must refuse.
- *Enforced:* `Editability.Compute` (`void` rules over the Y=0 mask), `Traversability.Check`
  (navigable = `build_zone` | `filtered`, never `sealed`), pinned by
  `TraversabilityTests.A_water_lane_under_a_void_deny_is_not_a_route_but_an_open_build_zone_over_void_is`.

### Intended-gameplay walls and climbs are not traversability faults
A bedrock wall, a climb-up, a drop into a pit around a goal — obstacles a defender is meant to
hold and an attacker is meant to break or build past — are PGM's nature: block place and block
break are the game's verbs, so ground that costs blocks to cross is still ground. The
traversability gate therefore judges *connectivity of navigable ground*, never route comfort: it
refuses only what genuinely blocks — a protection region in front of a wool, a goal off the
navigable grid, a lane-only route — and no score or refusal penalizes an intended wall as a
"climb". A ten-block drop or climb as the only way to a goal is bad *relief design*, which is the
relief tooling's concern to surface, not a playability failure to refuse.

- *The author's ruling (2026-08-16):* wool rooms and spawns gate because their protection regions
  genuinely bar a team; monuments and cores are small floating objectives incapable of making
  ground non-traversable, so gating the walk *toward* them is right and gating anything more
  would refuse intended maps.
- *Enforced:* by absence, deliberately — nothing in `Analysis/Playability` measures climb cost,
  and nothing should without a new ruling.

## Sketch world synthesis (P9)

### Spawn-cube monuments fill the back wall first; the door wall is unreachable at real wool counts
`SpawnStructureStamper.Placements` iterates the back wall (`backNear`) before the door wall, six
cells per wall. The wizard clamps wools to at most 6 (`SketchEndpoints`), and a team captures at
most the wools it doesn't own, so monuments 1–6 all land on the back wall; a door-wall cell in
front of the opening would first be used by the **8th** monument.

- *Looks wrong:* the placement sequence appears to overflow onto the door wall and block the
  cube's only exit for "5+ wools".
- *Enforced:* the `[backNear, doorNear]` loop order in `SpawnStructureStamper.Placements` + the
  wool-count clamp in `SketchEndpoints`.

### The export temp world directory is always cleaned up
`MapExportEndpoint.BuildWorldZip` deletes its temp directory in a `finally`, so writer failures
don't leak the tree. (Failures do currently escape the structured-error path — that part is a
real finding — but the leak claim is not.)

## The library and a board's copy of a row

### A snapshot records no library row, and the two notes that do exist are one panel's
A board copies a library row's document and keeps nothing that points back at it. `themeSources`
and `biomeSource` are the only two notes on the wire, and both are read by `SketchThemeInspector`
alone — which row the theme in hand came from, and whether that copy has drifted from it. The two
room shells and the three dressing recipes record nothing at all, and nothing in `Export`, `Pgm`
or `Api` resolves a snapshot back to the library.

- *Looks wrong:* seven bindings copy a row and answer in three shapes, which reads as an omission
  one common `sources` table would close — and an author who edits a theme in the library expects
  the boards holding a copy of it to follow.
- *Why it stands:* the snapshot is the point. A library edit must not be able to rebuild a shipped
  map, so a note can never be more than a hint about where a copy came from, and a hint is worth
  what a surface does with it. Both notes serve one panel; a board authored over HTTP records
  neither, because no route accepts one. Making the hint uniform would put a fourth name on the
  wire, a migration under it and an optional row id on every finish write, for a fact only that
  panel reads.
- *Enforced:* `SketchLayout.FinishKeys` names the two, and a grep for `ThemeSources` across `src`
  reaches only the record and that inspector. A select that must say which row a snapshot is
  resolves it by **content** — `SketchThemeInspector.HeldBiome` matches each library row's document
  with `SameDocument` — which is what a board carrying no note needs regardless.

## The HTTP surface

### The refusal envelope is the studio's own, and RFC 9457 was weighed and declined
Every refusal answers `{error, message, findings[]}` rather than RFC 9457 Problem Details, whose
`type` is a URI dereferencing to what the fault means.

- *Looks wrong:* a bespoke envelope where a standard exists is the textbook case for adopting the
  standard, and the one thing that used to make it awkward here is gone — `GET /api/rules?rule=<id>`
  is exactly the lookup a `type` URI would point at, and it now answers only ids a caller can
  actually meet.
- *Why it stands:* the standard buys interoperability with clients outside the deployment, and
  there are none — `CLAUDE.md` states one deployment, no published API and no third party reading
  anything this writes. What it would cost is every caller: `RefusalDto`, `Refusals`,
  `ServerRefusal.SentenceAsync` and the shape `refusals.md` documents. A caller that wants the
  dereference already has it from the `rule` each finding carries, without the envelope changing
  shape to say so.
- *Enforced:* one envelope, written in one place — `Refusals.WriteAsync` and the
  `ErrorOptions.ResponseBuilder` behind `UseRefusalEnvelope`; `docs/refusals.md` § *How every gate
  says no* is the description, and `DocumentedFailureTests` holds the routes to it.

## Tests & fixtures

### "Synthetic fixtures only" permits committed seed JSON; "corpus harnesses" means the real map corpus
The `CLAUDE.md` Tests rule ("Synthetic fixtures only; corpus/round-trip harnesses live under
`tools/`, not `tests/`") draws the line at the **350-map real corpus**: sweeps over it belong in
`tools/` (`PgmStudio.RoundTrip`). Small hand-authored committed fixtures (e.g.
`tests/fixtures/boards/*.json`) driven by an integration test under `tests/` are the *synthetic* side of
that line, and integration tests without a 1:1 source unit have precedent
(`PgmStudio.Data.Tests/SchemaRoundTripTests`).

- *Looks wrong:* a `tests/` class with "round trip" in its name and no matching source unit
  pattern-matches the rule's ban.
- *Enforced:* rule text in `CLAUDE.md` (## Tests); precedent in
  `tests/PgmStudio.Data.Tests/SchemaRoundTripTests.cs`.
