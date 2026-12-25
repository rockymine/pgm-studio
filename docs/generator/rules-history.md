# Layout rules — the argument as it stood (history, frozen)

**This file is history.** The rules a finding cites are the constants in code, served by `GET /api/rules`
(id, meaning, fix, category, concerns) and listed by family in `docs/refusals.md`, whose table is generated
from them. What follows is the argument the layout rules were derived from — the corpus readings, the
author's rulings and the amendments up to 4 December 2026 — kept because nothing else can re-derive it. It is
not amended any more, its tags are retired, and an id here that no constant declares is not a rule. A new rule
or a change to one is made in its constant, its argument in the constant's `<remarks>`. The measurements it cites as `seed-stats.md` left the
repository in December 2026 and stay in its git history.

# Layout rules — the composer's v1 rule set (v3, frozen 2026-07-04)

The generator's actual content: per-role attachment rules, dimensions, and elevation defaults for
the plan composer (`docs/generator/model.md` §1, §5). v3 measures every rule against the
**twelve-seed corpus** (`tools/seeds/*.plan.json`; the eleventh, `big-board-…-parallel-mid`, is a
**trace of a real map** at 30/team; the twelfth, `mirror-tiny-map-cliff`, the tiniest at 5/team).
**FROZEN 2026-07-04**: the maxPlayers pass completed — every seed carries the author's per-team
count — closing the last blocker. Changes from here are **amendments** via the correction
protocol. Tags:

- **[corpus]** — confirmed by measured seed evidence (seeds cited).
- **[expert]** — author-stated, not yet exercised by a seed.
- **[open]** — awaiting the author's call (see *Open questions*).
- **[guess]** — still mine.

Rules are numbered for correction by id. Distances in blocks unless marked *cells*, and a distance
between two things on a board is **the walk between them over the walkable surface** — eight-connected,
a diagonal costing what a player walks rather than two steps, a climb charged the blocks it takes to place
and a fall counted but not charged, routing around voids — never the straight line through the air
(amendments 13 and 20). "Front" = toward the map centre / the enemy; "back" = toward the map edge.

## Definitions

- **Lane** — an elongated transit piece: length noticeably exceeds width, it carries flow between
  a dead end / objective and a junction. Not the hub (the junction residual the lanes originate
  from), not a stepping stone (standalone).
- **Connection (a `land` interface) [expert]** — two pieces connect wherever they share **any
  positive-length straight border** — that shared terrain is walkable. A border **narrower than the
  corridor minimum** (< G2) is a **narrow seam**: still a connection, legal and common in staircases
  and ledges (a 5-block shared step is one island, not two). Connectivity is therefore **split from
  corridor quality**: whether an assembled route is wide enough to fight through is judged on the
  **assembled footprint** by lane-chain analysis, **not per seam**. **Corner / point contact never
  connects** — two pieces diagonally across a point stay separate, even when other shapes share that
  same point (a point is not a walkable border).

## G — Globals

- **G1 [expert]** Grid cell **5** by default, but a parameter (4 is viable for finer detail). More
  fundamentally: the plan is a **mini layout** — the checkered-paper scale *proxy* map authors
  already draw, not block-true dimensions. Grid-born "artificial" distances are expected and are
  resolved downstream by the scale + roughen passes (design doc §2, "the plan is a mini layout").
- **G2 [corpus, revised]** The map's corridor width is the **size band's**, stated in blocks:
  **12** at nano, **14** at micro, **16** at milli and centi — and the wool approach one
  rung under it at **10 · 12 · 14 · 14**. Measured over 359 built CTW maps
  (`docs/world-scan/map-size-ladder.md`): the modal local thickness of a map's ground runs
  8 · 10 · 14 · 16 from the smallest maps up to the top of the ladder, the quartile a working lane sits at
  runs 8 · 12 · 14 · 16, and ground narrower than **8 blocks** is 1.5–4% of a map at every size, which is
  the floor authors build to. A width in blocks divided by the grid's cell is what lets the scale move: at
  cell 4 the reachable widths are 4/8/12/16/20 and the measured ladder's ends both land on one, at cell 5
  they are 5/10/15/20 and neither does. The composer draws on **cell 4**, which carries the map's lane
  exactly at nano, milli and centi.
- **G3 [corpus, revised]** Measured over 359 built CTW maps, 2-team boards run **50–300 wide ×
  95–620 long** at the quartile extremes, with the median rising by band — 78×166 at nano, 106×210 at
  micro, 138×288 at milli, 161×304 at centi — and an aspect of **2.0** at the median, 1.4–2.6 at the
  quartiles. 4-team boards are **square at all three quartiles**, side 165 / **222** / 279. Coverage —
  the share of the bounding box that is land — is **32–41%** at every band, so the board follows the land
  budget through it rather than being clamped to a size of its own. Wide-frontline designs legitimately
  exceed the old cap. All twelve seeds carry **honest per-team counts** (stored =
  the comfortable cap; the author notes maps play fine ± a few players): tiny 5 · base-2island
  10 · base-4team 10 · base-2wool 12 · wool-two-sided 12 · approaches 12 · isolated-spawn 14 ·
  odd-facing 16 · towers 18 · rotate 20 (XML-defined 16) · trace 30 · mirror-big-board 32. The
  envelope↔player coupling is G8.
- **G4 [corpus]** `rot_180` (2 teams) / `rot_90` (4 teams) are the defaults; `mirror_x`/`mirror_z`
  are valid and exercised end-to-end (`mirror-big-board` runs `mirror_x` through compile +
  export; `mirror-tiny-map-cliff` runs `mirror_z` through the same chain).
