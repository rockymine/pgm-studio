# Layout evaluator — derive structure, judge by property (direction doc)

> **Terminology + model:** `docs/generator/model.md` is canonical. This doc owns the
> detailed deriver-measurable and evaluator-metric catalogue; the pipeline, the two derivers, roles,
> and the score model are defined there.

Direction doc for the `G`-series composer track. It reframes layout generation around an **evaluator**
(a critic that scores a `plan.json`) instead of a generate-and-test sampler, and pins the model that
makes the evaluator authorable: **author intent · derive structure · judge by property.** It sits
above `docs/generator/rules-history.md` (the frozen rule content the evaluator scores against),
`docs/generator/model.md` (the canonical model), and `docs/generator/seed-stats.md` (the measured
envelopes the soft terms use). It follows `model.md`'s role model (§3): structural roles are
*derived*, not authored — and derived cautiously (§5): the evaluator keys off **measurable** quantities,
not named roles the author is not ready to pin.

Tags: **[decided]** settled, **[open]** an author call is pending, **[later]** deliberately deferred.

## 1. Why an evaluator — the diagnosis

The composer today is **generate-and-test**: sample structural params in a fixed draw order → local
repair (the grower's shrink/inflate) → reject-and-resample on a hard-invariant failure → an acceptance
gate on the assembled plan. It got us the twelve-seed fidelity and the corpus reading, and for *local*
properties (a lane width, a marker inset) it is fine. But every open failure mode shares one signature —
they are **global, relational** properties a local, sequential generator cannot guarantee and rejection
sampling cannot efficiently repair:

- **G39** (band ↔ frontline must interlock) — a relation between two pieces' edges.
- **G40** (enclosed dead-space ≤ ~10×10) — a property of a *region bounded by several pieces*.
- **G42** (spawn docks, never submerges) — a property of a piece relative to the whole merged mass.
- **G44** (spend surplus structurally, not as length) — not a constraint at all; an **objective**.
- **G45 / G37** (multi-access, no lone dead-end) — a property of the *route graph* (a loop), not a piece.

**Is it "rules not hard enough"?** Partly, and the distinction is load-bearing. G39 genuinely *is* a
too-soft rule (the band may land flush on one edge; the examples never do) — tighten it, no model change.
But G40/G42/G44 are **not** soft rules: they are missing objectives and missing global constraints, and
hardening a *local* rule cannot produce them. Worse, adding them as reject-conditions makes it worse —
every hard constraint bolted onto a fixed sampling distribution drops the acceptance rate and shrinks the
feasible region to a sliver the draw order rarely hits (this is the p5 infeasibility, the hole-hunt, the
draw-order coupling). The tell: **the rules are written as an acceptance oracle — a checker — but a
generator cannot invert a checker.** `rules-history.md` says beautifully what a *good result* looks like;
the sampler reaches results by local moves and then checks. When the property is global, "check-and-reject"
and "construct-and-hope" both fail. The rules are not too soft; they are in the wrong *form*.

**The inversion.** Move *all* the rules out of the generator and into one **evaluator**: a pure function
`plan → (score, [violations])`. The generator becomes dumb and swappable; the evaluator is the durable
asset. Hard rules become large penalties; "feel" becomes distance from an authored-set envelope; the
objective (spend structurally, not length) becomes a term with a place to live. This subsumes **G43**
(composer ↔ example-set conformance metrics): G43 *is* the evaluator's soft half.

We can *recognize* bad layouts far more reliably than we can *enumerate* good ones. That asymmetry is the
whole reason to build a discriminator (critic) rather than a complete generative grammar: the critic is
**additive and never has to be complete** — you keep adding terms as you find failures, and a new term
never tanks an acceptance rate. No reinforcement learning: the evaluator is a hand-written, inspectable,
deterministic cost function, tuned against a labeled set.

## 2. The architecture — three layers

| Layer | What it is | Where it lives |
| --- | --- | --- |
| **Author intent** | the irreducible input a machine cannot recover | `plan.json` (frozen format) |
| **Derive structure** | the structural roles + topology, computed | the *deriver* (in-memory, never serialized) |
| **Judge by property** | metrics vs rules + authored envelopes | the *evaluator* (score + violations) |

Everything the earlier design wanted to *author* (frontline, hub, lane, mid) moves to **derive**;
everything the rules want to *check* moves to **judge**. `plan.json` stays exactly as the author-intent
layer. The confusion — "am I sure whether this is a frontline or a hub?" — is the signal: the things you
are unsure how to label are exactly the things you should not be labeling; they are derived.

## 3. The substrate — `plan.json` unchanged, read as tiles

`plan.json` is **frozen [decided]**. It already *is* the author-intent layer:

- **Geometry on the 5-block cell grid** (`pieces[].rect` in cells) — every piece is a union of 5×5-block
  tiles by construction.
- **Height** (`pieces[].surface` + `globals.surface`) — full block resolution, per piece.
- **Intent markers** (`placements.wools` / `spawns`) — the objective + spawn anchors.
- **Deliberate voids** (`zones[].holes` + `buffer` pieces) — on-purpose emptiness.
- **Override channel** (`walls`) — an authored refinement over what the deriver would guess.

The evaluator is a **new read-only consumer**: `plan.json → rasterize to 5×5-cell tiles → derive roles →
measure → score`. The tile field and every derived role are computed views, never written back.

### Resolution [decided]

- **Atom = the 5×5-block cell** — the grid `plan.json` already uses. Existing seeds are *already*
  tile-layouts at this resolution; adopting it is a reinterpretation, **not a migration**. A coarser 10×10
  atom would distort odd-sized authored pieces (a 2×3-cell room, a 3-wide turn) and corrupt the exact
  labeled ground truth the evaluator depends on — rejected.
- **The "10×10 piece" survives as a derived region + a soft preference**, not a grid law. Fine grid (5×5)
  = storage; region lens (~10×10, a lane ≈ 2 tiles wide, a room ≈ 2×2) = how the *rules* think. The
  regularity is a cost-function bias, never a constraint that rejects a deliberately irregular piece.
- **Authoring is by shape, not by tile.** The author drags a rectangle; the tool fills the cells under it.
  Granularity is an internal detail the deriver/evaluator/search do not feel (they work on *regions*).

### Height is orthogonal [decided]

Footprint quantization does not touch height. Height is a **per-tile attribute** at full block resolution.
A frontline **tower** is a tile on the frontline edge with a tall surface; a **raised wool** is a room tile above its
approach; a **stepped approach** is a monotone run of surfaces. "Purposeful, not random" is an *evaluator*
concern (§6) — height that correlates with a derived role is purposeful; height that does not is what
"random" means. The heights already annotated in the seeds are **training data for the height envelopes**,
not a liability the tile model must swallow.

## 4. Authored vs derived

**Authored** (irreducible intent, or a topological fact only the author knows the *purpose* of):

- filled-vs-empty geometry (the piece rects);
- `wool-room` / `spawn` regions + their objective markers;
- deliberate voids — `zones[].holes` and `buffer` pieces (the author asserting "I meant this void");
- per-tile surface (height);
- overrides — `walls`, and (§5) any manual role correction.

**Derived** (computed, never authored) — split into locked *measurables* and provisional *labels* (§5):

- measurables — islands + their anchor role, marker branches (lane runs), junctions + per-objective
  approach count, axis position, build-interface counts, void topology (hole vs spacing, declared vs not);
- labels (provisional, over the measurables) — frontline (an *edge attribute*), the residual (unnamed),
  middle islands / stepping stones;
- height-roles — tower / raised-room / climb (§6).

**Roles stay minimal [decided].** `plan.json` roles are: anonymous `piece`; the intent-bearing
`wool-room` / `spawn`; the annotation `buffer`. The retired role names `lane` / `hub` / `mid` /
`frontline` / `connector` **must not come back** — they are derived, so they must not live in the file. A
minimal role set is the correct expression of "derive structure," not a gap.

`connector` was a second annotation role, a template-composition mark for a reusable *fragment* with a
dangling edge that had nothing to derive its plug-point from. It is retired: a composed layout attaches
by box intersection, so the attachment point is derivable everywhere and the mark had nothing left to
say.

## 5. The deriver — structure from markers + geometry

The deriver computes structure from the tile field + the markers ("peel the marker branches; the rest is
the residual"). Its output is **two tiers, and the split is the point:** a small set of **measurables** is
locked (pure topology/position — the evaluator keys off these), and a set of **labels** are provisional
names laid over the measurables for readability. The author can pin some structure crisply and rightly
refuses to pin the rest, so the model leans on what is measurable and treats the names as soft.

### 5.1 Locked measurables (pure functions, no naming judgement)

1. **Island** — a land-connected component (flood fill). Connectivity, **not** shortest-path — a
   land-connected back piece *is* island; a piece across a void with its own marker is a *separate* island
   (the WL4/SP6 isolated wool/spawn). (Route/spine is a different derived thing, for traffic — don't
   conflate.)
2. **Island anchor role** — by the intent it carries: **team** (holds a spawn), **objective** (holds a wool
   but no spawn — the isolated-wool island), **neutral** (anchorless, intersects a build region),
   **decorative** (anchorless, outside any build region — excluded from scoring). Read from the **authored
   `spawn` / `wool-room` piece roles** (the strongest signal — the author explicitly marked the region) *and*
   the spawn/wool markers, so a room piece is recognised even before its marker.
3. **Marker branch (lane)** — the approach a marker owns. For a **wool** this is the **wool-lane stack**
   (§5.1 6c / §5.3): the terrain stacked from the room's redstone interface out to void / build / a T. Spawns
   do **not** stack an objective lane (their approach currently falls into residual — a **[later]** carve-out).
   The readable name is a "lane"; the tile set is the measurable.
4. **Junction + approach count** — a cell where ≥2 marker branches coincide (share an origin area). Its
   value is a **count, not a name**: the number of distinct branches meeting on the way to an objective is
   that objective's **approach count** — the multi-access measure the evaluator wants (WL8 / G45). *(You
   were clear on "junction = where lanes coincide" while wary of locking the term — so it lives here as a
   measured count, not a role.)*
5. **Axis position** — each piece's distance to / straddle of the symmetry axis, from cell coordinates.
6. **Build interfaces** — per island/piece, the count and total width of edges touching a build region.
6a. **Intra-team bridge** — a build region that lies on a team's own internal spawn↔wool route. Two forms:
   the **direct** bridge (a region joining a team's spawn-holding and wool-holding island); and the **chain**
   spawn ↔ *stepping stone* ↔ wool, where the intervening island is **CAPTIVE** to the team — every build
   region touching it stays single-team, so no enemy can reach it. A neutral island that any *second* team can
   also reach (a contested middle island / tower) is **not** captive, so a region bridging out to it stays a
   frontline. Formally: build the graph of a team's islands joined by single-team regions, keeping only route-
   eligible nodes (captive islands, plus spawn/wool anchors which may also face the shared mid); a single-team
   region **every** island of which is route-eligible (it never bridges out to a contested island) and whose
   component holds both a spawn and a wool qualifies. This admits the **direct** bridge (two anchors) and the
   **chain** (through a captive stepping stone) — both **two-piece gaps** that span *distinct* islands. It
   cleanly separates a **team stepping stone** (on the spawn↔wool movement path, captive) from a **neutral
   stepping stone** (contested, reachable by more than one team — a frontline island, §5.2). Kept as its **own
   signal**, not just an exclusion: it marks a deliberate **internal gap** — a piece chopped off the main mass
   and bridged back across a slow-down void (the CT5 isolation cut) — so it teaches the builder where
   intentional slow-the-attacker gaps and standalone lanes come from. Rendered distinctly (**pink dashed**) and
   counted per plan.
6b. **Self-bridge notch** — the same route test, but the region touches only **one** island: a build pocket
   carved *into* a single landmass, its two walls the same piece (`mirror-big-board`'s spawn wraps a void this
   way). Structurally distinct from 6a — it does not *gap two pieces*, it *shapes one* — so it is reported as
   its **own** signal (**cyan dotted**), separate from the intra-team count. Still an internal, non-frontline
   feature (its walls face only the team's own land), and still a learnable authored move: a piece hollowed to
   route players around a pocket rather than a lane cut between two pieces.
6c. **Wool lane** — the terrain a wool room owns as its approach, read off the terrain shape. The room
   **interfaces** with terrain along an edge (where the generator stamps the objective's **redstone line**);
   **stack** that interface straight outward as a fixed-width band, cell by cell, until void, a build region,
   or a **T** — a crossbar, where terrain reaches beyond the band on **both** sides (a one-sided jut is only a
   side branch and does *not* stop the stack; the long piece is the lane, the crossbar is crossing terrain that
   stops the overflow). A **two-sided** room stacks both ways (`four-team-wool-two-sided`: down 12 + right 8 =
   20/team, **80** total). If the forward stack immediately **dead-ends into void** (≤ a bar's thickness), the
   room is docked against the **side** of a lane (an L, not an I) — stack that lane along its **own axis**
   (perpendicular) instead, so the whole I the room docks against is the lane (`isolated-spawn`: the wool docks
   the side of an 18-tile I, ×4 = 72; `two-teams-two-wools`'s L-shape room stacks its bar to 8). A stack stops at **any**
   build (frontline or intra alike) — a wool lane *may* run to a frontline (`isolated-spawn`), so there is **no
   "never-frontline" rule**. **Only wools stack a lane — never spawns.** Validated to the tile on both grounding
   seeds (`two-teams-two-wools` **44** = long-I stack 14 + L-shape 8, ×2; `four-team-wool-two-sided` **80**); the
   crossbar stop also drops the T-bar overflow on `odd-facing-three-wool` (100→40) and
   `isolated-spawn-approaches` (24→16, keeping the 2×4 stem, dropping the crossing bar). The redstone interface
   line and the lane wash are both rendered; the tile count is reported per plan.
6c-shape. **Wool-lane shape** — the corridor's *topology*, read team-locally (k=0 unit only — a fanned mirror
   image would merge into the corridor near the centre). Seed at the room's terrain neighbours; the corridor
   width **W** is that first cross-section; a cell is a **junction** if it sits in a filled **(W+1)×(W+1)**
   block — a region wider than the corridor (this survives corners, where two W-wide arms overlap in only a
   W×W square, and stops at any wider hub). Flood the non-junction terrain from the room = the corridor; its
   **reflex (concave) corners are the bends**: 0 = **I**, 1 = **L**, 2 = **Z**, ≥3 = **complex** (the wool sits
   on a chunky island, not a clean lane — `odd-facing`'s 400-block L-island). `plaza` = a chunk right at the
   room; `none` = no terrain corridor (the isolated whole-island room — the SpawnWoolRooms bug). Validated on
   ground truth: `p16 s19` **Z**, `p16 s42` **I/L**, `rotate-wide-frontline` **Z** (authored Z lanes the
   objective-stack in 6c cannot trace), `isolated-spawn` **I**. This is the deriver's first **shape** vocabulary
   term — the label the intent→realize mirror needs to say "make an L-cut lane." **v1 caveat:** on small maps
   with no distinct hub (all-2-wide) the flood has nothing to stop at and over-reports `complex`; the robust
   fix is a medial-axis (thinning) trace, deferred. Per-wool shape+width is reported per card.
6d. **Build-zone kind** — a build region typed by **what it links**, read straight off the island incidence we
   already have (nearly free). A **team-owned** island (anchored spawn/wool, or a captive *team* stone)
   contributes a team "frontline" endpoint; a **neutral** stepping stone contributes a neutral endpoint. Then:
   - **intra** / **self** — the same-team internal cuts (§6a/§6b), found already.
   - **front↔front** — ≥2 teams: the crossing / direct team link. It may **carry neutral stones sitting inside
     it** (the CT5 fragmentation count, now attached to the specific zone — `rotate-wide-frontline`'s wide
     crossing holds **7**; `mirror-big-board`'s holds 4).
   - **front↔neutral** — one team + a neutral: a team's **bridge toward the mid**.
   - **neutral↔neutral** — only neutrals: a **mid-internal** link between neutral islands (usually crosses the
     symmetry axis — the one edge type that legitimately spans it).
   Every region in the corpus falls into exactly these; no leftover. From the zone grammar the **CT mid-form**
   (§, rules-history.md CT) **derives for free**: any *neutral↔neutral* zone ⇒ the mid is fractured into
   interlinked islands ⇒ **hash**; else ≥2 *front↔front* crossings ⇒ **parallel**; a single crossing ⇒
   **channelled**. Validated against the frozen CT labels — `big-board-…-parallel-mid` → **parallel**,
   `four-team-towers-big` → **hash** (CT's stated archetype), `isolated-spawn-approaches` → **hash** ("hash with
   parallel traits"), the single-crossing seeds → **channelled**. Cross-checked against the **zone↔hole
   adjacency** (§7): a hole's bordering zone-kinds explain its class — a *gap* hole is ringed by intra/self, a
   *middle* hole by front↔front / neutral↔neutral; and a middle hole's **parallel ways** = the crossings ringing
   it (`big-board`'s central hole is flanked by **2** front↔front lanes; `four-team-towers-big`'s centre is
   ringed by **4** neutral↔neutral links). Zones are tinted by kind and the mid-form badges each card.
6e. **Zone width & interface width** — two width primitives per build zone, the missing key to the BZ *fit*
   family. **Zone width (BZ3)** is the corridor's narrowest cross-section: per cell the shorter of its
   horizontal/vertical run within the region, then the MIN over the region (a choke necks the whole zone). In
   cells, ×5 = blocks, so BZ3's **10-wide dominant = a 2-cell bridge**; the corpus buckets **choke** ≤1 (5,
   `four-teams-quarter-turn`'s plus-arms, `mirror-tiny`), **bridge** 2 (10, the mode — nearly every intra/front↔neutral
   zone), **band** ≥3 (15+, `big-board`'s parallel lanes, `four-team-towers`'s neutral↔neutral links).
   **Interface / edge width (BZ8)** is the contact run where the zone docks each island — a nearly-free read of
   the shared border we already compute. Together they are **BZ9 fit**: a corridor much wider than its
   interfaces (`isolated-spawn` w4/if2) or an interface far wider than the corridor (`rotate-wide` w2/if6-24)
   are the over/underfit signals — the *verdict* is left to the cost function, the deriver reports the raw
   `width` / `ifaceMin` / `ifaceMax` per zone. Bonus: for a front↔front **band** the interface width **is the
   frontline width** (`mirror-big-board` if6-10, `big-board` if3), seeding FR6 (split vs wide) for free. This
   turns **BZ3, BZ8, BZ9, MD2** (gap-per-hop) from derivable-but-unwired to measurable, and the BZ3 bucket
   shows per card.
7. **Void topology** — a hole is **true void** (empty, non-buildable) the border can't reach without crossing
   **terrain or a build region** (both are walls for the enclosure flood): enclosed → **hole**, border-reachable
   → **spacing**. Build must wall the flood, otherwise a rotation pocket ("rotary device") near the frontline —
   encased by twin frontlines on some sides and the mid build band on the others — leaks to the border through
   the band and is missed. **Every** enclosed void is reported, **at any size** — the seeds carry intended holes
   as small as 1×2 cells (`mirror-tiny-map-cliff`, `rotate-wide-frontline`), so no size threshold may override
   the corpus (`rules-history.md`'s "~10×10" is a *generation* norm, never a *detection* filter). Cross against
   the authored deliberate-void marks (buffer / `zones[].holes`) to split **declared** from **undeclared** (a
   deliberate CT8 pocket vs an accidental enclosed void — a top evaluator term, §6).
7a. **Hole position class** — *where* a hole sits, read purely off **what its boundary touches** (never size).
   Two derived discriminators, both already computed: how many **teams** the boundary reaches (team ownership),
   and — when it touches build — whether that build is a **frontline** (the contested crossing) or **intra/self**
   (a team's own isolation-cut, §6a). **Only anchored terrain (spawn/wool) confers team ownership** — a *neutral*
   stepping stone does not: it has no real team (its orbit-image label is arbitrary, and a centre island shared
   by both images carries a single fixed value), so counting it would mis-read one image of a mirror pair as
   contested — e.g. `isolated-spawn-approaches`'s four ring holes are all **frontline** pockets, but the shared
   centre stone made one image of each pair look 2-team until neutral terrain was excluded. This places every
   hole on one interior→contested spectrum:
   - **encased** — one team's terrain, **no build** boundary: a bubble deep inside a team's landmass
     (`big-board` spawn bubbles, `four-team-wool-two-sided` wool bubbles, `rotate-wide` 2-cell pockets).
   - **gap** — one team, build boundary **all intra/self**: a hole in that team's isolation-cut gap — it marks
     where a lane was chopped, so it ties straight to the intra-team bridge (`rotate-wide` `[7 intra]`,
     `mirror-big-board`, `odd-facing`).
   - **frontline pocket** — one team's terrain but the boundary **touches frontline build**: the team's exposed
     edge on the crossing (`four-team-towers-big`'s corner holes, `mirror-tiny-map-cliff`).
   - **middle** — reaches **≥2 teams**, or floats in **pure build**: the contested crossing / arena (`big-board`'s
     central 72-cell void, `four-team-towers-big`'s 4-team centre, `four-team-wool-two-sided`'s mid-band pockets).
   Orthogonal to declared/undeclared (§7): a hole carries **both** a position class and a declared flag, so the
   buffer worklist reads as e.g. "an *undeclared* **gap** hole" — far more actionable than a bare void. Validated
   by boundary composition across the corpus; rendered in four colours per class.

### 5.2 Provisional labels (readability over the measurables — the evaluator prefers the measurable)

- **Frontline — a boundary *attribute*, not a piece** [decided that it is an attribute; **scope [open]**]. The
  **contested edge**: where a landmass meets the middle build zone, "where players mainly meet." It is fuzzy by
  nature (the author's own caveat) and depends on the mid — if the middle is one open build area with no islands,
  the frontline is simply whatever land touches it; if the middle is islands-in-build, it is the land facing the
  crossing. Modelled as a per-edge flag (which land edges face the mid void), so it composes with any piece: no
  "frontline piece" to segment, and no conflict when a wide face — or the residual's own bulk — borders the void.
  It is strictly an **outside** edge: the neighbouring cell must be buildable **and empty** (the crossing void) —
  an interior seam between two pieces is never a frontline, even where an author draws a big build rectangle that
  overlaps the terrain on both sides (a zone overlap must not manufacture a frontline). **Scope [decided]: an
  island has a frontline only if its border is VOID-DOMINANT** — more void-border than build-border. Such an
  island is exposed territory whose build-facing edges are its frontline. A **build-dominant** island (mostly
  surrounded by build — a mid stone embedded in the band, e.g. `two-teams-one-wool`'s 2×2 stones at 6 build / 2 void)
  and a **pure-void** island (floating) are **stepping stones** with no frontline. Touching *some* void is not
  enough (the embedded stones do) — the border must be *predominantly* void. Not gated to spawn-bearing islands:
  an objective (isolated-wool) island is void-dominant (`isolated-spawn`, 4 build / 22 void) and keeps its
  frontline. **Across the whole corpus, void-dominant ≡ anchored (holds a spawn or wool)** — the geometric test
  and ownership coincide, which is the validation that this is the right cut. **Intra-team interfaces are
  excluded [decided]:** a build region on a team's own internal spawn↔wool route — direct, a chain through a
  **captive** stepping stone (§5.1 6a), or a **self-bridge** notch touching only that team's own island (§5.1
  6b) — is *not* a frontline; its edges are re-tagged from the front set, and — because a captive stepping
  stone is itself build-dominant — its *own* edges to that region are collected too even though the stepping
  stone would otherwise carry no frontline. The two-piece bridges are drawn **pink dashed** (intra-team); the
  single-island notch is drawn **cyan dotted** (self-bridge) and counted separately. Validated to the block:
  `two-teams-two-wools` 18→10 front (−8, +8 intra), `four-team-towers-big` 52→28 front (−6×4, +24 intra), `four-teams-quarter-turn`
  unaffected (no separate wool island → no bridge), the chain case `rotate-wide-frontline` 44→28 front (−16,
  +32 intra: 16 re-tagged former frontlines + 16 formerly-unannotated stepping-stone edges), and the
  self-bridge case `mirror-big-board` 24→12 front (−12, +12 **self**: the spawn island's own wrap-around notch,
  6 edges × 2 teams — kept out of the intra count, which stays 48). Each generalization is byte-identical to its
  predecessor on every *other* seed — the chain rule only adds rotate-wide's stepping-stone regions, the
  self-bridge rule only adds mirror-big-board's spawn notches.
- **Residual — deliberately undefined, and now literally the remainder** [decided]. Every terrain tile gets
  exactly **one** label, by priority: authored **wool-room** / **spawn** piece → **stepping-stone island** →
  **wool lane** (§5.1 6c) → **residual**. Residual is simply the terrain no specific label claimed — there is
  **no branch↔residual erosion** (retired; see §5.3). The model does **not** name residual "hub" or fix its
  identity: it can be a plain square, a square with a hole, a square with several holes (an "Eight"), or
  something else. The evaluator only *bounds its shape properties* (§6) — it never requires a shape. *(Per the
  author: "I would not define hub at all yet — it's literally the remainder.")*
- **Middle island / stepping stone** — a standalone island sitting in / touching a build region (spoken of
  as just "an island"; the term "stepping stone" is fine). **Geometrically [decided]: a build-dominant island
  (border more build than void — embedded in the crossing) or a pure-void (floating) island is a stepping stone**
  (it has no frontline; see the frontline bullet). On the corpus this is exactly the anchorless islands.
  Two sub-kinds, now told apart **geometrically** by the *captive* test (§5.1 6a): a **team stepping stone**
  is CAPTIVE — every region touching it stays single-team, so it sits on that team's own spawn↔wool route
  (players move spawn ↔ stone ↔ wool) and its edges register as **intra-team**, not frontline; a **neutral
  stepping stone** is reachable by more than one team (a contested centre island / tower, typically on or near
  the symmetry axis) and is *not* captive, so it keeps its frontline edges. This is a cleaner cut than the
  earlier "axis proximity + interface count" heuristic — reachability decides it. (`rotate-wide-frontline`'s
  isl11/isl13 are captive team stones; `four-team-towers-big`'s towers are contested neutral stones.)
  **A stepping stone is a whole island, so it is labelled as one — never split.** An anchorless island is
  coloured as an island by its kind (**stone-gray** neutral, **fuchsia** team) and counted per plan. Validated
  to the count across the corpus:
  `mirror-tiny-map-cliff` 3n/0t, `odd-facing-three-wool` 4n/0t, `rotate-wide-frontline` **7n/4t** (the four
  spawn↔stone↔wool stones), `isolated-spawn-approaches` 3n/0t, `mirror-big-board` 4n/0t, `four-team-towers-big`
  4n/0t, `four-team-wool-two-sided` 4n/0t, `two-teams-one-wool` 2n/0t, `two-teams-two-wools` 2n/0t, `four-teams-quarter-turn` 4n/0t. Every
  team stone requires a **separate wool island** to route to, so a seed whose spawn and wool share one island
  (or that has no wool island) yields 0 team stones.

The **mid** itself ranges from *one open build rectangle over the void* (players bridge freely) to
*islands nested in / bordering the build regions* (channelled crossings); the residual may legitimately
border the build region in the open case, which is exactly why "frontline" is an edge attribute and the
residual stays unnamed rather than being split at that border.

### 5.3 Lane vs residual — resolved by the wool-lane stack [decided; erosion retired]

The old plan segmented lane↔residual by a morphological erosion (a branch is ~2 tiles wide, the residual is
the eroded core, "the one hard knob"). It **did not work**: the residual grew from the centre of a mass while
the "branch" nibbled the edges, so a big board like `big-board-…-parallel-mid` reported ~12 lane tiles — clearly
wrong. It is **retired.** The lane a wool room owns is now derived directly and correctly by the **wool-lane
stack** (§5.1 6c: stack the redstone interface out to void / build / a T, both ways for a two-sided room, along
the docked axis for a side-dock). **Residual is then simply the terrain no specific label claimed** — not a
room, not a stepping-stone island, not a wool lane. No threshold, no knob. (Spawn approaches are not yet a
label, so for now they fall into residual; carving those out the same way a wool lane is stacked is a natural
**[later]** step — but spawns deliberately do *not* stack an objective lane.)

### 5.4 Derive-then-override [decided]

The deriver *proposes* every label; the author *corrects* only the few it gets wrong (a `labels` override
channel — an optional side-fixture, not part of a normal plan). So an ambiguous label is never a decision the
author must make up front. The corrections are the **test set for the deriver itself** — the disagreements are
the only labels ever produced by hand, and where an author's label has no matching classifier term, that
mismatch is the signal to extend the vocabulary (§6c-shape). The shape reading is where this landed:
`ShapeClassifier` names a family and `ShapeCatalogTests` asserts the catalog against it, so the corrections
live as test cases rather than as a labelled side-corpus.

**Payoff:** every existing seed and every future hand-drawing becomes a labeled example with *zero*
annotation — draw geometry, drop two markers, mark deliberate holes, run the deriver. And the deriver is
half the evaluator: most rules are "the residual has ≤N holes," "the wool lane is ≤L tiles," "the objective's
approach count ≥2" — once the measurables are computed, the property checks are one-liners.

## 6. The evaluator — the cost function

Form: `score = Σ hard-penalty(violated well-formedness) + Σ w · envelope-distance(metric)`. Hard rules are
large penalties (a valid layout has none); soft "feel" is each metric's distance outside the authored-set
range from `seed-stats.md`. "Feels right" = "lands in the authored distribution." The evaluator returns the
score **and the list of violated terms** (each citing a `rules-history.md` id) so a failure is legible and a
generator can act on it.

Starter property terms, grouped by the measurable they read (each ties to a frozen rule id):

- **Global** — symmetry orbit exact; island count = orbit order (CT1); land budget within ±20% (G8); fill
  ratio in the corpus band (0.32–0.60), **on a wool board only**; **every enclosed void either declared or
  penalized** (an *undeclared* enclosed void = a suspected accidental hole — one of the highest-value terms).

**Fill ratio measures capture-the-wool geometry and answers for no other kind** (the author's ruling). The
band *is* that geometry stated as one number: a closure with lanes through it, technical voids between them,
and a strait a raider crosses. A destroy board is not built that way — it is squarer, it carries no technical
voids, and the land it does not fill is the map's edge rather than a device — so the ratio reads dense on
every one of them and always will, which is a fact about the mode and not a judgement about the board. A plan
with no wool in it therefore measures nothing here, the same silence a wool-spacing term keeps on a
single-wool plan. The band stays honest for the same reason: the envelope generator learns it from the boards
it applies to and from no others.
- **Mid** — clean band spans the axis (CT1); a hole per side is the default, holelessness the exception
  (CT8); stones inside the band (MD4), two-column grid on wide fronts (MD6); band clears every wool by ≥2
  cells (BZ6).
- **Frontline (the void-facing edge)** — the team land's void-facing edge docks the band **flush** and
  **full-face**, split-vs-wide (FR6); its edge snaps to the mid corner lines and the shared interval
  coincides (**G39** — the interlock term); readable connector extrusion on a long-face dock (BZ8); no void
  overflow / underfit (BZ9). All measured on the edge attribute, not a "frontline piece."
- **Residual (unnamed)** — bound its shape *properties* only, never require a shape: hole count and aspect
  in the authored range; L/Z compositions allowed (HB4); plaza-widening scales with budget (HB1/HB3).
  Penalise nothing for *being* a plain square — only for landing outside the authored shape envelope.
- **Branch / lane** — width 10 (15 on big maps, LN1); max collinear chain ≤50 blocks (LN2); wool at the
  far/back end inset ~5 (WL1); **largest enclosed void a branch wraps ≤ ~10×10** (**G40**); **absolute
  length capped to the authored norm, surplus routed to width/plaza/more routes, not length** (**G44**).
- **The crossing's shape** — on a composed board, the build band between the fronts is at least its size's
  floor wide (24 · 32 · 40 · 48 blocks from nano to centi; MD7, `thin-middle`, the shortfall over half the
  floor) and at most twice as long as it is wide (MD8, `long-middle`, the ratio over two); a band both thin
  and long scores both.
- **Approach count (from junctions)** — each objective's branch-count on the way in ≥2 where multi-access is
  wanted; a lone dead-end (count 1) is the defender-holds-the-mouth anti-pattern (WL8 / **G45** / **G37**).
- **Spawn** — wool reachable from the frontline edge *not through* the spawn (SP1); near the back of its lane
  (SP2); faces the enemy by default (SP3); **docks by a readable edge, never interior to the merged land**
  (**G42**); iron beside/ahead, never behind (SP7); isolated-spawn allowed at ≥10/team (SP6); on a composed
  board, at least 55 blocks by the walk from the build band (SP10, `spawn-front-floor`).
- **Objective / wool** — wool↔spawn ≥20 (WL2); a wool room shares no edge with its own spawn, full-width or
  narrow seam alike, read off the authored unit's seams (WL14, hard, `wool-room-spawn-seam`); wool↔wool ≥45 (WL7); on a composed board, every wool at least
  59 blocks by the walk from the build band (WL19, `wool-front-floor`); flat plateau covering ≥ the 8×8 stamp,
  edge-to-edge (WL3); 1–3 wools, each on a distinct lane (WL6); a third wool is rare and a real route, not
  crammed by the spawn (G45).
- **Destroy goals** — four bands over one walk. Each goal's enemy÷own spawn walk lands in the authored band
  **[3.0, 4.0]** (GO1), measured over the fanned closure, worst goal scored (`goal-spawn-ratio`); the same
  own-spawn leg is also held to an absolute band, **[40, 90]** blocks (GO4), worst goal scored
  (`goal-spawn-distance`); a team's own goals stand **[35, 65]** blocks apart (GO2, `own-goal-distance`) and
  opposing goals **[85, 150]** (GO3, `opposing-goal-distance`), worst pair scored in each. All four read
  `GoalDistances`, which walks one field out of each goal and reads it at the spawns and at the other goals,
  so a board cannot answer them in two geometries. Bare reachability is the export gate's refusal, never a
  soft term.
- **What the match spends** — the share of a board's ground no journey reaches (`dead-share`, LN5), read off
  `PlanFlow`: every pair of places claims a corridor and every place a ring around itself, and what neither
  covers is ground a player walks past at most and stands on never. It states from the other side what G8's
  land-per-player states from this one — a high share is a board bigger than the thing it plays rather than a
  board with a big number in its globals. A global scalar, so the term points at nothing; `PlanFlow`'s own read
  names each patch with its coordinates, which is what an author acts on.
- **What the two sides collide over** — how much of the ground a defence crosses to reach an objective is
  ground the attack is already on (`route-interference`, CT14), read off `PlanFlow` as the share of the
  defender's corridor the attacker's also covers, averaged over the board's objectives. Both ribbons are
  walked over the ground their own side has, at the detour tolerance the coverage read uses, from each side's
  own spawn — which is where an attack starts before a capture and after one alike. CT8 claims a hole gives
  alternative routes between lanes; counting those routes does not say whether taking one buys anything, and
  this does: a board whose ways in all collide with the reinforcement lane offers no approach that misses it,
  whatever its route count reads. Null where the plan states no leg, since two routes are needed before either
  can be laid over the other.
- **Height (purposeful, not random)** — surface deltas are multiples of 2 (EL1); ≤2 raised sections per
  island (EL4); **wool room ≥ its
  approach** (a real climb, WL5); a **tower** is a tall tile on the frontline edge that clears the void; and the
  cross-cutting term — **every raised tile must be explained by a derived height-role** (room / tower /
  step); unexplained elevation is the definition of "random" and is penalized. Match the authored
  raised-wool and tower-height distributions.

The thresholds are **not** invented here — they come from `rules-history.md` (hard) and `seed-stats.md`
(envelopes). This doc fixes the *form* and the *catalogue*; the numbers stay in those two files.

## 7. The evaluation set — the real deliverable

The evaluator is *correct* when it ranks a labeled set the way the author does. That labeled set is the
asset you keep growing:

- **Positives** — authored good layouts (the seeds, plus new ones), auto-labeled by the deriver.
- **Negatives** — flagged bad layouts. The most valuable are **minimal pairs**: a good layout and a
  near-identical bad one differing in *exactly one* property (a band shifted one tile; a lane wrapping one
  too-big void). A minimal pair isolates the single term the cost function is missing or mis-weighting —
  worth more than ten unrelated positives.
- **Coverage** — the gap the author already senses: examples per **sub-problem** (mid / frontline / residual /
  lane / spawn / objective) × per **rotation mode** (rot_180 / rot_90 / mirror_x / mirror_z / none). The
  authored frontline + bridge sets exist; the other cells are the shopping list.

The 350-map corpus is **not** this set: it is unlabeled in plan-model semantics and its quality is mixed. The authored examples — small, high-quality, labeled by intent — are the ground
truth. The traffic pipeline (`docs/gameplay/traffic-ground-truth.md`) may promote a *few* real maps into
labeled layouts; do not block on it.

## 8. Where the generator fits [later]

Build the evaluator **before** the generator — the opposite of today, where the rules are entangled in the
generator. `plan.json` is the interface for the whole loop: the generator *emits* it, the evaluator *scores*
it. It is the chromosome (search) or the solution (CP). Once the evaluator is trustworthy, the generator can
be, in increasing order of effort:

1. the current constructive grower, **ranked** by the evaluator instead of gated by hard rejects;
2. **local search** (hill-climb / anneal) over structural params using the evaluator as cost — the smallest
   change that attacks G44/G40 at the root (search *toward* the good region, not reject-and-hope);
3. **CP-SAT** over the relational skeleton (non-overlap, full-corridor adjacency, interlock equalities,
   void caps, reachability as constraints; budget as objective) — turns G39/G40/G42 from improbable into
   impossible; deterministic under a fixed seed, so goldens survive;
4. a **cyclic graph grammar** for multi-access — loops/alt-routes by construction (fixes the lone-dead-end
   G37/G45 at the source, rather than sampling and hoping).

**Shapes are a generator concern, never an evaluator one.** Named lane shapes (I/L/U/Z) are a palette to
*propose* from; the evaluator stays shape-agnostic (§6) so it can also bless a good layout no template
produced. Do not encode a shape whitelist in the evaluator — that is the enumeration trap in a new hat.

## 9. Build order

1. ~~**Tile reading**~~ — **landed**: `plan.json` rasterized to the cell field.
2. ~~**Deriver**~~ — **landed in `src/`**: `ContactGraph` (rect layer) + `BoardDeriver` → `BoardStructure`
   (raster layer), in `PgmStudio.Pgm/Derive/`. Known-rough: the branch/residual cutoff over-calls residual on big/wide boards — the §5.3 knob, still
   the first thing to settle.
3. ~~**Property terms**~~ — **landed**: `ILayoutTerm` implementations in `PgmStudio.Pgm/Evaluate/Terms/`,
   each citing one `rules-history.md` id and returning a distance + violation record.
4. **Evaluation set** — auto-label the seeds; add minimal-pair negatives per §7 coverage; assert the
   evaluator ranks them the way the author does. This is the test for the rules. **The open item** — and
   the reason the studio's verdict-collection work (G118/G120) exists: the labeled set is gathered from
   human judgments, not derived.
5. **Generator, later** — start with option 8.1, escalate as the evaluator earns trust.

The evaluator is no longer downstream-only: `LayoutEvaluator.Gate` runs on **every** compose attempt and
rejects it outright on a hard-term violation (`model.md` §1), so steps 1–3 are load-bearing today.

## 10. Open questions

- **[open]** The cutoff threshold (§5): width ≤2 = branch vs a branch/degree rule — settle against the T-shape
  test cases once a few are hand-labeled.
- **[open]** Declared vs computed voids (§6): does the author *assert* every deliberate hole, or only the
  ones the topology would otherwise flag? Leaning: author asserts, evaluator flags undeclared enclosed
  voids.
- **[open]** Whether the deriver's `labels` override channel (§5) ever needs to be persisted in `plan.json`
  or stays a side-file test fixture. Leaning: side-file, keep the plan format frozen.
- **[later]** The generator family (§8) — not chosen until the evaluator is trustworthy.