- **G5 [expert, refined]** Void gaps between *individual* landmasses: **10–20** for the
  crossing a route *depends on* — but a longer hop is fine when the **same buildable region
  offers a shorter alternative** (`four-team-towers-big`'s 25 sits beside 15- and 20-hops in one
  region). Lint therefore judges a region's **minimal** crossing, not every pair. Total crossing
  40–60. At **30 players/team** the traced `big-board-…-parallel-mid` runs each parallel lane as
  a single stone-free **35** crossing (also the region's minimum) — the hop envelope scales with
  player count (the G8 coupling).
- **G6 [expert]** Build headroom above the island surface: **≥20, up to ~40**. Island terrain
  height **5–20**. **The sky-layer smell:** low, flat terrain under a tall build cap casts a
  second play layer into the sky — players dig the base to bedrock, defend from above, and the
  match stalemates as coverless sky bow-fighting. So terrain wants height variation, and the cap
  is calibrated to the terrain, not set generously. Observer platform: out of player reach —
  **~5 above the build cap**, or off to the side beyond any build zone.
- **G7 [expert]** Follows G5: a single required-path hop stays ≤ **~20**; anything longer is a
  chain of hops (stones) summing to the 40–60 total crossing.
- **G8 [corpus, revised]** Map size is driven by the intended player count — `maxPlayers` is an
  *input* to the board envelope, not an afterthought — and the count's job is to name a **size band**. A
  map is not built for one count: it works across a range, and the ranges are the author's — **nano**
  6–13 players a team, **micro** 14–21, **milli** 22–31, **centi** 32 and up. Two counts inside
  one band compose to the same budget, because they are the same map. **Centi is the top of the ladder**:
  the server these are built for fields at most 32 a side, so a request for a bigger side composes the
  biggest board there is rather than a band nobody plays.

  | band | players/team | land/team | land/player | maps measured |
  |---|---|---|---|---|
  | nano | 6–13 | **2250** | 225 | 77 |
  | micro | 14–21 | **4025** | 242 | 90 |
  | milli | 22–31 | **7075** | 270 | 65 |
  | centi | 32+ | **8730** | 256 | 84 |

  Measured over 331 CTW corpus maps with both a team count and a player cap
  (`docs/world-scan/map-size-ladder.md`). Land per team fits `176 × players^1.12` (r = 0.83 on log–log),
  and an exponent of one is exactly "constant land per player" — so the coefficient is about **250
  blocks² a player at every size**, and the band is what quantizes a nearly linear law. Composer: player
  count → band → land budget
  = teams × the band's land/team, and that budget **buys two things**: nine tenths of a team's share is the
  team unit's, and the tenth each unit gives up funds the crossing's own stones — a fifth of one team's
  budget, shared, because both teams stand on it. A board's whole land is the band's either way.

## SP — Spawn

- **SP1 [expert]** The frontline→wool path never passes **through** the spawn (protection regions
  enforce this anyway); it **may pass around it** on a wide or split lane.
- **SP2 [expert]** Near the **back** of its lane — otherwise the space behind spawn is dead space
  with no purpose. (The current lint approximates "back" per-piece and misreads spawns placed
  mid-chain; honest measurement needs lane chains — `G24`.)
- **SP3 [corpus]** Faces the enemy by default; deliberate side-facing exceptions exist
  (`odd-facing-three-wool`, `four-team-wool-two-sided`, `mirror-big-board` all face left/right
  along their lane rather than dead at mid).
- **SP4 [corpus]** Raised spawns measured across the corpus: **+0 to +10** over base (the three
  base seeds flat; elaborated seeds +2/+4/+4/+4/+8/+8/**+10** — `mirror-big-board` spawns on the
  highest plateau). Common band **+4..+8**. `mirror-tiny-map-cliff` adds the first **lowered** spawn (**−2**,
  surface 7 vs base 9, wool at +2 above it) — at tiny scale the band extends to **−2..+10**.
- **SP5 [expert]** Spawn structure (cube, protection) is stamped at export; the stamp style may
  evolve. The plan reserves the area and floor level only.
- **SP6 [corpus]** Spawn **can** be `gap`-only (an isolated spawn island) — `isolated-spawn` and
  `isolated-spawn-approaches` both build it.
- **SP7 [corpus]** Resource placement (iron): **beside or ahead** of the spawn — players face
  mid and must see it. Iron *behind* the spawn is a bad smell (unseen, dead space). Corpus: 3
  beside, 2 ahead, none behind. (An earlier "violation" on `four-team-wool-two-sided` was a
  measurement artifact of the facing-semantics bug — the spawn points straight at its iron.)
- **SP8 [author]** A spawn's **egress steps by 1 level or takes a ramp**: a seam at **Δ≥2** ahead
  of the door is un-walkable bare (EL1's palette steps by 2, so bare seams are un-walkable by
  construction; bridgid-ii was hand-carved). Lint over the spawn piece's forward land seams; a
  cliff at the spawn's *back* is a legitimate wall and is not the egress. Note the corpus carries
  Δ2 spawn ledges on four seeds — the built form of each wants its ramp carved, which is the
  complaint's point.
- **SP9 [author]** A spawn door stands **≥15 blocks from bare void**, measured along the door's
  own line. A **build zone counts as ground** — the gap-only spawn (SP6) whose door opens onto its
  egress bridge is an authored motif; a *buffer* is exactly the declared emptiness this keeps off
  the doorstep (the `entrance-void` fault: a 25-deep drop at the door face).
- **SP10 [author]** **A spawn stands at least 55 blocks by the walk from the crossing's build band**
  (`spawn from crossing`). A spawn nearer than that walks straight out onto the frontline, and its team
  defends from the crossing rather than from its own ground. Judged off composed boards: every spawn the
  author called too close walked 43 blocks or less to the band, every one accepted 58 or more. The
  composer's gate holds its boards to it, and a drawn map takes a complaint.

## WL — Wool room

- **WL1 [corpus]** At the far/back end of a dead-end lane, inset ~**5**. Two-sided wools are
  authored twice (`four-team-wool-two-sided`: two stepped land seams into the room;
  `mirror-big-board`).
- **WL2 [corpus]** On a different lane than the spawn; wool↔spawn ≥ **20** — all 17 corpus pairs
  pass, tightest 22.4 (the base seeds), typical 36–58, up to 101 on the big board. The lane clause is
  hard at one reading: a wool room shares no edge with its own spawn (amendment 54).
- **WL3 [expert, clarified]** The plan records only the wool's position and floor level; the
  physical room (cage, pedestal — the 8×8 stamp today) is stamped at export. Requirement on the
  plan: the wool sits on a **flat plateau covering at least the stamp footprint and extending to
  the lane edges** (even in a 15-wide lane, the room area is flat edge-to-edge).
- **WL4 [expert]** Isolated-wool variant: the connecting `gap` is commonly **10–20**; the height
  delta varies in size *and sign* (see EL2).
- **WL5 [expert, re-anchored]** Wool-approach elevation: the room plateau itself is flat (WL3);
  the approach climbs in **steps 1–5 blocks deep**. The v2 cap (+6 total) measured room height
  *vs base*, which the corpus exceeds routinely (+8 three times, +10 once) — but a high room
  beside an equally high spawn is no climb at all. The meaningful metric is the **approach climb
  along the attacker's path**, measurable once climbs land (`G29`); until then the cap is
  provisional and the lint should not fire on room-vs-base height.
- **WL6 [expert]** 1–3 wools per team, each on a **distinct** lane.
- **WL7 [corpus]** Separation between a team's wools, measured over 8 multi-wool pairs:
  **46–143** blocks (46.1 / 58.3 / 64 / 70 / 75 / 85.6 / 95.5 / 143). Working minimum ≈**45**. That
  sweep was taken with a cardinal walk; the same routes cost up to a quarter less under the octile walk
  the preamble states, so the band reads high by that much and the sweep behind it is not in the repository
  to re-run (amendment 21). The evaluator does not read these numbers — `wool-wool-distance`'s band is
  learned from the teaching seeds and is already in the octile unit.
- **WL8 [expert; amendment 2026-08-31 — the term is retired]** Wool approach routes: the default is a
  **single chokepoint route**; real maps sometimes add **alternative routes** to the wool (and then a build
  zone may touch the wool room — see BZ5). **This is a description and no longer a scored term.** The
  `wool-ringed-hole` term that carried it decided its verdict on **piece names**: a hole ringed around a wool
  passed only where the ring's ids shared the room's prefix, so `south-rim` beside room `wool-south` failed
  hard and `wool-south-rim` — the same rectangles — passed. Worse, its second clause fired wherever fewer
  than two ring pieces shared that prefix, which is any enclosed void beside a normally-named wool room. It
  refused nothing real: none of the 33 committed boards carrying a wool fired it, and what it was reached for
  — a wool room nothing can get to — is `PL9`, a walk over the fanned graph. An isolated wool island is a
  sanctioned motif (`WL4`), not a fault.
- **WL9 [author]** **Spawn↔wool balance.** A team's wools sit **comparably far from the spawn**: the
  spread (max − min) of the per-wool spawn→wool traversal distances stays modest. A large spread means
  one wool is trivially defended (the spawn on its doorstep) while another is left to fend for itself.
  Bands learned from the teaching seeds (`wool spawn spread`). The **size-independent factor read**
  is the ratio max ÷ min of the same distances (`wool spawn ratio`) — a 40-vs-105 pair on a big board
  and a 20-vs-52 pair on a small one read the same 2.6× — with an **authored cap**: the intent seeds
  set the tolerable factor; traced maps do not widen it. Both ratio reads state an **ideal of 1**
  (amendment 44), where two wools are the same walk from their spawn: a band learned off the seeds
  has its lower edge wherever the closest one landed, and perfect balance is what the rule asks for
  rather than something it refuses.
- **WL10 [author]** **The spawn–wool–frontline triangle.** By surface traversal: each wool keeps a real
  distance to the **frontline edge** — the seam where the mid build band meets the land, the line an
  attacker crosses (`wool off crossing`, at least 59 blocks by the walk, measured at the most exposed
  wool; amendments 46 and 62) — and across a team's wools the triangle stays **balanced**: per wool, the
  *defence deficit* is its spawn distance minus its frontline distance, and the deficits' spread stays
  modest (`wool front balance`). The failure this bans: a front-near wool whose spawn is far (free to
  capture) beside a back wool whose spawn is adjacent (trivially defended) — the defender always guards
  the wrong door. Two **size-independent, authored-cap** companions: the ratio max ÷ min of the per-wool
  frontline distances (`wool crossing ratio`) catches the equal-spawn-but-unequal-front boards at any
  size; the **remoteness cap** (`farthest wool from crossing`, the largest per-wool front distance, any
  wool count) catches the stalemate the balance reads are blind to — a wool far from the front *and* far
  from everything can carry a perfectly balanced deficit while forcing the attacker to run the whole
  board into a defended chokepoint.
- **WL11 [author]** A wool room's **approach steps by 1 level or takes a ramp**: an entry seam at
  **Δ≥2** is un-walkable bare, the same reading `SP8` takes of a spawn's egress and for the same
  reason (EL1's palette steps by 2). The player who crosses that seam is the **attacker** — a team
  is kept out of its own wool, so nobody defends through the door — which is what makes the step
  worse here than at a spawn: it is met at the end of the run that decides the map, either as a wall
  to build up or as a drop that cannot be climbed back out of. Lint every **entry** interface of a
  wool-room piece rather than a facing: a room has no front, and every seam an attacker can arrive
  across is a door (`BoardCompiler.WoolEntrySegments`, the same set the cage cuts its doors on). A
  room reached only over a build zone states no land seam and is not this rule's business but
  `BZ5`'s.

- **WL12 [author]** **A bay or a hole between a goal and the front is at least 16 blocks across.** Negative
  space is
  crossed by **jumping** long before it is crossed by building: a short gap between a frontline and a
  wool room, or between a spawn and a wool room, lets a player tower at the near edge and jump in, and
  the approach the board was drawn around stops being walked at all. The measure is the **narrowest
  straight crossing** — the shortest line over the space with terrain on **both** ends, a run open at
  one end being a way out rather than a gap over. A space walled on three sides or enclosed (a `bay` or
  a `hole`, `NegativeSpaceKinds`) is asked; a space any **build zone** covers is not, since building
  over it is what the zone states. Where a crossing touches a wool-room or spawn piece and its other end
  is a piece fronting the crossing's build band, or another goal, the floor is **16 blocks**.
  Stated in **blocks**, never in cells: a floor stated as a cell count moves with the grid scale, and a
  jump does not care what the grid was.
- **WL20 [author]** **A bay or a hole between a goal and its own ground is at least 12 blocks across.**
  The crossing is measured as `WL12` measures it. Where its other end is the team's own ground away from
  the front — its hub, an approach — the floor is **12 blocks**, since the side that jumps that gap is the
  one already standing there (amendment 49).
- **WL21 [author]** **A wool room's door opens onto ground.** The blocks just outside a door, a block
  either side of its centre, are ground or a build area. A wool room is a house entered one or two ways, so
  it states its doors; one stating none takes a single door on the side of its region meeting the most
  ground, the side facing the middle on a tie, never one per wall (amendment 59).


## LN — Lane

- **LN1 [corpus]** Width **10** base — piece min-dims across 150 corpus pieces: 5-wide ×54 (the
  step/ledge idiom, **not** corridors), 10 ×81, 15 ×15, 20+ ×0 (the ">20 near mid/spawn" case is
  authored via assembled footprints, not single pieces). The stretch **in front of a wool stays
  ≤ ~16**.
- **LN2 [expert]** Length **20–50** before a junction or dead end; a lane may include a
  turn/twist (the L-shape case).
- **LN3 [expert]** Wool lanes dead-end at the back; the front end stops at the void edge
  (frontline) or at the hub. (Lane defined above.)
- **LN4 [expert, clarified]** Restated plainly in *Definitions*: pieces join along **any** shared
  positive-length border (a sub-corridor border is a legal *narrow seam*, not a break) — never at a
  bare corner/point.
- **LN6 [author]** **A hole touching no goal is at least 12 blocks across at its narrowest.** Measured as
  `WL12` measures a crossing, over the hole's narrowest straight run. A hole in a team's own ground is
  crossed on purpose, so it may be tighter than a gap beside a goal, and not tighter than a jump.

## HB — Hub / connector

- **HB1 [expert]** Connector/crossbar width: **10 is the floor** (smallest maps); **15 is the
  widespread value**. Hubs can also be authored as one big open **plaza** piece — the parallel
  trace's 30×30 `piece-5` — rather than emerging as a junction residual.
- **HB2 [seed]** Every frontline→wool path crosses ≥1 hub/connector piece. (Unchallenged;
  pending the new seeds.)
- **HB3 [expert]** Hub-widens-into-plaza (1.5–2× lane width) is wanted **at plan level**, not
  left to roughen.
- **HB4 [author]** **L and Z hub↔frontline composition.** The hub and frontline may fold into an
  **L** (mirror-mid `ex-11`: `hub-11`+`frontline-11`, one band holds a step) or a **Z-tetris**
  (`ex-14`/`ex-15`: `hub-14`+`frontline-14` offset, each with its own parallel non-touching band +
  steps, the frontline connecting onward to a rotation piece `piece-14`). Bands stay parallel and
  non-touching; the onward connection is the rotation point. The hub need not be one square — shape
  it. Evidence: `tools/seeds/teaching/mirror-mid-examples.plan.json`.

## FR — Frontline

- **FR1+FR2 [expert, merged]** There is **no overlap/abut rule**. The seed's 5-block overlap was
  authoring simplification (aligning a simple rect to one front-end). Build zones are simple
  rects; **overlapping terrain is allowed and harmless** — the alternative is carving with
  negative regions or region unions, needless complexity. What matters is the buildable span
  over the void; the sketch's Layout step places build areas precisely.
- **FR3 [corpus]** Defenders-hold-high-ground-behind-the-frontline is **common, never strict** —
  frontline towers are authored (`four-team-towers-big`, surfaces to 17 at the front;
  `rotate-wide-frontline`'s raised mid-facing steps).
- **FR4 [expert, split]** Two distinct "angles of attack":
  - **Team approaches** — ways to reach the enemy's side: **1–3** (corpus: 1 on six seeds, 3 on
    three); 1 is acceptable only if it is wide.
  - **Wool approaches** — ways to reach a wool room: WL8.
- **FR5 [expert, corpus]** Opposing frontlines may sit at **different heights per lane** — in the
  parallel trace one lane ends on a **13** frontline facing the enemy's **5**, mirrored so each
  team owns one high and one low end. The strategic telling: a team chooses the **high-ground
  route** or the **incline** — and the high ground is the lane **farther from your own spawn**,
  an intentional design choice (the stronger push costs the longer rotation).
- **FR6 [author]** **Split vs wide frontline; the band docks flush.** A frontline is either
  **split** — two tips with a gap, hung off a hub (the common form: mirror-mid `ex-6`
  `frontline-6a`/`6b` off `hub-6`) — or **wide**, one broad face (`ex-2`/`3`/`4`, 6–8 cells). The
  mid band docks **flush** against the front edge: across **both tips** of a split frontline
  (`band-6` spans `frontline-6a`..`6b`), or aligned to the **corners** of a wide frontline (`band-3`
  kept aligned to `frontline-3`'s ends). A specialization of BZ7/BZ8 at the frontline interface.
  **On a board played for cores or destroyables there is no width cap at all** (amendment
  2026-09-02): 6–8 cells is the wool board's figure, where a wide front feeds a wool lane and the
  strait it crosses is `CT12`'s 15–40. A destroy board's front may be as broad as the ground it docks
  — Weirbank's is 60 blocks — and what bounds it is `BZ9`'s geometry rather than a number: the zone
  abuts its pieces and does not carry on past them. `front line width` answers nothing on such a
  board, so it is neither scored nor banded there.
- **FR7 [author]** **Variable-length parallel bands are a rot_180 device, not mirror.** Dual
  frontlines with parallel bands may run **different lengths** (mirror-mid `ex-5`: `band-5a` z0–3 vs
  `band-5b` z0–2). Under **rot_180** the images rotate so each team owns one short + one long
  approach; under **mirror** it leaves one permanently-short approach players always pick — so use
  it only for rot_180. Sibling to FR5 (asymmetric heights per lane).
- **FR8 [author]** **A crossing spans the face it docks against.** Measured per piece side as the
  **frontline share** of the exposed run: authored crossing faces read **1.00** across the corpus
  (the BZ8/BZ9 fit), the worst incidental partial **0.40**, and the funnel fault **0.25** — a
  10-block zone on an 80-block face, invisible to players as a front. Lint fires below **⅓** on a
  real crossing (≥10 frontline blocks). The share is the whole of what it asks; the absolute width
  is `FR9`.

- **FR9 [author; amendment 2026-08-31]** **A crossing is at least 15 blocks of frontline.** The
  share `FR8` measures cannot see a front that is narrow in blocks and wide in proportion: a
  10-block frontline on a 10-block exposed face reads **1.00** and is still a funnel. Lint fires on
  any front line under **15** blocks. A narrow one that faces a wider front line of the other team is
  fine: one end is the funnel, the other the wide point (author, 2026-12-23).

## MD — Mid / stepping stones

- **MD1 [expert]** Stones vary: 2×2 cells, 2×3, larger. Raised, level, or (rarely) **lowered**
  relative to base terrain.
- **MD2 [expert]** Gap values per G5 (10–20 per hop).
- **MD3 [expert → CT]** A team's side reads as a **once-connected island the author cut apart**.
  Purpose: harder/riskier wool access, defenders slowed between spawn and wool, retreat over
  fragile player-made bridges instead of solid terrain. Formalized in the **CT section**
  (below) — team-side cutting per CT5; the mid follows the interface/carving reading (CT1).
- **MD4 [expert]** Stones sit entirely inside the build zone.
- **MD5 [expert]** Large neutral mid islands: rare; **not v1**.
- **MD6 [author]** **Band steps sit in a grid, aligned, never a 1-D chain.** Stepping stones inside
  a band are placed in a **grid**, parallel, aligned to (or slightly inset from) the band border —
  never a single chain funnelling all flow through one gap. Do: mirror-mid `ex-2`/`ex-4` parallel
  `step-2a`/`2b`; `ex-3`'s one large `step-3` padded inside, the band kept aligned to the frontline
  corners. Don't: the `gen-p30-t2-rot_180-s1` vertical stone-chain. On a wide frontline the stone edges align with the
  build-zone border. Refines CT7 (stones extend the team islands' lines) for stones inside a band.
  **Column count [author, 2026-07-05]: two lateral columns are the NORM, three the hard maximum**
  (three appears in exactly one authored example) — never a wider grid; "wide, not too wide."
- **MD7 [author]** **The crossing is not a long, thin strip.** The build band between the fronts is at
  least 24 blocks wide at nano, 32 at micro, 40 at milli and 48 at centi, and no longer front to front
  than twice its width. A band under either reads as a stretch to walk rather than ground to fight over,
  and with nowhere to pass each other the two sides simply push through it. Scored, not refused: the
  `middle zone width` criterion adds each shortfall over half the width needed, so such a board ranks badly.

## CT — The mid interface & fragmentation (read from the closure) [expert]

Every plan has a **closure**: its terrain pieces ∪ its build zones treated as land. A playable map's
closure is **one connected mass** — that is what the traversability gate proves, and all ten seeds
pass it. Reading the seeds backwards from their closures gives the fragmentation grammar — but the
mid and the team sides fragment **differently**: the mid is *carved*, the team side is *cut*.

- **CT1 — the mid is an interface, not a cut.** There is no team-separation cut — the symmetry
  axis already plays that part. What the author shapes as "the middle" is the **interface between
  the two team territories**, and that interface always connects through bridge zones. Its
  physical forms, author-labeled across the corpus:
  - **Clean** — one connected build region holding **0..n mid islands** (`isolated-spawn` 0 —
    team islands only; `base-2island`/`base-2wool` 2; `base-4team` 4; `rotate-wide-frontline` 7;
    `mirror-big-board`, `odd-facing-three-wool`, and `mirror-tiny-map-cliff` too — the tiny one
    with a single **axis-spanning mid island** carrying its Δ6 cliff). Several authored zones may
    still be clean when they **connect into one big region** — the discriminator is that players
    travel **freely** between the mid stepping stones. Mid islands may sit in a **grid** without
    making it a hash — that takes a fractured region or a centre hole.
  - **Parallel** — two or more separate zone chains giving parallel team approaches. Corpus
    example: `big-board-wool-two-sided-plaza-parallel-mid` (a real-map trace, 30 players/team) —
    two lanes, each chain being **one authored zone + the other zone's symmetry image** joined
    across the axis, the chains never touching; each lane a single 35 crossing with asymmetric
    frontline heights (FR5). The form has a rotation cost — `isolated-spawn` re-authored as three
    parallel zones would leave passing the enemy spawn as the only lane-switch point, where its
    clean mid lets players bridge from any interface to any other. **Form choice controls
    rotation options.**
  - **Hash `#`** — the build region is **fractured** (or holed at the centre) and the mid islands
    **interconnect**: every route is directed through them; there is no big region to move freely
    in. `four-team-towers-big` (the archetype: centre hole + four grid-aligned islands),
    `four-team-wool-two-sided`, `isolated-spawn-approaches` (hash with parallel traits: three
    interconnected mid islands, eight zones directing all flow through them).
- **CT2 — team side vs mid: the true interface.** A team's side is *at least* the islands holding
  its spawn and wools plus the **minimum other islands** needed to connect them. Mid islands are
  what remains, claimed by closeness to the map's actual middle point. This assignment — not any
  cut line — is the boundary the rules are based on. (For rot_90 the team side is **not** forced
  into one quadrant — mid pieces at the crossing may sit on the axes; see CT11.)
- **CT3 — fragmentation depth.** Fragmentation means **many hops between small islands** (the
  hash case). The per-map question is how deep that regime reaches toward the team side.
  Individual hops keep G5's 10–20; longer total crossings are chains of hops with fragments
  between.
- **CT4 — the island-size gradient [corpus].** Measured over the 90 fanned islands of the
  ten-seed corpus (`docs/generator/seed-stats.md`, "Island gradient sweep"): islands **grow** with distance
  from the centre — pooled Spearman(area, centroid-distance) **+0.61**, holds per-seed in
  **8/10**. Stepping-stone candidates are islands fully submerged in a build zone, or small
  (≤100-block) islands with exactly two build-zone interfaces — **minus two author exclusions**:
  - an island holding a **wool or spawn marker is never a stone** — it carries intent, belongs to
    a team, and the marker constrains who can cross it (a spawn or wool at the island's centre
    means both teams can never share the transient link). Currently vacuous in the corpus (no
    measured stone held a marker) but binding on the composer.
  - a stone whose **every interfacing zone component touches only one team's islands** is a
    **team transient-link**, not a mid stone — the encased pad between a team's own islands (the
    WL4/SP6 bridge pads). Corpus examples: `rotate-wide-frontline`'s four 100-block corner pads,
    each sitting exactly between the spawn mass and a wool platform with both zones coming from
    them, none from mid — all four deep in the team third (63.6), as their function demands. (If
    such a pad *also* bordered a team-connecting zone it could be tagged mid, but connecting two
    marker islands stays its main function.)

  With that split the gradient sharpens: **mid stones thin 17/4/0** over the mid/transition/team
  distance thirds — a hard zero in the team third. Size is a measurement convenience, not the
  definition: `odd-facing-three-wool`'s 400-block L-island is functionally a **large stepping
  stone** — the long side borders the geographic mid, the short side feeds the team area. The two
  grow-outward exceptions (`odd-facing-three-wool` ρ 0.00, `rotate-wide-frontline` ρ 0.15) share
  one mechanism: the largest landmass is a **mid-band spine** with only 350–450-block pads beyond
  it. (MD1/MD4 describe the stones themselves.)
- **CT5 — carve the mid, cut the team side.** "Cut" is the wrong picture for the middle — it can
  hold many islands; the mid operator is **carving**: shaping the interface's islands and zones
  directly into one of CT1's forms. Cutting belongs to the **team side**: severing a piece from
  its parent isolates it behind a bridge — the isolated wool (WL4), the isolated spawn (SP6) —
  and, deliberate variants aside, each team side stays internally land-traversable after cutting.
- **CT6 — the fragmented-island "seed" is the whole corpus.** No dedicated seed is needed: every
  seed *is* a fragmented closure, and the interface statistics are the measured zone/hop numbers.
- **CT7 — stones align with the team islands [expert, corpus].** Stepping stones and mid islands
  are **grid-aligned with the actual team islands** — they sit on the team islands' lines,
  especially along the build-zone borders. Seen across essentially all the maps, and the standard
  look of 4-team CTW (`base-4team`, `four-team-towers-big`). For the composer: stone placement is
  not free scatter inside a zone; it extends the team islands' lines into the mid.

- **CT8 — internal holes are the rotation device [corpus, author; amendment 2026-07-04].** The
  closure encloses internal void pockets — **holes** — in **12/12 seeds** (2–13 per fanned board,
  4–72 cells... sizes in proxy cells; always in symmetric orbit multiples). "These holes are what
  enables player rotation" (author): a loop around a hole gives alternative routes between lanes
  without retreating through a single chokepoint. Three formation mechanisms, all corpus-exercised:
  **authored land holes** (`[]` pockets in the terrain itself — the parallel-mid trace ×2,
  `rotate-wide-frontline` ×4, `four-team-wool-two-sided`, `mirror-big-board`); **land+zone
  enclosure** (the pocket closes only when build zones count — `odd-facing-three-wool`,
  `four-team-towers-big`, `mirror-big-board`); **zone-touch enclosure** (mid build regions touching
  team terrain seal the pocket — both `isolated-spawn` seeds). Not mandatory ("not every map has to
  have one, but most do" — author) but measured universal at closure level: the composer treats
  **≥1 closure hole per team side as the default** and holelessness as a sampled exception; a lint
  flags a holeless plan, never blocks it.

  **Function is read from the hole's ring** (the pieces/zones bordering the void)
  [author, corpus-refined]: a hole whose ring **contains a wool** (a wool-carrying piece or a
  `wool-room`) is the **hole-mediated two-approaches device** — attackers route around the void
  into the room from two sides (the WL8 pattern realized by a hole); every other hole serves
  **rotation**. Measured: strict wool-ring holes are the three base seeds (`bar-w` in each) and
  `odd-facing-three-wool`'s `wool-3`, all sitting in the **far** distance third (deep team side,
  where rooms live); rotation holes run **78% near/mid** (18 distinct hole types). The base-seed
  hits are **author-confirmed** two-approach wools: an approach that crosses the sealing zone
  (bridged, not walked) still counts as an approach. Two cautions
  from the sweep: (1) WL1's *authored* two-sided rooms are a **sibling device** — seam-mediated
  (two land seams into the room), not necessarily hole-mediated; `four-team-wool-two-sided`'s
  land hole is one hop from its room's two seams, `mirror-big-board`'s land holes are unrelated
  to its wool entirely. (2) A **fourth formation mechanism** exists: the all-zone ring
  (`four-team-wool-two-sided`'s centre hole is bordered by zones only, no terrain piece).
  Composer: default holes are rotation holes (near/mid); a wool-ring hole is only produced when
  deliberately drawing the WL8 two-approach variant, never by accident.

  **A hole is an enclosed buffer** [author, 2026-07-05]: "a hole is kind of a buffer between lanes …
  if all four corners touch something, then it's a hole." Annotate holes with a `buffer` piece
  (non-generating) — as the `hole-*` buffers do in `mirror-mid-examples.plan.json` and the `hole`
  buffers in `rot-90-mid-example-*.plan.json`.

- **CT9 [author]** **The frontline rotation hole.** A split frontline + hub + band **encloses a
  rotation hole** in the tip-gap: the hub caps it above, the band (or a bridge) below, and a
  **buffer gap between band/bridge and the hub** is the void (mirror-mid `ex-6` `hole-6` between the
  tips under `hub-6`; `ex-8` `bridge-8b` splits the gap into `hole-8a`/`8b`; `ex-11` `hole-11`). A
  bridge bordering the frontline (`ex-8`), a step between the parallel bands (`ex-9`), or steps
  inside each band (`ex-10`) supplies the rotation link while preserving that buffer-to-hub hole.
  The CT8 rotation device realized at the frontline.
- **CT10 [author]** **rot_90 mid archetypes.** Fanned about the origin, 4-team mids recur as
  (`tools/seeds/teaching/rot-90-mid-example-*.plan.json`): **grid + central hole** (`ex-1`: a 2×2
  zone grid, one central hole from the fanned `hole` cell); **window-frame** (`ex-2`: 3×3 grid → 4
  holes; `ex-3`: L-frontline frame + a central rotation `stone-1`); **full centre region** (`ex-4`);
  **large central void** (`ex-5`: a 3×3 hole); **plus** (`ex-6`/`7`/`8`: four zones + a centre stone
  or hole). These specialize CT1's clean/hash forms for rot_90.
- **CT11 [author] — mid pieces at the crossing may sit along/atop the axes [corrects the inter-image
  clearance invariant; refines CT2].** A team's rot_90 islands are **not confined to one quadrant**: a
  frontline may **straddle the x=0 / z=0 axis** — `rot-90 ex-6` `frontline` [-1,-5,2,2] and
  `ex-7`/`8` [-3,-5,4,2] all straddle x=0 — and its four fanned images **abut cleanly at the axis**
  to form the plus/cross mid. That is the move a near-axis-but-off-axis piece cannot make (its
  quarter-turn image self-collides — the p5/t4-rot_90 infeasibility, G35). This **corrects** the
  G32-A grower's blanket "≥10-block clearance between all orbit images": the clearance keeps the
  **team sides** separate islands, but **mid pieces at the crossing (frontlines, mid stones) may
  reach and sit on the axes.** The unblock for the rot_90 self-collision. **Order-2 (rot_180/mirror)
  centre islands are the same licence:** a mid stone whose near edge sits **on** the axis (u=0) has its
  single fanned image **abut it across the axis** into one central island — a v-centred stone → one
  island, a v-symmetric pair → two (the `ex-10` form). Images that merely **abut or coincide** at the
  axis are one physical island, not a clearance breach; only **interior overlap** (a stone off *both*
  axes under rot_90) stays forbidden.
- **CT12 [author]** **The CTW strait is 15–40 blocks.** On a two-team wool board, the **direct
  crossing** between the two team islands — a build region carrying the pair with no third landmass
  in it — spans 15–40 blocks (the walk over the empty cells). Closer is two halves all but merged
  (the flush-fan fault produced literally one landmass); farther is a crossing nobody bridges.
  Chains over stepping stones are **not** straits — each hop is G5's — and a mid island between the
  teams makes the crossing indirect by construction, so complex mids are out of this rule's reach.

- **BZ2 [expert]** Lane backs (spawn, wool) sit **outside** the buildable area. Lanes and build
  zones *intentionally restrict and guide* the player — their function ensures gameplay and flow;
  a map is not an open greenfield playground. (The "narrower than the island" phrasing is
  dropped; the outside-ness is the rule.)
- **BZ3 [corpus]** Directed bridge: **10** wide dominates (26 of 43 corpus zones); 5-wide tight
  chokes exist (×5, lint-flagged, intentional); 15+ for open bands (×12).
- **BZ4 [expert]** 4-team: zones connect all teams; often with a **hole at the centre** so
  players must walk/bridge around it rather than straight across.
- **BZ5 [author]** **A build zone never touches a spawn piece**, as it never touches a wool room
  (`BZ6`). A zone against the spawn lets players bridge from the void straight into it. A water lane
  is a build zone that opens later and is held to the same rule.

The four rules below are **author-curated (amendment 2026-07-04)**: evidence is the teaching
sketch `tools/seeds/build-interface-dos-and-donts.plan.json`. The sketch informs **build-zone rules
only** — its islands are scaffolding (its `piece-9` dead-end is disclaimed), and it is not part of
the stat corpus.

- **BZ6 [author]** **The mid build region never interfaces a wool piece — and never contains a
  wool position.** Otherwise players bridge freely through the mid straight into the point and
  there is no gameplay direction. A zone touching a wool room exists only as the *deliberate*
  WL8 two-approach variant (BZ5's wool note), never as mid-band spillover.
- **BZ7 [author]** **Dock, don't overlap.** A connecting zone snaps **flush** against the pieces
  it connects (shared border, zero area overlap) — designers extrude a lane into an L/T-section
  for the zone to *visually dock against*, which is also what makes layouts readable. One
  sanctioned overlap form: the **clean-mid plaza** (sketch `zone-11`) may fully encase mid stones
  and partially lap the frontline pieces it connects — but stays in bounds, never overflows
  outward into unconnectable void, and never laps pieces it does not connect (`zone-12` is the
  negative: needless overlap + void overflow, "a prominent contamination in the generated seeds").
  A zone may cut across an L-shaped assembly only **preserving the L's geometry** (flush with one
  border, forming a straight line — sketch `piece-8`/`zone-4`/`piece-4`).
- **BZ8 [author]** **A bridge region requires readability.** Docking into a **large island's long
  straight face** needs a small **connector extrusion** (~2 cells wide, the "offspring" piece from
  the island) carrying the interface; a 2-wide zone lapping an 8-cell straight edge with no
  connector is the named failure. The good ends of the spectrum: a zone spanning the **full width
  of a narrow lane end** (sketch `piece-10`↔`zone-5`), and a connector piece with "the perfect
  width to bridge the gap and no overlap" (sketch `piece-6`↔`zone-2`↔`piece-3`). Zone width ≈
  interface width ≈ connector width.
- **BZ9 [author]** **Fit — a zone is bounded by the ground it docks, not by a width.** What it may
  not do is **overhang**: carry a stretch beyond the last ground it meets, which connects nothing and
  reads as no man's land a player walks into and stops. Oversized mid regions spanning the whole
  board width "AND more" are that fault at its limit.

  Three shapes are **not** the fault, and the rule is stated so they pass (amendment 2026-09-02).
  A zone may cover **part** of a face: on a board shifted along one axis under `rot_180`, a crossing
  joining the two team islands lands against some of each piece's edge and no more. A zone may be
  **wider than any one face**, where the extra width docks the **mirrored images at their corners** —
  the same shifted board, taken the other way. And the span **between** two docked ends is the
  crossing itself and touches nothing by construction; a zone aimed across a hop it does not reach is
  `G5`'s question, not this one. The measure is therefore not whether a line of the zone meets ground
  but whether it lies **outside the span of the lines that do**, taken across the axis the zone's own
  contacts lie on. Millrace's hand-authored crossing is the worked example that passes: a wide zone
  lapped by two pieces on one side and framed by corner islands on the other, with a strip in the
  middle that touches nothing and is the crossing.
- **BZ10 [author]** **Band depth — no long-thin band.** Beyond BZ9's width fit, the band must not
  run **long and thin** into the frontline: a deep 2-wide band is the named smell (mirror-mid `ex-0`
  `band-0` 4×9; `ex-1` `band-1` / `ex-12` `band-12` 2×tall — the negatives). Parallel individual
  bands (`ex-7`) are acceptable only when **short**; a long frontline-band group degrades back into
  `ex-0`/`1`/`12`. BZ9 governs the band's width across the gap; BZ10 governs its depth from mid to
  frontline.
- **BZ11 [author]** **One zone for a compact middle.** Several zones merging into one region whose
  union is itself a **plain rectangle** are a stitch one zone would have drawn — the author reads
  one crossing, the player a patchwork (the four-zones-over-a-30-block-middle fault). An **L/T-shaped
  union is not stitching**: rectangles are the only shape a zone comes in, so a region that turns a
  corner needs several. Several zones are otherwise right only as **separate regions** — one per leg
  of a legged frontline, one flush zone per mid island (`frontline-dos-and-donts` teaching sketch).
- **BZ12 [author]** **A water lane covers void, never terrain.** A water lane is a build zone that opens
  later in the match, so it is drawn over the gap it will open and not over land. Where it overlaps a piece,
  that part of it is already ground and opens nothing: trim the lane back to the void. A build zone open
  from the start may overlap terrain by design (`BZ7`'s plaza); a water lane may not.

## EL — Elevation

- **EL1 [corpus; amendment 2026-08-31]** **A land seam of Δ≥2 is ground a player cannot walk up**, and the
  rule is the list of those seams. The plateau step unit is **2** — the authored surface palette was base 9 +
  even steps up (9/11/13/15/17/19, all odd), extended **below base** by the traced
  `big-board-…-parallel-mid` (frontline at 7 and 5) and down to **3** by `mirror-tiny-map-cliff`, so the
  palette is **3–19** and the 137 measured land-interface deltas are even by construction: histogram Δ0 ×47,
  Δ2 ×73, Δ4 ×10, Δ6 ×4, Δ8+ ×3. **The consequence is what the rule is for**: on a board built from that
  palette every non-flush seam is a step nobody walks, so the seam wants a ramp or a flight carved into it by
  the terrain, and the lint's output is the work list for that pass rather than a fault to redraw around.
  `SP8` and `WL11` are this same reading asked at the two seams where the step decides a match; a seam either
  of them speaks for is theirs, so one seam is named once.

  **The palette is not itself the rule, and a plan may leave it.** A flight of one-block treads is authored
  ground: every seam in it is a walk, and the author chooses whether to state the stair on the plan
  (`showcase/05-steps`) or state a drop and cut the stair from one sketch polygon with anchor heights and a
  slope. The earlier reading tested a piece's own surface delta from the global — which coincides with the
  palette only while that global is odd, and 39 of 94 boards state an even one, where it inverted (`G231`).
- **EL2 [expert]** Height deltas across `gap`s work **both ways**: attacker builds up and arrives
  low (defensive device), or the defended wool sits low and the defender holds height advantage
  *inside* the room.
- **EL3 [expert]** `land` interfaces: walkable step ≤1; 2–3 only as an explicit jump/ledge
  feature; ≥4 is either a **cliff** or a **stepped path edge** (the seam borders a staircase
  route). Neither is annotated: see EL5/EL6.
- **EL4 [expert]** Per island: base + up to **2** raised sections (not 1). Roughen never changes
  levels, only outlines.
- **EL5 [corpus; amendment 2026-08-14]** Cliffs (one-way drops) are made by **terrain, not by an
  annotation**. A drop is whatever the ground does at a seam — a plan states a surface per piece and
  the terrain carves the rest, so a cliff is a consequence of two heights meeting, never a mark. The
  only interface a plan authors deliberately is a **wall** (`walls`), which stamps a structure; a
  `cliffs` list was authored, read by nothing but the lint that demanded it, and is deleted. The
  corpus reading it produced is kept below as measurement.
- **EL6 [expert]** **Cliff qualification** — what separates a real cliff from a stepped path edge. It is
  read off the **built surface**, where a face's width and drop are measured on the ground rather than
  declared. A cliff (a) cuts the **full width of a lane**,
  (b) is **≥10 blocks** wide, and (c) carries **Δ≥6**, *or* a shallow **Δ4 that walls a pit**
  (EL7's opposing-cliff geometry) with no gentle bypass — a lone Δ4 dead-end step-up is just a
  staircase edge, however wide. Of the corpus's 17 Δ≥4 seams this reproduces the author's
  verdicts exactly: rotate-wide-frontline 0 (5-wide strips + one lone step-up), mirror-big-board
  2 (the spawn-plateau seam Δ8 and the east cliff face Δ6), odd-facing 3 (the Δ8 jump + both pit
  walls). Scale note: the corpus's smallest qualifying cliff is `mirror-tiny-map-cliff`'s
  **10-wide Δ6** on its axis-spanning mid island ("9 vs 3", marked) — exactly at (a)/(b)/(c)'s
  lower bounds; the thresholds are absolute, and tiny maps sit right against them.
- **EL7 [expert, new]** **The pit** — twin opposing cliffs flanking a wool approach
  (`odd-facing-three-wool`): slows attackers like a bridge-gap but more forgivingly (a fall is
  recoverable bridging, not void), lets defenders reach bedrock faster, and the air exposure
  prevents tunneling to the wool. A gentler alternative to placing a build-zone gap hard against
  the room.

## GO — Destroy goals

- **GO1 [author; amendment 2026-08-16]** **A destroy goal sits three to four times as far from the
  enemy's spawn as from its own, by walk.** Per goal: the traversal from the owning team's nearest
  spawn and from the enemy's, both over the fanned closure (pieces ∪ build zones — the cross-team
  leg crosses the axis, so the un-fanned surface would cut it), ratio enemy ÷ own held to
  **[3.0, 4.0]**. Under the band the goal falls to a rush before a defence can form; over it the
  attack is a march across the whole board into a set defence. Calibrated by the author on the two
  shipped boards (3.0 and 3.9 by walk); the older 164-map 2.9-median table was straight-line off
  region centroids — the retired unit (amendment 13) — and does not bind this band. Scored by
  `goal-spawn-ratio` against the authored band, worst goal counted; a goal with **no** route is not
  this rule's business but the traversability gate's, which refuses the export outright.

- **GO2 [expert]** **A team's own destroy goals stand 35–65 blocks apart, by walk.** Two goals a team
  defends from one position are one goal with two names, and two so far apart that no position covers both
  make the defence a shuttle rather than a stand. The measure is the walk between them over the fanned
  closure, in the octile unit the preamble states — the destroy-side counterpart of `WL7`, which separates a
  team's wools. Applies with two or more goals owned by one team.

- **GO3 [expert]** **Opposing destroy goals stand 85–150 blocks apart, by walk.** This is what the contest
  spans: under the band the two objectives are close enough that a rush reaches one before the other team has
  formed, and over it the attacker crosses a board's width into a set defence and the match settles into a
  stalemate. The measure is `GO2`'s walk read across the axis rather than within a team, so one traversal
  answers both. Applies where both teams carry a destroy goal.

- **GO4 [author]** **A destroy goal sits 40 to 90 blocks from its own spawn, by walk.** The measure is
  `GoalDistances`' own-spawn leg — the same walk GO1's ratio is built from, judged here on its own rather than
  against the enemy's. Under the band the spawn is already standing on the goal, leaving nothing to defend;
  over it the spawn cannot reinforce before the goal falls. A straight-line sanity sweep of
  `pgm-studio-mapgen`'s 54 destroy maps (180 team-goal pairs, spawn point to goal-region centroid) reads
  median **55.5**, already inside the band on 66% of pairs before the walk is even taken — walking only
  lengthens a straight line, so the true in-band share is a floor rather than a ceiling. Scored by
  `goal-spawn-distance` against the authored band **[40, 90]**, worst goal counted; a goal with no route is the
  traversability gate's refusal, not this rule's.

## PC — Pieces are anonymous

A narrow seam is legal connecting geometry per *Definitions*, so there is no per-seam width lint: corridor
quality of an assembled footprint is measured by lane-chain analysis, not seam by seam.

The corner lint is declared in code rather than stated here. `PC-C` is
`PgmStudio.Pgm.Boards.BoardRules.CornerContact`, so `GET /api/rules?rule=PC-C` answers what it means and what to
do about it, with the category and concerns every gate rule carries. A bare corner between pieces not already
in the same land component is still linted, and the plan validator is the only thing that fires it — a rule a
gate raises has to resolve in the catalogue, and a second statement of it in this file would be a copy free to
disagree with the one that runs.

- **PC1 [expert]** Pieces carry no semantic role by default — a piece is a modeling unit (cut for
  elevation, cornering, or interface-driving), and one *lane* is typically several pieces. Meaning
  is **derived from the assembled graph**: a lane = a maximal chain of pieces joined by full-width
  land interfaces with no branching (elevation steps and corners do not break it); a hub = a
  junction **region** (degree ≥3 in the walk graph, e.g. the "plus" in front of a spawn), which may
  sit mid-piece and is never reliably a whole piece; a degree-2 corner is not a hub; a mid /
  stepping-stone = a markerless standalone piece inside a build area.
- **PC2 [expert]** Route *purposes* are contextual, never authored: the same piece can be defender
  egress, an attack route, and the shortest wool-to-wool rotation, depending on which team's spawn,
  wools, and bridges you measure from (the isolated-spawn seed's centre plate is all three).
- **PC3 [expert]** Two roles remain explicitly authorable because they carry intent, and both are
  **optional**: `wool-room` and `spawn` (see ST1/ST2). Everything else is `piece`.

## ST — Stamped structures (export)

- **ST1 [expert]** *Wool room piece* (optional): defines the full room **region** and **sizes the
  stamped cage** — the shell footprint is the piece inset one block, per the WX rules
  (`docs/world-export/structures.md`). Nothing under it is sealed — the room region's own `enter`
  filter is what keeps an enemy out, at any depth; a **redstone line with a torch at either end** lies on the
  last block row at each of the room's **entry interfaces** — every terrain↔room land seam, whether
  full-width or narrower than the corridor minimum, and every abutting build-zone edge (WX6) — the
  conventional marker for where entrance protection begins. A seam under the corridor width is still
  the way in, so it carries a line and a door like any other. The editor renders terrain↔wool-room interfaces **red**. Each of the four corner chests
  turns to open into the room rather than facing a wall: a corner touches two shell walls at once,
  and the room's own door breaks the tie — every chest faces away from whichever of its two walls
  sits on the door's axis (`RoomFrames.Interior`).
- **ST2 [expert]** *Spawn piece* (optional): defines the spawn **region** and **the ground the
  spawn room is framed on** (the WX footprint rule). Iron placed inside it is **auto-renewed** in
  the generated XML (load-bearing for gameplay); lint: every iron marker's **whole cube** belongs
  inside a spawn piece, since one half in renews half of itself and one outside is a block a team
  mines once. Spawns have no redstone line.
- **ST3 [expert]** *Iron structure*: an iron marker stamps an iron-block cube of `WX8`'s span,
  centred on the marker and put back on the block lattice. Every marker on a board resolves through
  the same rule, whether it stands beside a spawn room or alone on a piece that carries none: the
  cube fits inside the piece it rides or the marker resolves unplaceable (`WX9`) and nothing is
  stamped for it.
- **ST4 [corpus; amendments 43, 58, 60]** *Pre-built wall*: a line through two or more block corners, **2 blocks
  thick** across every leg at any angle, **three courses of bedrock** over the ground it crosses — measured from the surface
  the **built terrain**, not the surface the plan drew the approach at — over solid bedrock down to y=0, and
  nothing over the bedrock. The top is **one level across the whole run**, taken from the **highest** ground
  the wall crosses: a top that followed the ground per column would step with it and read as a curved wall,
  and a top taken from the average buries the wall wherever the ground rises past it. Ground that falls away
  along the run therefore leaves the wall taller at its low end, and past **four courses** there the export
  complains — a wall that tall stops reading as a line to hold and becomes a blank face a team builds over
  rather than fights at. A plan-compiled wall is the line down the middle of its seam's box, full seam
  width. Corpus pattern (11 walls over 5 seeds): walls sit on **gentle seams** — every marked interface has
  Δ ∈ {0, ±2} and border 10–15; nobody walls a cliff. Narrow seams are legal wall carriers.

  A wall's supply is a **defence chest**, a marker of its own (`ChestMarker`, `ChestRecipes.Defence`) standing on the
  ground at one block and fronting one way. A compiled wall gets one on a lane ≤ 10 long and two on a longer
  one, evenly spaced along it, each **one block out from one face**, fronting away from the wall; a chest
  placed by hand beside a wall fronts away from it, and any chest turns a quarter at a time. **Which face is
  derived**: the **approach** side, the one further from the wool, which is the same side the wall already
  takes its height from. A wall is a place a defence is *built* — a few courses of bedrock and a barricade
  raised on it out of what the chest holds — and both teams reach that line across the ground the attack
  arrives over, so the supply stands away from the wool and is met on the way to it. `ContactGraph.WallChestPiece`
  answers it and the compiler resolves it to a face per orbit image, a reflection swapping which face has the
  smaller coordinate. A full 27-slot half-stack loadout each: dark-oak + spruce planks and crafting tables to
  build with, end stone + a redstone block to reinforce, and two Efficiency II iron pickaxes.
- **ST5 [author]** *Build-region outline*: the build region is marked in the world by an **unpowered
  redstone line at y=1**, one air block clear of the region — so two blocks out from its edge — and
  holding that same one-block clearance from terrain. Only the **void-facing** edges carry a line: an
  edge docked against terrain is already marked by the terrain, and terrain overhanging the region
  pulls that line back rather than letting it touch. Clearance is measured **diagonally as well as
  along the axes**, which is what separates a line running *beside* a terrain column (a block shorter
  at that end) from one passing *past its corner* (full length). Where two void-facing edges meet at a
  convex corner the two lines **turn into each other**, so a region hanging free in the void is ringed
  while a region bridging two pieces gets two plain lines and no corner.
  <br>The outline follows the **cells, never the authored zone list**: zones sharing a border are traced
  as one region, an enclosed pocket inside such a region gets a ring of its own, and two regions
  touching only at a corner come out as a single unbroken staircase. A pocket ringed by regions that
  merely stand around it is outlined too, a side at a time, each side cut back by the clearance to the
  region diagonally beside it. The rule is scale-free — every length follows the zone and the board's
  cell size. Evidence: the teaching seed `tools/seeds/teaching/build-region-examples.plan.json`, whose
  markers are what a plan of that shape exports.
- **ST6 [author; amendment 2026-08-31]** *Destroyable platform*: a **5×5, one-block-thick bedrock
  plate**, seated `ObjectiveFootprint.PlateDepth` (**3**) courses beneath the surface block of the ground
  **the goal itself resolved on**, under each **destroyable** — never thicker, which would read as a wall
  grown out of the floor rather than a plate under it. The depth is measured from the goal's own box and not
  from the plate's square: the 5×5 is fixed and the goal did not choose it, so on a goal near a lip it
  overhangs ground that is not the goal's, and a plate taking the tallest column of its own square buries
  itself under something else — on `opus5-tiefkreuz` a sheet of bedrock fifteen blocks *over* the monument it
  was meant to sit under, with no plate beneath the monument at all. One surface read per objective, used by
  both the box and the plate. It stops the goal being undermined from below and the ground under it being
  mined out from under it. **A core takes no plate**: a core is won by digging under it until its lava
  leaks, so bedrock at a fixed depth is a floor laid across the objective's own rules, and a
  `float`/`leak` pair asking to dig deeper than the plate would be one the terrain silently refuses.
  The **defence chest stands on the ground** at the footprint's centre column under both goals, beside
  the monument, not in the space the plate opens under the terrain: the plate is what goes into the
  ground, and a chest three courses down under whole terrain is a supply nobody can see or reach
  (`GoalRecipes.Plate` and `ChestRecipes.Defence`).
- **ST7 [author]** *Goal sky marker*: every wool room, destroyable, core and capture point carries a
  small marker — a solid 3×3×3 cube or a 3-D asterisk, the shape a per-call choice — floating clear of
  `BuildIntent.MaxHeight` (a fixed clearance above it, or above the tallest built terrain when no cap
  is authored), so it sits out of build reach by construction. One marker per already-fanned goal
  entry — a wool room, a destroyable, a core, a point are each one list entry per symmetry-orbit image
  (`BoardCompiler` fans team-outer) — so a mirrored board's markers match without the stamper
  (`GoalRecipes.Marker`) doing any orbit math of its own.

  **Three of the four are a constant colour and the fourth changes.** A wool room's marker is the
  wool's own colour and a destroyable's or a core's is the owning team's, because those goals belong
  to somebody for the whole match. A capture point belongs to nobody until it is taken, so its marker
  is laid in **white wool** and the map recolours it: the marker's box is the point's
  **owner display region**, which PGM paints flat in the holder's dye and restores from the world
  snapshot when the point goes neutral. Wool because `ColorUtils` recolours only a closed set of
  materials; the owner region rather than the progress one because the progress display is a pie swept
  about the centre of its own bounds, and a marker inside it would move that centre off the pad.
- **ST8 [author]** *Approach wall geometry*: the interface a wall bars is a **10–20 block lane
  mouth** (a wall across a 30-block face bars a room, not a lane), and the wall stands **about 15
  blocks in front of** the wool room's entrance — judged against the **nearest parallel** entry seam,
  since a wall on a side interface defends a flank and its entry distance means nothing. The
  full-span clause needs no check: the compiler builds every wall across its whole interface. A wall
  pair that includes the wool room itself is `PL13`'s refusal, not this lint's.
- **ST9 [author]** *Building cap*: the building a role piece raises is at most **20×20 blocks** —
  the footprint the shell stands on, which is what a player walks into, so past it the room is a
  field with a roof. The cap is on the rectangle the export actually stamps: the one the placement
  states, or the one `WX1` defaults from the region where it states none. The floor at the other end
  is the dressing pass's `DR-SIZE` (a placed building ≥ 5×5).
- **ST10 [author]** *Region cap*: a wool-room or spawn piece is at most **20×30 blocks**, in either
  orientation. The piece is the protection region *and* the ground the building stands on, so its
  long axis is the approach a room is entered along; past 30 it stops being a room's ground and
  becomes a field of immunity a team cannot be fought out of. The two caps are different numbers
  because they measure different things, which is what `ST9` could not say while one rectangle was
  both.

## Facing semantics [expert]

Marker `facing` is **absolute board directions** on the authored unit, fanned per orbit image: the four walls
— front = −z, back = +z, left = −x, right = +x — and the four corners between them, `front-left`,
`front-right`, `back-left`, `back-right`, which carry 45° yaws. It names a direction only. The wall a spawn's
door opens in is derived from where its piece abuts the board (`WX6`), so a player in a corner hall looks
between its two exits rather than at one of them.

## Amendments (post-freeze)

1. **CT8 added (2026-07-04, composer round 1).** Internal holes / rotation loops — author-stated
   during the composer build-out, then measured universal (12/12 seeds at closure level; sweep in
   `docs/generator/seed-stats.md`, "Internal-hole sweep"). New rule, no existing rule changed.
2. **CT8 function split by ring (2026-07-04, composer round 1).** Author: wool in the hole's
   ring ⇒ the two-approaches pattern, else rotation. Corpus-validated with two refinements: the
   WL1 two-sided rooms are a seam-mediated sibling (not the same device), and the all-zone ring
   is a fourth formation mechanism. The naive correlation "land-only-hole seeds = two-sided-wool
   seeds" was tested and REJECTED (1 of 4, relaxed reading only) — the ring test, not the
   land/closure distinction, carries the function. Author-confirmed: bridged approaches count
   (the base-seed `bar-w` holes are two-approach wools).
3. **BZ6–BZ9 added (2026-07-04, composer round 2).** Build-zone interface discipline from the
   author's review of the first generated mids + the curated
   teaching sketch `build-interface-dos-and-donts.plan.json`: mid never touches wool (BZ6), dock
   don't overlap with the plaza-encasement exception (BZ7), connector-extrusion readability (BZ8),
   zone fit (BZ9).
4. **Frontline/mid rules added (2026-07-05, composer round 3).** From the author's frontline/mid
   teaching sets (`tools/seeds/teaching/mirror-mid-examples.plan.json` + `rot-90-mid-example-*`):
   split-vs-wide frontline + flush dock (FR6),
   rot_180-only variable-length parallel bands (FR7), the frontline rotation hole (CT9), rot_90 mid
   archetypes (CT10), band-step grids not chains (MD6), band depth / no long-thin band (BZ10), L/Z
   hub↔frontline composition (HB4), and the CT8 "hole = enclosed buffer" refinement. **CT11 is a
   correction**, not just an add: rot_90 team islands may sit along/atop the axes — the G32-A
   "≥10-block inter-image clearance" applies to team sides, not to mid pieces at the crossing; it
   refines CT2 and is the unblock for the p5/t4-rot_90 self-collision (G35).
5. **MD6 column count (2026-07-05, composer round 4).** Author: the mid stone grid runs **two
   lateral columns as the norm, three as the hard maximum** (three occurs in exactly one authored
   example); never wider — "wide, not too wide."
6. **CT11 extended to order-2 centre islands (2026-07-06, composer round 5).** The axis-sitting licence
   is not rot_90-only: under rot_180/mirror a mid stone straddling the axis (near edge at u=0) fans into
   one central island (or a v-symmetric pair, the `ex-10` form). Abutting/coincident images at the axis
   are one island; only interior overlap stays a clearance breach. Shipped as the composer's centre
   crossing (G36), with the pair form biased shallow so two 10×10 squares are the common pair.
7. **ST5 added (2026-07-31).** The build region is marked in the exported world, from the author's
   teaching seed `build-region-examples.plan.json` — five zones stating the offset, the void-facing
   edge test, the terrain clearance and the corner turn. New rule, no existing rule changed; ST1's
   entrance line is unaffected and stays powered, which is what distinguishes the two on sight.
8. **ST1/ST2 corrected: the piece sizes the stamp (2026-08-01, G31).** Author decision: the room
   shell is the piece inset one block, never a fixed 8×8 — the footprint rules, the parity-driven
   square pad, and the wall-parity door widths live as `WX1–WX7` in
   `docs/world-export/structures.md`, which governs the stamped geometry. ST1's entrance line also
   gains the build-zone interface (an abutting build zone is an entrance like any land seam — WX6),
   which was previously unstated.
9. **ST1 corner-chest facing corrected (2026-08-13).** The wool-cage corner chests stamped a fixed
   facing regardless of the room they sat in, so some opened toward a wall rather than into the
   room; ST1 now states the door-axis rule that fixes it. No other rule's stamped geometry changes.
10. **ST6 added (2026-08-13).** The destroyable platform — new rule, no existing rule changed.
11. **ST7 added (2026-08-13).** The goal sky marker — new rule, no existing rule changed.
12. **EL5 amended, EL6 retired as a lint, EL3 reworded (2026-08-14).** The `cliffs` mark is
    deleted from the plan document, the validator and the seeds. It was read in exactly one
    place — the EL6 lint it silenced — and no compiler, composer or stamper ever read it, so the
    annotation could not change the map it described. A cliff is what the terrain does where two
    surfaces meet; the only interface a plan authors on purpose is a wall. EL6's qualification
    survives as a reading of the built surface, and its corpus
    measurements are kept (`world-scan/terrain-steepness.md`).
13. **Distance is the walk, not the line (2026-08-15).** Author's call, settling `B212`: every distance
    in these rules is traversal over the walkable surface. It changes no rule text — `WL9` and `WL10`
    already read "traversal distances" and "by surface traversal", and `WoolWoolDistance`'s docstring
    already states 4-connected rectilinear routing around voids — but it was nowhere stated for the
    family, so the preamble named the scale (blocks) and left the metric to be inferred, and it was
    inferred both ways. What it settles is which measure a *new* rule may be calibrated in. A straight
    line and a walk answer different questions about a board: the line is what a bow or an eye crosses,
    the walk is what a player carrying wool actually pays, and a separation rule is about the second.
    The consequence is that the corpus bands calibrated off `map.xml` region geometry — bucket 3's
    `B175`, `B179` and `B188`'s 164-map table — are in the wrong unit and must be re-measured, with the
    sweep committed this time rather than surviving as numbers in a backlog entry. `WL7`'s own
    46–143 band is unaffected: it was taken as traversal.

14. **The build ceiling is measured, and measured on the terrain (2026-08-15).** Author's call, closing
    `B104`'s cause. `G6` asks for **≥20 blocks of build clearance above the
    island surface**; what was never stated is *which* surface, and every implementation so far had answered
    with the plan's nominal `surface` — a flat number the terraforming abandons, which is how boards came out
    with a ceiling under their own terrain and a destroy goal stamped above it. The rule is now: the cap is
    **the highest terrain column the world actually builds, plus 20**, at the floor of `G6`'s band rather than
    in the middle of it, for `G6`'s own second reason — a generous cap over flat terrain is the sky-layer
    smell. **Terrain, not what stands on it**: a house, a tree, a wool cage and a stamped structure are all
    excluded, or a taller shell would raise the ceiling that permits a taller shell.

    Two things follow. A plan states no ceiling at all — `BoardGlobals` lost the field, because a plan-level
    number would be a second source for one value and the one that gets overwritten. And **a goal marker's
    floor is the cap plus 5**, one rule for every goal kind, replacing the per-kind reasoning about how tall a
    destroyable's pillar or a core's casing happens to be. `G6`'s own observer note — "~5 above the build cap"
    — is the same distance and is unchanged.

15. **GO1 added (2026-08-16).** The destroy-goal spawn ratio, banded. The measurement shipped first
    (`GoalDistances`, the fanned-closure walk, amendment 13's unit) and the author stated the band off it:
    **[3.0, 4.0]**, fitting the two boards built to feel right (3.0, 3.9). New rule, new family (`GO`),
    no existing rule changed. The band lives on the term (`GoalSpawnRatio.AuthoredBand`), not in the
    generated envelopes — it is a ruling, not a distribution.

16. **WL8's sanction contract written in (2026-08-16).** No behaviour change: `ClosureAnalysis.AnyHoleRingedBy`
    has keyed the `wool-ringed-hole` sanction on the wool room's id prefix all along, but the contract was
    discoverable only by tripping the hard term — a hand author renaming `south-rim` to `wool-south-rim`
    found it the expensive way. WL8's text now states it.

17. **The piece-interface set: SP8, SP9, ST8, ST9, BZ11, FR8, CT12 added (2026-08-16).** Seven author
    rulings from the generated-board reviews, all lint (never a block), all quantifying over one
    per-interface read (`PieceInterfaces` over `ContactGraph` + the board deriver) rather than seven
    private derivations. Calibrated against both populations before landing: the corpus seeds and
    teaching sketches stay quiet except for Δ2 spawn ledges (SP8, four seeds — each built form wants its
    ramp), one-cell wall standoffs on cell-5 miniatures (ST8), and the traced board's 30-long spawn
    ground (ST9/SP9); the generated fault boards each fire on their measured fault (the foreshore funnel
    at share 0.25, the 90×15 hall, the flush strait, the void doorstep). FR8's absolute minimum front
    width is deliberately **left open** — the author's call is that the board's scale decides it and the
    example boards were never sized honestly — so FR8 lands as the share rule beside the 15-block floor. No existing rule changed; G5 (hop gaps) and CT12 (the strait)
    measure different things and coexist.

18. **PC-C moved out of this file (2026-08-22).** No behaviour change: the corner lint fires on exactly the
    boards it fired on before. The rule had been stated inside another id's bullet, which is the id the parser
    reads such a line as, so `GET /api/rules?rule=PC-C` answered an empty list while the lint raised it and
    `LayoutEvaluator` rejected boards for it. It is `BoardRules.CornerContact`, and this file cites it — the
    author's ruling that a rule may not live only in a markdown file, applied to the one layout id a gate
    raises under its own name.

19. **The catalogue serves only what is raised (2026-08-22).** No rule changed and none was deleted for
    being unraised: `GET /api/rules` answers the layout rules a plan lint, an evaluator term or a
    producibility finding can name — 34 of the 92 here — and `RulesEndpointTests` holds that set to the
    source in both directions. `BZ1` and `PC-S` left the file, both having said only that they were
    superseded, and `EL6` lost the account of its retirement as a lint and keeps the cliff qualification.

20. **The walk is octile, and it is one walk (2026-08-23).** Author's call, settling `B246`. Amendment 13
    settled that a distance is a walk and left the walk itself to each caller, and fourteen of them had
    answered with a cardinal step count over whichever cell set was nearest to hand. The metric is
    `PgmStudio.Geom.Walk`: eight-connected octile — a straight step one block, a diagonal 1.41 — a climb of
    Δ charged the Δ−1 blocks a player places, a fall of three or less free, water at double, and three aims
    (travel, reach, comfort) a caller names rather than infers. Every distance band moved with it, because a
    diagonal is no longer paid for twice: the eight distance envelopes shrank by 0–26% over the 31 teaching
    maps, none by more than the 29.3% a pure-diagonal route can, and `seed-envelopes.md` carries the
    re-measured bands. No rule text changes and no rule's meaning changes — the bands are re-measured, not
    re-decided. The composer is untouched: its 72 fingerprint boards are byte-identical, because the metric
    is read after a board is composed and not inside the search. One band cannot be re-measured here and is
    marked instead: `WL7`'s stated 46–143 came off an eight-pair corpus sweep in the old unit, which
    amendment 13 called unaffected because it was already a traversal — true of the line-versus-walk
    question it was settling and not of this one. The evaluator reads the learned `wool-wool-distance`
    band rather than those numbers, so nothing judges a board by them; amendment 21 carries the mark, under
    the standing ruling that such a number is marked or replaced rather than re-swept.

21. **`GO2` and `GO3` added; `B175` and `B179`'s straight-line numbers retired (2026-08-23).** Author's call,
    closing `B212`. Two numbers had read as measured and were not: a 35-block minimum between a team's own
    destroy goals and a 95–110 target to the nearest enemy goal, both read straight-line off `map.xml` region
    centroids in the unit amendment 13 retired. They are replaced rather than re-derived, per the standing
    ruling that a corpus re-sweep buys precision this project does not need: **35–65** blocks between a team's
    own goals (`GO2`) and **85–150** between opposing ones (`GO3`), stated as walks in the octile unit and
    tagged `[expert]` — the author's numbers, held until a played board moves them. The two that cannot be
    replaced this way stay marked at their citation sites: `B188`'s 164-map table (`seed-stats.md`) and
    `WL7`'s eight-pair band.

22. **`WL11` added (2026-08-23).** Author's call, closing `B244`. `SP8` measures the seam ahead of a spawn
    door and complains at Δ≥2; nothing asked the same of a wool room, though the seam an attacker arrives
    across is met at the end of the run that decides the map. No existing rule changes: `WL11` is `SP8`'s
    reading applied to a room that has no facing, so every entry interface is the egress rather than the
    ones ahead of a door. The terrain half of `B244` — a Δ the terrain creates under two pieces that declare
    the same surface — is closed by construction rather than linted: a structural room the author has not
    corrected is seated on the ground outside its own doors, so the plan number can no longer leave a room
    in a pit. A Δ≥2 face between two ordinary pieces stays unlinted, being a design element as often as a
    fault.

23. **`ST6` amended: the plate's depth is stated, and its chest stands on the ground (2026-08-24).**
    Author's call. Two corrections in one rule. The depth was written as one course and has been three
    (`PlatformDepth`) since the rule was added, so the text is brought to the code rather than the other
    way round — three is what opens a space under the goal at all. And the chest that space was opened
    for is moved out of it onto the terrain: on `opus5-elderwold` the plate at `(-20, 90)` sits at y17,
    the chest sat at y18 with air at y19 and whole grass at y20 over it, walled in on all four sides —
    a supply a defender could neither see nor guess at. It now stands at the centre column's own surface
    beside the monument. The plate is unchanged; only what stands on it moved.

24. **`ST4`: the wall's chest face is derived, not authored (2026-08-24).** Author's call, closing
    `B185`. The face was a plan mark — `BoardWall.Side`, `"a"` or `"b"`, defaulting to the wall's own `a` —
    and it was never checked against anything, so it came out backwards without a complaint. Worse, the
    vocabulary was not what authors wrote: `opus5-hollowbank`'s plan states `"side": "wool-approach"`, a
    piece id rather than `"a"`/`"b"`, so the field matched neither branch and fell through to `a`. The author
    had chosen a side and had not. It is now the **approach** side — the piece further from the wool over the
    walk graph, the same side `topY` is measured from — because a wall is where a defence is built and both
    teams reach that line from the side the attack crosses. `BoardWall.Side` is deleted rather than kept as an
    override: nothing in the editor or the seeds ever set it, and a field that silently does nothing is the
    fault this closes. On `opus5-hollowbank` the wall at `(25,64)–(35,66)` moves its chest from z 65 facing
    +z, behind the bedrock from the lane, to z 64 facing −z, which is the way its wool room's own door at
    z 75 faces.

25. **The build ceiling clears the buildings, and never a made thing (2026-08-29).** Author's call,
    amending 14. That amendment settled *which surface* `G6`'s twenty blocks are measured over and answered
    "the terrain, not what stands on it", the reasoning being that a taller shell must not raise the ceiling
    that permits a taller shell. Two things have happened since. A board carries **houses** now, and a cap
    over the terrain alone sits at the roofline of a two-storey town: on `opus5-slipway` the terrain tops at
    y33 and the spawn hall's ridge at y48, so the terrain-only cap of 53 is five blocks over the building a
    player is standing next to. And a board carries **made things** — a ship, a balloon, a sculpture drawn
    out of layers — which are laid by the rasterizer and therefore read as terrain to a `SurfaceTop` measure:
    the same board's balloons crown at y97 and asked for a cap of 117, clamped to `BuildGenerator`'s 100.

    The rule is now: the cap is **twenty blocks over the highest block the map builds that a player meets** —
    the terrain, and the buildings standing on it. A **made thing is out**, because it is scenery the author
    hung in the air and a cap tracking it follows an altitude rather than a landform. An **objective is out**
    too, because a goal floats over the ground by design and a cap derived from one could never be beneath
    it, which would make `OB23` — the complaint that a goal stands out of a player's reach — unable to fire.
    Amendment 14's worry is answered by what is excluded rather than by measuring the terrain alone: a shell
    can raise the ceiling over itself, and that is the correct answer for a shell a player walks into.

    The measurement moves with the rule. It was read off `SurfaceTop` before a single stamp; it is now read
    after the dressing pass, over the columns provenance records as `Structure`, stepping over the courses a
    made thing occupies so a house under a balloon answers with its own ridge. `WorldBuilder` therefore
    collects the goal markers as they are decided and stamps them once the cap is known. On `opus5-slipway`
    the cap reads **68** and the markers y73, against 100 and y123 before.

26. **WL8's term retired, EL1 re-aimed (2026-08-31).** `wool-ringed-hole` decided a hard verdict on
    piece names — the same rectangles passed or failed on a rename — and refused nothing on any committed
    board; what it was reached for is `PL9`. WL8 stays as a description of approach routes and scores
    nothing. `EL1` now names the **seam** a player cannot walk up (Δ≥2) instead of a piece's surface delta
    from the global, which coincided with the odd palette only while that global was odd and inverted on the
    39 of 94 boards that state an even one. Measured over 105 plans: 304 seams on 44 boards, against the old
    reading's 145 pieces on 34.

27. **FR9 — the absolute frontline floor (2026-08-31).** `FR8` deliberately left the width in blocks
    open, on the reasoning that board scale decides it. It does not decide it downward: a crossing under
    fifteen blocks is a funnel on any board, and the share cannot report one because a narrow front on a
    narrow face reads a perfect 1.00. The number is the author's. `LintBoardEdges` already described it in
    its own comment before any code asked it.

28. **A core is chosen, not designed (2026-08-31).** The casing knobs — size 1..64 and shell 1..16, clamped
    independently — let an author state `size − 2·shell ≤ 0`, a solid block of obsidian nothing can leak, one
    keystroke away in the marker panel and refused a phase later at the compile gate. The author's ruling
    replaces them with presets, as a destroyable already had: the **lava's footprint** (2–5), its **height**
    in courses (2–5), and **capped or open**. The obsidian follows, so the contradiction is unrepresentable
    and `DC1`'s dominant 5×5×5 is what the default interior implies. One consequence is worth recording:
    the tallest core the offer builds is `MaxFloat + 7 − 1 = 18` against a ceiling standing 20 over the
    ground, so **`OB23` can no longer be reached by any goal the studio states**. The rule stays — the
    numbers it reads are the author's and may move — but nothing today can trip it.

31. **`FR6`'s width cap lifted on a destroy board, `BZ9` restated as the overhang (2026-09-02).**
    Author's call. A board played for cores or destroyables may carry a front as wide as the ground
    it docks — the original Weirbank crossed 60 blocks — and the 6–8 cells `FR6` stated was read by
    an agent as law and narrowed a board that was right. Nothing measured had complained: the plan
    tier scored that board 0. So the cap goes on those boards, `front line width` answers null there,
    and what carries the weight moves to `BZ9`, which now names the fault it always meant — a stretch
    of zone beyond the last ground it meets — and says outright that partial face coverage, a zone
    wider than one face docking the mirrored corners, and the untouched span between two docked ends
    are each right. `BoardValidator` raises it as a complaint; over the 76 authored boards it fires on
    10, between 4 and 40 blocks each.

## Correction protocol

Reply by rule id. **Frozen 2026-07-04 as the composer's v1 rule set.** Further corrections are
**amendments**: applied in place, logged under *Resolved* with their round, and the composer
re-validated against them.

**This file is the argument, not the served text.** The rules a finding can cite are constants in
`PgmStudio.Vocabulary.LayoutRules`, each stating one limit with its meaning and its fix, and `GET /api/rules`
serves those (`docs/refusals.md`). Where one id here argues for several limits, each limit the code checks is
its own constant: `CT4`'s one-team stones are `CT13`, `CT8`'s shared attack route `CT14`, `G8`'s ground off
every route `LN5`, `WL2`'s band and its touch `WL13` and `WL14`, `WL9`'s ratio `WL15`, `WL10`'s balance,
ratio, remoteness and floor `WL16` to `WL19`, `SP1`'s missing build region `SP11`, `ST8`'s standoff `ST11`,
and `MD7`'s length `MD8`. A rule that starts being raised gets a
constant there; an amendment here that changes what a raised rule checks changes that constant's text in the
same commit.

52. **`MD7` added (2026-09-24).** Author's call, off the judged donut boards: a crossing 16 blocks wide and 80
    long on a board 150 wide was the board's defect, and one 24 wide with its stones stacked along it was
    "a thin band" of the kind the rules teach against. The widths are the floors of the ranges the author
    gave for a front at each size, and the length is twice the width. A board is scored for it rather than
    redrawn: fixing the front in the composer changed too much at once and is parked (`G278`) (`G284`).
51. **A donut takes a wall across each leg, and its unit's spawn stands behind the hub at the donut's end
    (2026-09-23).** Author's call, off the judged walled boards: a donut is two ways round its hole and one
    wall at its entry leaves a defence nothing to hold; and a donut makes a unit lopsided, so the spawn moves
    to the back edge's end nearer it and the wool on the back takes the side the spawn left. An approach that
    encloses a hole is walled with a pair of seams that between them close every way from its entry to its
    room while neither does alone, the two legs first, each as far from the room as a seam qualifies. A leg's
    wall stands a cell off the entry bar, so the hole runs at least `ST8`'s standoff plus a cell along the hub
    edge — four cells on the four-block grid. A donut's flip now mirrors it along its mouth, which lets its
    ring hang either way along the hub edge; the two flips drew the same shape before (`G277`).
50. **A side spawn stands in line with the hub's hole, and a donut's hole is at least 12 blocks
    (2026-09-23).** Author's call, off the second judged sweep. A spawn seated behind the hub's hole stood
    nearer the back wool than the one across the hub; in line with the hole it walks about as far to either,
    so a lateral spawn's centre stands within a cell of the hole's centre, or of the edge's middle where the hub
    has none. A donut's own hole was sampled from one cell along the hub edge — four blocks, jumped rather than
    rounded — and now starts at `WL12`'s 12-block floor for a hole on both extents (`G276`).
49. **`WL12`: a goal's own ground is 12 blocks, the front stays 16 (2026-09-23).** Author's call, off the
    composed boards the rule flagged. A wool room 12 blocks from its own hub is "on the low end, but not
    terrible"; a wool room or spawn that close to the frontline, or to another goal, still wants 16. The other
    end of a crossing is read as frontline when that piece has a side facing the crossing's build band
    (`FR8`'s frontage). On 400 composed boards the rule's findings fall from 295 to 31: 27 donut approaches
    whose own hole is under 12, and 4 wool rooms 12 blocks from the front.
48. **The composer seats one defence wall per wool, and `PL17` reads the land past a wall's ends
    (2026-09-23).** Author's call, closing `TN22`. A wall stands across the attack's route into the approach,
    on a seam with no land one block beyond either end on either face, a lane mouth wide and `ST8`'s 10–20
    blocks in front of the room — or, on a two-legged approach whose room lies deeper than that, the
    nearest such seam the attack crosses, the entrance the defence holds. A straight lane is cut across to
    make the seam, and a back-room lane is built long enough to carry one. `PL17` compared only the two
    pieces a wall names, so a wall at a T with a hub running past both ends passed; it now asks whether
    **any** land continues past either end and names the piece that holds it.
47. **A composed unit always carries a frontline, its side spawn sits back and faces the hub, and its hub
    hole is at least 12 blocks (2026-09-23).** Author's call, off a judged sweep of composed boards. Every
    board judged fine had a frontline and every one without was flagged for a middle too wide, so the
    no-frontline draw is gone. A spawn on a lateral hub edge is seated level with the hub's middle or behind
    it, and faces into the hub from whichever side it docks — the placement the author gave a clamp board's
    spawn. A ring's hole, and the ring inside a P, double-hole or G, keeps `WL12`'s 12-block floor for a
    plain hole: a narrower one is jumped rather than rounded.
46. **`WL10` gains a composed floor (2026-09-23).** Author's call. The author's recurring reason for
    moving a wool was that it sat too close to the frontline; the floor is the line between the wools so
    judged and those called fine, 59 blocks by the walk to the build band on the evaluator's own read.
45. **`SP10` added (2026-09-23).** Author's call. A spawn too close to the frontline "simply isn't
    wanted"; 55 blocks by the walk sits between the spawns judged too close (43 or less) and those
    accepted (58 or more). Both floors bind the composer only: `EvaluationProfile.Composer` gates on them
    and `EvaluationProfile.Default`, which the editor lint runs, leaves them off.
44. **A band never calls the ideal a fault (2026-09-22).** Author's call, settling a complaint on
    `opus5c-emberhowe`. `WL9`'s `wool spawn ratio` and `WL10`'s `wool crossing ratio` are both max ÷ min, so
    they cannot read below 1 and 1 is two wools the same walk apart — the balance each rule asks for. Their
    learned lower edges (1.031 and its sibling) are artifacts of where the closest teaching seed happened to
    land, and a board mirrored down its own team's middle measures exactly 1 and was scored a violation for
    it. **A 100% double-symmetric map — across the middle and across the middle of one team — is ordinary
    practice**, so the floor is wrong rather than the board.

    `SoftTerm.Ideal` states the value a metric is perfect at, and the band's lower edge comes down to it
    where one is stated and sits below the band; null on every other term, whose band is a distribution with
    a fault at each end. The upper halves are untouched — imbalance is still what both rules catch.

29. **`ST1`: a wool room lays no bedrock (2026-08-31).** Author's call. The footprint fill from `y=0` existed
    to stop a room being tunnelled into from below, which the room region's `enter` filter already denies at
    every depth — so the fill bought nothing and stood where the author drew ground, the general case being
    `WX11`'s complaint about a structure meeting the world with a face of bedrock. The whole directive goes:
    `StructureIntent.RoomFloors` and its stamping pass with it. What a room still levels on is its own
    footprint, filled **up** to the floor course in **stone** so the painter finishes it like the ground
    around it (`TP6` rewrites only stone); nothing is filled downward. No other rule changes — `ST2`'s spawn
    piece never laid a floor, and `ST4`'s wall keeps its bedrock, which is a barrier rather than a plinth.

40. **The hub's compound is chosen before its neighbours are sized (2026-09-18).** Author's call. A neighbour
    docks onto the **runs** a hub offers, and the allocator sized every one of them against the hub's
    *bounding box* — two different numbers on a bay-fronted compound, and `model.md` §5.4 already described the
    form as decided first. Measured over 480 boards, 104 have a front edge whose longest run is shorter than
    that box edge (median shortfall 32 blocks, max 96), and it is two forms entirely: `G` at **100%** and
    the spine forms `L` and `U` at **85%**, against `Donut`, `P`, `DoubleHole` and `I` at none.

    `Allocate` now picks the form, its walls and its arms, emits the compound, reads its front runs, and sizes
    the requests against those. Emitting is a pure function of those three, so the three readers of the compound
    — the sizing, the seating, the filler — see the same one with no draw between them. The fallback ladder
    is untouched: it demotes toward the solid rectangle, which offers strictly more free surface than any
    holed compound, so a request sized against a `G`'s runs fits the rectangle that replaces it.

    What the sizing does with the runs is floor the **frontline's face** at the width that closes a bay — a
    lane onto the shoulder each side of it — since under that no seat closes it however the face is slid.
    Bay-fronted hubs sealed by their frontline: **100%**, from 75%. Rounding that floor up to an even width
    is part of it, because `FR6`'s parity law rounds an odd face down a cell and took two boards back under
    it. Composition yield and the reproduction gate are unchanged, and every fingerprint moves because the
    form's draws now precede the requests'.

39. **The frontline's seat is bounded, and a bay-fronted hub prefers the seat that closes it (2026-09-18).**
    Author's call, off a board whose G hub had its frontline hanging 56 blocks past the hub's flank.
    `G123`'s contact-patch dock admits a face narrower than the hub's edge or wider than it, and
    `UnitTuning.FaceOverhangMaxCells` states the allowance as **two cells across both ends together** — but
    only the sampled *width* read it. The **seat** ranged over every position keeping one lane of contact, a
    shifted face sampled uniformly among them, and the far positions outnumber the near: measured over 428
    boards carrying a frontline, **14% overhung the hub by more than a cell**, with a p99 of 60 blocks and a
    worst of 88. The seat now reads the same allowance, which takes it to **1%** and a worst of 8 — the
    budget itself — with `G`, `P`, `DoubleHole` and `Rectangle` hubs at none.

    And a hub whose compound leaves a **bay** in its own front edge is meant to have it **closed** by the
    frontline, which turns the bay into the declared hole `CT8` calls the rotation device. Where any legal
    seat spans the bay, those are now the seats the sample is taken over: 59% of bay-fronted hubs were
    sealed, then 69% with the seat bounded and **75%** with the preference. Amendment 40 takes the rest.

38. **A row has a grain, and a fine one keys to the front's own legs (2026-09-18).** Author's call. `MD6`
    asks for a **grid** of stepping stones and the composer built one column of it, centred on the band, so a
    front with two legs sent both at a single island between them. A crossing now also draws a **fine** row:
    its stone is one **corridor** deep rather than the band's own figure, which both shortens the crossing and
    makes each stone small enough that several stand in one row — the author's checkpoints, against one large
    meeting ground. Where the unit's front row presents more than one face, a fine row **keys** to them, one
    stone centred on each, so a team steps straight forward off ground it already holds.

    Two constraints came out of the geometry rather than the taste. Keying wants `MD4`'s double rank under a
    laterally flipping image: a stone keyed to one of the unit's own faces has its image where the enemy's
    face is, and on a row astride the axis those overlap, which is an interior clash and not `CT11`'s
    abutment. And a stone spans its whole face only where the mid's share can pay for it — measured, a row
    spanning two 40-block legs costs 128 cells against a share of 109 — so it is capped and centred on its
    face instead, since keying is about where a stone stands and not how far it reaches.

    The realised rate is the front's, not the draw's: a front presents **one face on about two boards in
    three**, so the fine grain lands on roughly half of milli and centi boards and a row that truly keys to
    the legs on one or two in twenty-four. Keying to the **hub's** legs where the front has none is the open
    half (`G273`).

37. **The crossing takes a second form: two ranks facing each other (2026-09-18).** Author's call. `MD4`'s
    row was the only middle the composer could build, and one rank astride the axis is one shared island
    however much of its share it leaves unspent. A board may now draw a **double rank** instead: the row
    stands one hop clear of the axis, so no stone is its own image and the fan supplies a whole second rank
    facing it — a stone each rather than a stone shared, with a **centre void of two hops** between them and
    the ordinary hop to each front. The crossing is then half again as deep, which is the shape the corpus
    keeps (a build area's width over its depth is 0.69 at the median over 241 CTW maps, and a double-rank
    band comes out 0.67–0.83 against the single rank's 0.67–1.5). It is also the first thing the composer
    builds that answers `MD6`'s own word: stepping stones sit in a **grid**, and one lateral row is a grid
    one rank deep. The lateral count stays `MD6`'s — two the norm, three the maximum.

    The pair is offered only where the crossing's share can pay for it — each rank is fanned, so a pair
    spends twice one rank's land, and the narrowest stone `MD5`'s aspect rule admits is as wide as it is
    deep. That is milli and centi and not nano or micro. Where it is drawn it spends **95–99%** of the mid's
    allowance against the single rank's 33–85%, which is the same land buying more ground in the middle
    rather than a larger share. Drawn at `MidCarver.DoubleRankChance`, after the split draw and only where
    the split was not taken, so a board that cannot carry a pair keeps its sequence.

36. **The ladder stops at centi (2026-09-18).** Author's call. The server these boards are built for fields
    at most 32 players a side, so the **hecto** band is a size nobody plays and the composer no longer builds
    it: `G8`'s ladder is nano · micro · milli · centi, centi's range is open at the top, and a request for a
    bigger side is clamped to it rather than refused. Its land row was the one extended from three witnesses
    rather than measured, and its corridor of 22 blocks and 32-block mid stone went with it. The corpus
    measurement that produced all five rows is unchanged and stays in
    `docs/world-scan/map-size-ladder.md` — what changed is which of its rows the composer reads. It also
    takes the worst of the crossing's geometry off the board: the hole a player walks round ran over 40
    blocks on 32% of hecto boards against 37% at centi and none at all below (`G272`).

35. **The crossing is funded and carries stones (2026-09-17).** Author's call. `MD1`, `MD4`, `MD5` and `MD6`
    described a mid nothing built: `MidResult.Stones` was always empty and the band was a fixed 20-block void.
    `G8`'s budget now splits — a tenth off each team unit funds the crossing, so the mid's own allowance is a
    fifth of one team's land and a board's total is unchanged. A band carrying a stone opens one **hop** either
    side of it (12 blocks, `G5`'s near end); a band carrying none opens **30** blocks front to front, because an
    empty crossing is walked in one go rather than in hops. A stone stands **astride the axis**, symmetric about
    it, so `CT11`'s abutment makes it and its own image one shared island rather than a stone each; its depth is
    16 · 24 · 24 · 24 blocks up the bands, laid on the grid as an even number of cells. The row is the
    widest count the frontline hull affords with every stone wider than it is deep, capped at three per `MD6` —
    one at nano and micro, one or two at milli, up to three at centi — each clear of its neighbours by a hop and
    of the band's ends by a cell. A split band carries none (its bay is the island) and a hull too narrow for
    one at that aspect carries none.

30. **`ST9` split, `ST10` added (2026-09-01).** Author's call, closing `B178`. `ST9` had capped the *piece*
    at 20×20 as a workaround: the stamped building was sized by its piece, so one rectangle carried the
    protection region and the building alike and one number had to serve both. The intent now states them
    apart — `Protection` is the region and `Footprint` is the building — so each takes the author's own
    number: `ST9` caps the footprint at **20×20**, and the new `ST10` caps the region at **20×30**, in
    either orientation. Both stay lint, as amendment 17 made the piece-interface set. The traced board's
    30-long spawn ground, which amendment 17 lists as a standing `ST9`/`SP9` complaint, is a region rather
    than a building and is quiet under `ST10`.

31. **`ST3`: one cube, bounded by the piece it rides (2026-09-01).** Author's call, closing `B177`. Two paths
    stamped a cube from one marker and disagreed about both its size and its bounds: the spawn-room path
    resolved a `WX8` span-3 cube against the piece, while a marker on any other piece stamped a 4×4×4 cube
    centred on its anchor with **no bounds test of any kind** — a `lane` piece at `x[-24,-8)` with a marker at
    its corner wrote iron at `x[-26,-22)`, two columns into the void, and nothing said so. `ST3` now names
    `WX8`'s span for both and both resolve through `RoomFrames.PlaceIron`, so a cube that will not fit its
    piece resolves unplaceable and the export stamps nothing. `ST2` follows: it tests the cube rather than the
    marker block, and fires on a board with no spawn piece at all, where every cube is one a team mines once.

34. **`G8` rebased on the size bands, `G2` and `G3` remeasured (2026-09-16).** Author's call. `G8`'s
    anchors were calibrated against the twelve authored seed plans, and every traced plan carries
    `maxPlayers: 12` whatever its real map's team size, so the ladder's slope could not have been read
    off them. Scanning all 359 readable CTW maps in `CommunityMaps` and `PublicMaps` measures land per
    team at about 250 blocks² a player at **every** size where the anchors ran 65 to 185, and per band
    rather than per count, because a map is built for a range. `G2` gains the same treatment: the corridor
    is the band's width in blocks, measured as the local thickness of a real map's ground, which is what
    lets the grid scale move without moving the map. `G3`'s board bands are remeasured on the same 359.
    The measurement is `docs/world-scan/map-size-ladder.md`; the composer now spends the budget
    (`G265`, `G266`, `G267`).

33. **`WL12` added (2026-09-16).** Author's call. A bay between a spawn and a wool room on a built board
    measured **six blocks** across, which a player clears from a one-block rise; the composer's own floor is
    two cells, so it is eight blocks at cell 4 and ten at cell 5. Nothing measured how narrow a
    negative space was: the deriver's void walk reports **enclosed** voids only and classes them by ownership
    with no width, `IslandGaps` measures between islands rather than within one, and the
    notch/bay/hole classification lived in the shape emitter and never saw an authored plan. The
    classification is now `PgmStudio.Pgm.Shapes.NegativeSpaceKinds`, the reader carries a
    `NarrowestCrossing`, and `BoardStructure.Spaces` runs it over the board's own terrain. Composed boards
    trip the new rule at ten blocks, which is what `G264` is for; the rule is lint, so composition is
    unaffected.

32. **`ST7`: a capture point's marker is the one that changes colour (2026-09-12).** Author's call. A hill
    carried no marker at all, on the reading that a marker names the team a goal belongs to and a point
    belongs to nobody. The reverse is the useful case: a point's marker is laid white and scoped by the
    point's `owner-display-region`, so it is the board's one signal of who holds what, readable from a spawn.
    The corpus builds the same thing by hand — 62 of the 189 KotH points with both regions resolvable put
    their owner display **entirely above** the capture volume, a median 7 blocks over it and up to 26, and
    `koth/industrial`'s `north-signal` is a 12×6×9 slab at `y 35–40` over a capture volume at `y 5–9`, 578
    white stained clay and 16 white wool, every block of it colour-affected. No other marker changes: a wool
    room's stays the wool's colour and a destroyable's or a core's stays its team's.

43. **`ST4`: the wall's height is the ground's, not the plan's (2026-09-21).** Reported by the author off
    `opus5c-emberhowe`, where the wall was **under the terrain it was meant to bar**. `BoardCompiler` set
    `topY` from `approach.Surface` — the number the *piece* was drawn at — and the stamper laid bedrock to
    it, so terrain that lifted the seam left the barrier buried while its own defence chest stood correctly
    on the ground above, because the chest reads the solved surface and the wall did not. On that board the
    bedrock stopped at y11 under ground at y12–13. `SiteReadings.Wall` now takes the solved surface
    the way every other stamper in `StampStructures` already did, and `topY` is kept as the plan tier's
    answer — what the plan preview draws, and the fallback where the surface has nothing to say about a
    column.

    The top is the **highest** ground over the run rather than the average, and the reason is measurable:
    Emberhowe's west wall crosses ground rising 11 → 14 over sixteen blocks, so an average of 12.4 would
    have left the last three blocks of it buried again. The highest is the only level that is both straight
    and never under the terrain. What that costs is height at the low end, which is what the new complaint
    is for: the same wall now stands **six** courses proud there, and the author's cap is four.

    `RoomFrames.WallCourses` and `WallCoursesMax` carry the two numbers, in `Intent` rather than beside
    either user, because the compiler and the stamper both measure from the first and a second `const`
    aliasing one that exists is two rules. `ST4` joins `RuleCatalog.Raised`, since it is now cited.

42. **The build ceiling is the terrain's average, and nothing standing on it counts (2026-09-20).**
    Author's call, amending 25. That amendment raised the cap for the buildings, so a two-storey spawn hall
    lifted the sky over the whole board; the cap then tracked whatever the tallest thing an author placed
    happened to be. `G6` asks for twenty blocks of clearance over the island surface and warns in the same
    breath that a generous cap is the sky-layer smell, and a cap pinned to one roof — or to one peak — is how
    a board gets one.

    The rule is now: the cap is **twenty blocks over the mean top of the built terrain columns**. The measure
    is the ground the match is played on, taken whole; nothing resting on it is in it — not a house, not a
    tree, not a spawn hall or a wool cage, not a made thing, not an objective. A goal is still out for
    amendment 25's reason: a cap derived from one could never be beneath it and `OB23` could never fire.

    The measurement moves with the rule and moves earlier. It is `BuildCeiling.Surface` over
    `BuiltTerrain.Ground`, read in `WorldBuilder` as soon as the terrain is laid rather than after the
    dressing pass, because no building is in the answer any more; the goal markers still collect and stamp
    once, since where a marker stands waits on the goal under it. On `opus5-mirkholt` the cap reads **35**
    and the markers y40, against 51 and y56 before — the wood's floor averages 15 and its brow tops at 31.

41. **`ST1`/`WX6`: a narrow seam is an entry (2026-09-19).** Wording correction, no change to what the rules
    require. Both read "land seam", which names a `ContactKind` as well as a class of interface, and
    `ContactGraph` had already settled which it meant: `IsLandInterface` answers `Land` **or** `Narrow`, and
    the `WoolRoom` flag a segment carries is raised through that predicate. Two sites in `BoardCompiler` — the
    entrance-redstone loop and `WoolEntrySegments` — re-derived the test inline as `Kind: ContactKind.Land`
    and so read a flag they then disagreed with. A room whose only way in is under the ten-block corridor
    minimum consequently stamped no entrance line and, because `WoolEntrySegments` is what the exporter cuts
    cage doors from, no door either; `opus5-hushwater`'s `wool-a-room` is such a room, joined to `wool-a-t1`
    by an 8-block flush seam and to `wool-a-apron` by a 12-block one, and it carried one line where the
    board's other room carried two. Both rules now say full-width or narrower, both sites call the predicate,
    and the composer's gate reads `BoardValidator` through the same path, so three of 120 recorded boards move
    verdict and `ComposerVersion` is `body-first-2` (`WE128`).

53. **A refused split carries a stone (2026-09-25).** Amendment 35's "a split band carries none" read the
    request rather than the grant: `MidCarver.TryCarve` laid no row whenever the crossing asked to split, and
    `SplitRun` grants the split only where the face coincides with its own image as two legs round the axis.
    A refused split is one band across the whole hull of the faces, opened at the stoneless 30 blocks, so it
    spent the widest crossing on the board and put nothing in it — `p8 rot_180 seed 2` at nano, a 6-cell hull,
    `mid 0/28`. A realised split still carries none; a refused one carries the single rank astride the axis at
    the depth that gap leaves a hop either side of (`RefusedSplitDeepCells`, two cells on every grid the
    composer uses). Fifteen of the 120 recorded boards move, all `rot_180`, and `ComposerVersion` is
    `walled-4` (`G271`).

54. **`WL2`'s lane clause is hard: a wool room shares no edge with its own spawn (2026-09-25).** Author's
    call. Only the distance half of `WL2` was measured, and it measures the walk from spawn point to wool
    block, so a row of room, spawn and room with their edges touching — eight blocks apart in the built world,
    33 by the walk — cleared it. The clause is read at exactly one place: a `wool-room` piece and a `spawn`
    piece of the same team sharing a land seam, full-width or narrow. A corner touch shares no edge, and no
    cell-distance clause is added. The term is `wool-room-spawn-seam`; every composed wool unit is a room
    behind its own lane, so no composed board moves and `ComposerVersion` stands (`G263`).

55. **The water-lane lint is `BZ12` (2026-10-04).** Author's call: a water lane is a build zone that opens
    later, so its one lint belongs to the build-zone family. `BoardValidator` raised it as `WL1`, which is the
    wool room's placement rule, so the rule page explained a different rule. Nothing it checks changed; `WL1`
    is no longer raised by anything and leaves the served catalogue.

56. **`BZ5` is a rule again: a build zone never touches a spawn (2026-10-04).** Author's call. The text said
    the prohibition was retired while `BoardValidator` kept raising it, so a reader looking the finding up was
    told it was not a rule. The check is unchanged; the text now states what it checks.
57. **`WL12` is three rules: `WL12`, `WL20` and `LN6` (2026-10-05).** Author's call. One id stated two of
    the three floors it checked and could not state them in one text. `WL12` keeps the 16-block gap toward
    the front or another goal, `WL20` takes the 12-block gap toward a goal's own ground, and `LN6` the
    12-block floor of a hole touching no goal. Each check is unchanged.
58. **`ST4`: a wall is a line of pure bedrock, and its chest a marker beside it (2026-10-16).** Author's call. A
    wall stored as an axis-aligned box over a seam could run no other way, so it is a line between two block
    corners, two blocks thick at any angle; its cobweb course is gone and it is bedrock to its top. Its chests
    left the wall's face for markers of their own, one block out from that face, so a chest is placed, moved
    and turned like any other piece. The height rule and the four-course cap are unchanged.
59. **`WL21` added: a wool room's door opens onto ground, and a room states its doors (2026-10-17).** Author's
    call. A house is entered one or two ways; a room with an entrance on every wall is the rare one standing on
    an island ringed by build zone. So a wool room stating no door takes one, on the side of its region the
    most ground meets, the side facing the middle on a tie, and an author places the rest. A door whose
    doorstep is void is a complaint. On a sketched board `WL11` asks the step only at the sides a door opens
    through.
60. **`ST4`: a wall bends at its corners (2026-10-26).** Author's call. A wall runs through two or more block
    corners, laid two blocks thick along every leg with the blocks round each bend filled, so one wall can follow
    a shore or turn round a corner of a lane. Its height rule and the four-course cap are unchanged, and the seam
    rules (`PL17`, `ST8`, `ST11`) ask a bent wall as the line between its ends, which is the approach it bars.
61. **Build zones and goals over the void are criteria (2026-12-23).** Author's rulings on five sheets of pictures.
    `WL12` takes 14 blocks instead of 16, whatever land up to 10 blocks deep lies before the gap, and reads the side
    of the room the nearest enemy spawn lies on. `WL20` keeps 12 on the other sides. `SP9` measures from the door of
    the built house, 8 blocks straight ahead. `BZ9` allows no block past the land. `front is crossed` asks that ground
    or zones span 60 percent of the facing coasts, first crossed row to last, and replaces `zoneClosesFront`,
    `crossingHasZone` and `SP11`. `BZ11` is gone: two zones forming one rectangle are one zone. `OB17` and `OB38` are
    gone: `EZ3` refuses a goal nobody can break, and three complaints hold a goal over the void to the land beside it.
62. **One floor for the wool's walk to the crossing (2026-12-24).** `wool from crossing` (22 to 147 blocks) and
    `wool off crossing` (at least 59) measured the same walk to two floors. The floor is 59 on every board, the
    number judged in amendment 46, and `WL10`'s 22 to 147 is gone: `farthest wool from crossing` already holds every
    wool under 130, and its own floor of 25 is gone with it, since no wool under 59 passes the other.
