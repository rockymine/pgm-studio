# Decoration — flora, paths, scatter, canopy (G161)

A third pass over the **realized world**, sibling to the structure stamping of `structures.md` and the
terrain painting of `terrain-painting.md`. Where the painter dresses the terrain's *material* — stone
unless a theme states otherwise, grass over stone and quartz on the rim in the seeded Meadow finish — this
pass adds the terrain's *life*: tall grass and flowers scattered on the soil, a worn stroke dragged across
it, boulders and trees seated on top. It is the second half of the theming work: G157 carved out the terrain
slice ("no new geometry, only materials"); this is the **prop-stamps** slice, and it is the opposite by
construction — it exists to add geometry.

**All five tools ship: paths, ground cover, boulders and trees (G161), and fluid channels (G169, §7).** A fluid
is the one that changes the ground rather than standing on it — its carved bed is an elevation change the rest
of the stage never makes — so only its richer reads and the closed pond form remain open under `G169`.

**Dressing is placed, not sprinkled.** This is the stage's central decision and it took a rewrite to reach:
the first cut authored *recipes* — named density fields assigned to shapes, the way a terrain theme is — and
that is wrong for a prop. A tree is cover and a boulder is a wall, so where each one stands decides how the
map plays, and a decision about how a map plays belongs to the person making it rather than to a noise
field. So every part of this stage is a thing put somewhere: a route is dragged, an area of cover is traced,
a tree and a rock are clicked into place, and each carries its own knobs. The fields that remain are the ones
*inside* a drawn area — which blade of grass, which cobble — where placing them one at a time would be data
entry rather than authoring. The model was worked out against a live prototype whose every figure — the noise fields, the stroke variants,
the boulder elevations, the vanilla tree, the forest scatter — was emitted by the real algorithm rather than
hand-drawn; what it settled is stated here, and the C# is the authority for all of it. Rule ids here are `DR*` (dressing), local to this file the way
`structures.md` owns `WX*` and `terrain-painting.md` owns `TP*` — `rules-history.md` is compose-scoped and frozen,
so decoration law lives in the world-export docs, not there. The one exception is §3.1's clearance decline,
`OB19`: it fires from this pass's own ground read but it is a claim about an *objective*, so it takes the
`OB*` id `destroyables-and-cores.md` owns rather than minting a second family for one rule.

A note on the name. In this codebase **"decorative"** already means two settled things — the non-playable
floating masses the island detector prunes (dragons, birds), and the non-objective wool a map places for
colour. To keep those apart from *this* stage the code family is **dressing** (`DR*`, a `Dressing` pass, a
`DecorationStamper` is the one concession to the human word); the doc keeps "decoration" only as the title,
where the collision cannot bite.

Read alongside:

- `docs/world-export/terrain-painting.md` — the pass this one runs immediately after; the surface it reads.
- §7.1 below is what a channel owes ground that is not flat: the reaches its water steps down in, and the
  canal it is on the symmetry's own line.
- `docs/world-export/structures.md` §6.4 — the preset seam (style-as-data). A dressing style attaches here.
- `docs/tools/sketch.md` — the sketch document this stage stores its props beside.
- `docs/world-export/ideas.md` — the dressing-stage gap pool: what turns these tools into one coherent
  stage. The fairness rule (G162) is answered here in §2 save a prop on the axis itself; what remains is the
  density budget, vertical-surface dressing, affinity between the passes, a biome theme, context-aware
  placement, and border/POI framing.

---

## 1. The pass's place

A generated layout compiles into a `SketchLayout` (geometry) and a `MapIntent` (objectives). The rasterizer
turns the geometry into a stone `VoxelWorld`; the stampers seat rooms, cubes and objectives on it; the
painter rewrites the stone surface into grass, dirt, quartz, clay. Every one is a pass in *realize*, and
they run in that order for one reason: each reads what the last produced. The dressing pass is the next
link — it reads the finished, **painted** world and the ground the map keeps clear, and it runs **last**,
after `TerrainPainter.Paint` in `WorldBuilder.Build`.

Running after the painter is what makes the whole stage tractable. The painter has already decided, per
cell, what the surface *is* — and the single fact the dressing pass needs is exactly that: soil accepts
flora, quartz does not; grass can be replaced by a stroke, a monument's wool cannot. So the pass reads the
top block of each column and the ground the map keeps clear, and never has to re-derive either. The one
elevation model it needs is an elevation per cell (`Dictionary<(int X,int Z),int>`, the first air Y above
each column), and the one it is given is **`BuiltWorld.Surface`** — `BuiltTerrain.Ground`, the tops of
everything on the board that is not a made thing.

**A made thing is not ground, and nothing that rests on the board treats it as one.** `BuiltTerrain.SurfaceTop`
answers the highest thing standing at a cell, and by now that is nobody's question: this pass reads
`BuiltTerrain.Ground`, the build ceiling reads `Ground` too and averages it (`G6` amendment 42), and every
placement that *seats* — a room's floor, a goal's box and the buried plate beneath it, a wall,
a build-region marker, the world spawn — reads `Ground` through `SurfaceFor`, whose fallback it is. That last
one was the half left undone: a cloud drawn at y78 over a car park is the top of every column beneath it, so
the goal there read the cloud and was stamped at **y83**, over a build ceiling it had not itself raised. A balloon flying
thirty blocks over a field is that field's answer, so a tree stated on it would seat at the envelope and
every column under it would read as built and take nothing at all. The ground beneath a floating thing is
exactly the ground an author decorates, so the surface the pass reads leaves the prop layers out. The same
elevation goes to `DressingScope.KeptClearAt` and to `MapExportComposer.CheckStructureSites` (`WX11`), which
would otherwise report a wool room under a balloon as standing on a fifty-block plinth. The same fact is recorded
for the renders as `ProvenancePass.Made` on every column the made thing tops, claimed after this pass rather than before it — what runs between
works on the terrain round a made thing, and a harbour that fills round a hull claims every column it filled,
which is true of the water and false of the ship.

**On a stacked board a prop says which layer it rests on.** That surface names the highest ground at a
cell, so a prop stated for a gallery floor would land on the deck over it. A prop carries an optional
`layer`, and `DressingContext.GroundFor` answers that layer's own surfaces — `BuiltTerrain.SurfaceFor` is the
same resolver for a stamped thing, so the two readers of a placement's layer cannot disagree about where it
is. Naming no layer keeps the top surface, which is where everything already authored goes; naming one the
board has no ground on is **declined** (`DR-LAYER`) rather than seated on the top, because that is exactly
the layer the author was saying they did not mean.

**A shape can say it is not ground to dress.** Everything else in the keep-out is read off the intent or off
the finished world's top block, and neither can see a wall or a crop bed drawn as *terrain*: the painter wrote
it with a theme like any other ground, so `KeepOut.Built` does not fire and its material says nothing. The
layout carries the answer instead — a shape marked `keepClear` (`docs/tools/sketch.md`) puts its own columns
in the mask as `KeepOut.Structure`, exactly and with no margin, so a road still runs to a gate while the wall
either side of it keeps its top course. Without it a stroke repaints whatever it crosses and a channel, whose
line is the *lowest* surface its band crosses, cuts every other column in the band down to that line —
which on a wall standing seventeen courses over a river is a hole through the wall, not a bank.

**The claim book is per layer for the same reason.** `GroundClaims` is keyed on the layer as well as the
cell, and each placement is handed one layer's view of it — `claims.On(prop.Layer)` — so a channel carved
into the ground holds the columns it cut on the ground and none of the columns above them. Two props share a
cell only where they share a layer, which is the only case in which they can collide; a tree on a floating
island and a river under it stand on different ground and neither is `DR-CLAIM`. A prop naming no layer
claims on the top surface, which is a layer like any other here, so a board with one layer has one book.

The break from the painter is the geometry. `TerrainMaterial.Resolve` only ever answers *which block* a
stone cell becomes — it cannot add a cell. Flora, boulders and trees **are** added cells: a tall-grass
block in the air at `SurfaceTop`, a rock volume, a trunk and canopy. So the dressing pass is not a new
material — it is a sibling pass that calls `VoxelWorld.SetBlock` (and `AddTileEntity` for a potted or
NBT-bearing prop) above the surface. That it runs after the stone-only painter also means it can place
non-stone freely without the painter overwriting it.

## 2. What every part shares

The parts below read as four features but run on the same handful of primitives, which is the argument for
one stage rather than four:

- **Noise.** The same deterministic `PatternNoise` (`Hash`/`Unit`/`Value`/`Fbm`) the terrain patterns are
  built from. A per-cell draw leaned by a clumping field decides where flora goes; a low-frequency field gathers flowers into meadows
  and trees into groves; a per-cell `Unit` is the dice a worn stroke rolls. Deterministic hash-from-cell,
  **never RNG** — the discipline `terrain-painting.md` §5 already holds, so a map re-exports identically.
- **Mask.** Eligibility from the painted surface (soil vs. quartz, read from the top block) and from the
  **keep-out** `DressingScope.KeptClearAt` builds: spawns, wool rooms, stated structures, built columns,
  the sketch shapes that marked themselves `keepClear`, and every door's approach — the whole of it for
  anything that stands on ground, and only `KeepOut.Structure` for a stroke, which stands on nothing (§3.1). Nothing lands where it would break play or read wrong, and the mask answers *which*
  of those held a cell (`KeepOut`), because a decline that cannot name what stopped it is one nobody can act
  on. This is not the map contract's `protection`, which is a region rule about what a player may enter and
  break; it reads a spawn's protection areas but what it answers is the other thing. A route's own cells join the mask as it is laid, so nothing grows through a road; a stroke that is paint claims nothing and is planted over.
  A destroyable and a core are **not** in that mask, and what they ask for instead is §3.1.
- **Placement.** A **point** for the props that stand somewhere (a tree, a boulder), a **drawn outline** for
  the ones that cover a stretch (a route along a line, cover inside a ring), and a **dragged rectangle** for
  the one whose stamp takes a footprint (a building, §8). Three interactions, and the split is the model's: a
  marker is a click because a spot is a click, an area is a trace because tracing is how a stretch of ground
  is described, and a rectangle is a two-corner drag because that is what a box is. A marker seats on the ground, so it can only be dropped **on the
  rasterized terrain** — the canvas refuses a click over a gap or off the map (a red ghost, no drop), because
  the stamp below would refuse it anyway. An **area** has no such limit: a route or a channel may be drawn
  across a void, and only its cells that land on real ground do anything.
- **Reshaping.** A placement ends its tool: the prop is selected and the canvas returns to select, so the next
  click picks the thing just put down rather than dropping a second one beside it. A selected prop wears one
  square grip per point — per traced point on a route or an area, on the anchor for a marker — and dragging one
  moves that point alone, block-snapped, with the band or the outline following it. A marker's grip obeys the
  same terrain rule its click does. Reshaping never changes how many points a prop has: a route drawn once is
  corrected in place rather than retraced.
- **Stamp.** A 3-D volume seated on `SurfaceTop` and written cell-by-cell with `SetBlock` — the
  shape-mask-in-a-box `ObjectiveStamper` already uses for destroyables and cores. A prop seats on the
  *lowest* column of its own footprint, so it sits into a slope rather than floating over the low side, and
  it refuses ground that is missing or kept clear rather than half-placing itself. What it *rests* on needs
  real ground; what it merely reaches over does not — a crown or a boulder lobe may overhang a drop or a void,
  which is why a marker can seat at an island's edge and still lean out past it.
  **Only the feet are asked about, and the rest is written wherever it meets air** — a cell of the prop
  standing where something already is is skipped and nothing else happens. That is the right rule for a prop
  meeting terrain, and it is why clearing the seat is not the same as fitting: the ground a building holds
  reaches one block past its stamp (`DR-CLAIM`), which keeps a stem out of a wall and says nothing about a
  crown eight blocks wide. `DR-CUT` is what closes the gap, and §2.1 is what it draws the line on.
- **The fan (G162).** Every prop is placed once and stamped at **every image of its orbit**, in the prop's own
  local frame, with each offset **turned** by that image's transform. An author draws one half of a map and
  gets a fair one, which is the contract the layout itself has had all along — and the canvas draws the
  images as ghosts, so half a map is never authored blind. Within a drawn area every field the overlay reads
  is read on the orbit representative (`OrbitScatter.Canonical`) too, so the same ground is tall, short or
  bare for every team — grass, fern and flowers alike, not the two-block cover alone (§3).

  Fanning the *site* alone is not enough and this is the mistake worth naming: mirroring only the anchor
  leaves both teams with the same unmirrored prop shape, so a boulder with a lobe to its east has a lobe to
  its east on both sides of the map. The prop has to be built as offsets from an anchor and the offsets
  turned, which is why every generator here answers in a local frame. An offset is a delta between cells,
  and the delta between two mirrored cells is just the mirrored delta — so the turn is a plain rotation with
  no half-cell correction, which the anchor's own mirroring has already applied. A stamp is all-or-nothing
  per image: if one image's ground is missing or kept clear, that image is skipped rather than clipped.


### 2.1 Being clipped, and being cut in two (`DR-CUT`)

**A building and a boulder are placed whole.** Each states its stamp, every block it sets at each image of its
orbit: a building the blocks its stamp wrote, a boulder every block it covers whether or not the cell found air.
The pass files them (`DressingPlacement.WholeStamps`, `PropStamp`), and the `World` station's
`WorldChecks.PropsStandWhole` raises a `DR-CUT` complaint for every image whose stamp the finished world does not
hold block for block — whatever took the block, a rock's cell that met the ground, a tree or a boulder written
into a wall, a score box cleared through a roof. The finding names the prop, how many blocks of its stamp are
missing and the first.

**A buried cell takes the ground's own blocks and nothing built.** A cell of a prop under the surface writes over
what the ground laid, never over a course a stamp stage set — `structures`, `gameplay`, `spawner pads`
(`StagedWorld.Stamps`), read off the build record — nor over a made layer's run (`DressingContext.Held`). A rock
bedded in the cover over an enclosure's roof therefore leaves the slab bedrock and is named by `DR-CUT` for the
blocks it could not write: a round boulder of size 7 over a cover of 1 at (0, 26) misses 82 of its 1,320, first at
(-5, 21, 28). For a building or a boulder the allowance is nought; what follows is the allowance every
other prop is held to.

A prop written into whatever air is left comes out in one of two states, and only one of them is a fault.

**Truncated** is a prop with a face taken off it. A crown pushed against a wall fills the air beside the wall
and stops; every block it places still stands on the ground or on another of its own blocks. A rock is held
whole instead: measured against a wall two blocks off its centre, an erratic of size 7 loses **36% of its
1,089 blocks** and severs none of them, and those blocks are what its `DR-CUT` names.

**Cut in two** is a prop whose obstruction took out the blocks that joined a piece of it to the rest. A limb
runs into a wall, the cells inside the wall are skipped, and the far half of that limb — still in open air,
so still written — now stands with nothing under it and nothing beside it. Nothing declines, the tree is in
the world, and there is a piece of tree floating next to a building.

The second is what `DR-CUT` names, and it is counted against the prop **as it would have stood on open
ground** rather than in absolute terms, because a prop is not obliged to be one piece to begin with: a crown
gathered at the branch tips is several. What is asked is which of the parts that *were* joined to the feet no
longer are. Face adjacency, because a block joined to its neighbour at a corner alone has air on all six of
its own faces and is seen straight past.

The threshold is `DressingRules.ClipSevered` blocks cut away, not a share of the prop — a share is the
truncation measure. Against a wall taller than the tree:

| prop | clearance from the wall | of | blocked | cut off | `DR-CUT` |
|---|---|---|---|---|---|
| acacia, height 12 | 4 | 249 | 133 | 104 | raised |
| acacia, height 20 | 8 | 665 | 270 | 73 | raised |
| acacia, height 20 | 10 | 665 | 222 | 24 | raised |
| acacia, height 20 | 12 | 665 | — | — | — |
| oak, height 32 | 4 | 4,343 | 1,093 | 24 | raised |
| dark oak, height 32 | 6 | 6,560 | 1,181 | 16 | raised |

The dark oak row is the whole case for that arm: **5,379 of its 6,560 blocks are in the world**, the 18% the
wall blocked is nowhere near the half that raises the other arm, and sixteen blocks are floating. No measure
of how much landed can see that, which is why the finding is raised off what was severed and reports both
numbers. The acacia is the species that meets a wall soonest — a flat disc four blocks of nominal radius
wide, scaled by height — so it is what the clearance rows are read on.

**Buried is the third state, and it is the first one read from underneath.** A prop seats on the *lowest*
column its feet cover — the rule that lets it sit into a slope rather than perch on its high corner — so on a
stepped landform a trunk standing a course under its neighbours has its whole body written into ground that
stands over it. Almost nothing lands, and what does is whatever cleared the surface: a pancake of leaves lying
on a mesa with no trunk under it. That remnant rests on real ground, so **nothing is severed** and the count
above stays nought however much of the tree went missing. Measured on a column nine courses below its
neighbours, an oak of height 10 puts **35 of its 142 blocks in the world**, blocks 107 and severs none.

So the rule has a second arm, and it is a share after all — not of what landed but of what the ground
blocked. Past `DressingRules.ClipBlockedShare` of the body inside something already standing, what stands
there is not the prop that was placed. A third is a crown against a wall and stays silent; over half is a prop
the ground swallowed. The two arms share one finding, which names which reading raised it.

A prop is left exactly as the clip left it, floating piece included. This is a complaint: the author moves
the prop or makes it smaller, and neither is a decision the pass can take for them.

## 3. Flora overlay — the paint-aware overlay (`DR-FL`)

The plainest decoration is WorldEdit's `//overlay`: put 70% air and 30% grass-and-fern on top of
everything. The studio can do better than *everything* because it just painted the surface. Grass, fern
and flowers belong over grass-block, dirt, coarse dirt and podzol — the only ground a 1.8 bush stays on, since
anywhere else it drops at the first block update — dead bushes and cacti over sand, dead bushes over clay, and
nothing over gravel, the quartz of a plaza or the wool of a monument. The overlay is masked by the paint beneath it — the eligible
set is a property of the top block, read the way `TerrainProfile` reads a column.

Two knobs do the work, and both are noise. **Coverage is a share**: every eligible cell draws for itself
(`Unit`, a hash of the cell) and grows something when the draw falls under its odds, so a coverage of 0.3
plants about 30% of the ground, scattered across the whole area — a thin cover is tufts everywhere, never
one patch that shrinks as the number falls. A **clumping field** at `Scale` (`PatternNoise.Field`, plain,
`Octaves` deep) leans those odds by up to half the room either side of the share — at 0.3 from about 0.15
in a clearing to 0.45 in a thicket — so the cover gathers into thicker and thinner patches the size of
`Scale` without the share moving. A threshold cut across a smooth field is what this is not: a field
crowds towards its middle, so a cut there turns a share into a switch between a bare area and a full one,
and what passes it is one contiguous blob. Within the vegetated cells a **species mix** decides what: a
second, low-frequency field paints flower *fields* — poppies and dandelions cluster where it peaks, so the
map gets meadows of colour instead of confetti, with grass and fern filling the rest by a share noise. A
cell whose draw misses simply stays air; that air is the "70%".

`DR-FL` walks the cells inside a **drawn outline**, and for each one whose top block is soil and whose
draw falls under its odds, sets a plant into the air cell at `SurfaceTop`. The outline is the
authored part and the field is what fills it: nobody wants to place nine hundred blades of grass, and nobody
wants grass everywhere either. It adds one block per cell and never touches the ground — the lightest of the
four passes, and the one that reuses the most. `FloraSpec` carries the knobs: `Coverage`, the
share, thinned by the soil's own share; `Scale`/`Octaves` shaping the clumping field; and `FernShare`/`FlowerShare`/`FlowerScale`/`TallShare` mixing
the species. `DressingPalette.SoilShare` is the eligibility read — sand and clay take a third of what grass
does, gravel and quartz none — and `DressingPalette.SoilOf` says what that ground may grow.

**A plant does not ask how steep the ground is** (the author's ruling). It is one block held up by the block
under it, so a fern, a flower or a mushroom on a 60° face stands exactly as it does on a meadow: the block
beneath decides whether anything grows, and the gradient never does. A face grows nothing only where its theme
paints it as something no plant takes, such as rock. The slope is a boulder's rule alone (`DR-STEEP`, §5).

**Dry ground grows the two plants 1.8 lets stand on it.** On sand, `CactusShare` of the cover the coverage draw
admits is cactus and `DeadBushShare` of the rest is dead bush, and what is left is bare; on hardened or stained
clay the cover is dead bush at `DeadBushShare`; on dirt `DeadBushShare` of the grass and fern is dead bush
instead. Both shares are 0 unless stated, so a board that never asks grows neither.

**Podzol and mycelium grow mushrooms, the two footings a mushroom keeps by day.** 1.8 drops a mushroom wherever
the light reaches 13 unless the block under it is one of the two (`DressingPalette.KeepsMushroom`), and an open
meadow is lit past that every day. So on those two, `MushroomShare` of the cover the coverage draw admits is a
mushroom, brown two in three and red the third; podzol grows the rest as any dirt does, and mycelium nothing
else. The share is 0 unless stated, so a board that never asks grows none and its mycelium stays bare.

**Farmland grows a crop and nothing else, and it is sown rather than grown wild.** Farmland is painted like
any ground (`terrain-painting.md` `PT1`); on it, `CropShare` of the farmland itself carries a crop and the
rest stays bare. The coverage draw that thins a meadow does not read here, because a field is planted edge to
edge, so `Coverage` leaves farmland alone. The field is cut into square plots `Scale` blocks across, read at the
folded cell, and each plot is sown with one of `Crops` — `wheat`, `carrots` or `potatoes`, evenly; unstated is
wheat — at `Ripeness` (0 just sown, 1 ready, the default) up to a growth stage either side, with a fifth of its
cells a stage behind the plot. So one plot reads as one crop at one ripeness and a patchwork of plots as a
farm, not as confetti. A crop is one block and walked through, so a goal's own ground grows it like any other
cover. `CropShare` is 0 unless stated, so a board that never asks keeps its farmland bare.

A worked flora prop sowing a field of wheat and potatoes, mostly ripe:

```json
{ "kind": "flora", "id": "fields", "seed": 3, "points": [[-20, -10], [20, -10], [20, 10], [-20, 10]],
  "spec": { "cropShare": 0.95, "crops": ["wheat", "potatoes"], "ripeness": 0.8, "scale": 8 } }
```

**A cactus is one to four blocks tall and stands alone.** 1.8 breaks a cactus block with anything solid on any
of its four sides, so its height — a hashed one to `DressingPalette.CactusTallest` (**4**) — is cut short at the
first course that is hemmed in, and one hemmed in at its foot is not grown. Two cacti side by side break each
other, so of two neighbours that both draw one, the one whose draw came lower stands; the draws are read at
the folded cells, so every image settles the pair the same way. It hurts whoever stands against it, so a goal's
own ground (§3.1) grows none.

**Open still water grows lily pads and nothing else.** A cell inside the outline whose column tops out in a
still water source with air over it — looked for within `WaterReach` (**16**) courses of the column's ground,
since a channel stands below the surface it cut and a filled basin above it — carries a pad one course over the
water where the coverage draw admits cover and a raft field at the cover's own `Scale` clears `1 − LilyShare`.
The pads gather in rafts the way flowers gather in fields, about half the water at a share of 0.5 and all of it
at 1, and a mirrored board floats them alike because both fields are read at the folded cell. A fluid's claim gives way to the pad and to nothing else: its dry bed
and beach grow nothing, and lava floats nothing. `LilyShare` is 0 unless stated, so a board that never asks
keeps its water open.

**Every field the overlay reads is read at the cell folded into the board's primary image**, exactly as a
terrain pattern is (`terrain-painting.md` TP21) — the coverage draw and its clumping field, the flower field,
the species shares and the tall share alike. A noise field is a function of position, so without the fold a cell and its image sample
two different places and grow two different things: a meadow thick for one team and thin for the other, a fern
on one side of a board and bare ground on its mirror. Folding asks the orbit's representative once, so a cell
grows what its image grows. What the cell keeps for itself is what it is made of — `SoilShare` reads the paint
actually under this block, which is symmetric already because it was painted through the same fold.

The split that survives is not a symmetry one. Grass, fern and flowers are one block tall and walked straight
through; the two-block `TallGrass` and `LargeFern` break a sight line, which is what keeps them off a goal's
own ground (§3.1) and nothing else.

### 3.1 The ground a goal is read against

A destroyable, a core, a capture point and a flag post are the objectives with no room and no protection
region, so nothing else holds ground around them — and what they need held is not the same thing a spawn needs. A
spawn's ground is **forbidden**: a prop there breaks play. A goal's ground is **kept open**, which is a
narrower claim. Grass, fern and flowers grow across it and under a floating monument exactly as they grow
anywhere, because none of them changes what a player can see or reach, and a monument standing in a ring of
bare dirt reads as a diagram rather than as a place.

What may not stand there is **cover**. `DressingScope.GoalGroundAt` is every block the structure covers grown
by `GoalClearance` (**4**), and the flora pass declines to raise a tall plant inside it — growing its short
cover on that cell instead of skipping the cell, so a meadow stays continuous across a goal. The footprint
comes from the box the stamper wrote wherever there is one, for the same reason the emitted region does
(OB8): the ground kept open is then the ground the structure occupies by construction, rather than by two
derivations agreeing. `ObjectiveFootprint` answers for an intent that has not been through a world build.

A score box is not goal ground, because it is entered rather than approached: the build clears every box's
blocks to air after the dressing pass and every stamp, fanned by team across the board's symmetry, so whatever
grew or was stamped into one is cut out of it (`pgm/score-boxes.md` §4).

A tree, a boulder or a building inside that ground is a different case, and it is **declined** (`OB19`,
`DressingScope.GoalClearanceAt`): the prop is not in the world, the finding names its kind, its id, the cell
it rested on and the goal it reached into, and the map still exports. A goal is what the map is for and a
prop is removable — which is the whole difference from `OB17`, where the goal itself is what stands wrong and
there is nothing to drop. The mask is wider than the cover one: the goal's own ground plus a `GoalStandoff`
square about the marker. Because the pass fans a prop before it sites it, a clearance only one team's mirror
reaches still drops the whole prop — a rock standing on one half of a mirrored map and missing from the other
is worse than neither. The clearance
is why the refusal is wanted at all: an objective is the one thing on a map that wants its approach legible,
so a defender can see what is coming and an attacker pays something visible for arriving. For those three
props the kept-open ground reaches further than the cover clearance: never nearer than **ten blocks to the
goal's marker** (`DressingScope.GoalStandoff`, the author's radius), a prop exactly ten away standing — the ring a fight happens on, measured
from the marker rather than from however wide the structure under it happens to be. A capture point is the
one goal wider than that ring, and the union is what answers for it: a pad of any size keeps `GoalClearance`
beyond its own edge through `GoalGroundAt`, and the standoff square holds the rest.

**A door's approach is kept clear, and it stops a prop rather than refusing a map**
(`DressingScope.ApproachAt`, part of `KeptClearAt`). The ground in front of a spawn room's door — **twenty
blocks** out from the stamped building's own face, the wall's width — and in front of each wool-room entry —
**ten blocks** — is in the keep-out mask, so a prop authored into a lane never lands: the pass declines it and
says so (`DR-KEEP`), and the world builds. Every kind is turned away, boulders included; the earlier
low-cover carve-out for a boulder does not survive the size a boulder actually reaches, and a mask that reads
a prop's kind before deciding whether a lane is a lane is a rule nobody driving the studio can predict. The
lane is measured from the room resolution the stamper actually builds
(`WorldBuilder.SpawnRoom`/`WoolFrame`), deliberately not from the protection region projected around
it: the ruling is about the building and the way players walk out of it. The lane begins at the first column
outside the wall, so the column directly in front of the door is in it, and it spans exactly the face's own
columns; a room's frame holds its far edge out, so on a `+x` or `+z` face that first column is the frame's
`MaxX` or `MaxZ` itself. A legacy wool cage with a door per wall keeps the lane on all four faces.

**A building obeys the approach and nothing else in the mask.** The rest of what is kept clear — a spawn's
own margin, a wool room, a stated structure, a stamped column — never turns a building away, because someone
drew that rectangle where it is and a room's margin is not a reason to lose it. The lane is the exception,
and the reason is size: a building is the one prop big enough to close a door's approach entirely.

**And a stroke obeys the stated structures and nothing else** — the mirror of that, and for the mirror
reason. The mask is about things that *stand* on ground: a trunk in a doorway, a boulder inside a spawn's
protection, a house across the lane. A stroke stands on nothing. It replaces one course of finish, and in
front of a door it **is** the lane the approach is being kept clear for, so a road held to the whole mask
stops twenty blocks short of every spawn and tapers away as the approach rect cuts across it — `opus5-slipway`'s
spawn road paved 228 cells, narrowing from seven wide to one and ending twelve blocks from a room it is
authored to reach. What a stroke must still respect is `KeepOut.Structure`: a wall, an iron
cube, and a shape that marked itself `keepClear` — repainting the top course of a town wall or a flight of
stairs is exactly what that word exists to prevent. A stamped column needs no entry in the mask, because the
pass tests the block under its own feet per cell and with no margin (§4), which is the sharper reading of the
same question: the road runs to the wall and stops **at** the wall. The same road now paves 367 cells at its
full width, into the room's own doorstep.

## 4. Strokes — drag a line, replace the finish (`DR-PA`)

A stroke is drawn the way the lasso is: press, trace, release. Where the button comes up is the last point,
which is the whole interaction — there is no separate way to finish and so no way to get stuck mid-draw. The
drag is one point per block of pointer travel, so it is simplified on release to the points at real bends
(the *open* Douglas-Peucker, not the ring simplifier: a stroke has a direction and the ring version would
reorder it).

What is stored is that line and a radius, and nothing else. Every cell within the radius of the nearest
centerline segment takes the stroke's material, **replacing the surface finish beneath it** — a stroke adds
no cell. It is a finish laid over ground that already exists, so it can run over a slope without becoming a
ramp, and a bridge across a void stays the draw phase's job.

**A stroke says whether it claims its ground, and the style does not say it.** The five styles below shape
the *band* — that is a brush, and a brush says nothing about whether the paving is a thing on the board or a
finish on the ground. A gravel tongue over a crag and a road between two spawns can be the same brush at the
same radius. So the document carries one more word, `claimsGround`, and it is **off by default**: a claiming
stroke holds the cells it covers and paint holds none. Everything below about claims and standoffs is a
claiming stroke's; a painted forest floor is ground, and things stand on ground. The word is about holding
ground rather than about walking on it — a protected verge, a crop bed's margin and a road all declare it.

Why the default falls that way is a measurement. `DR-ROAD`'s distances are reasoned about a road — a canopy
closing over one stops it reading as a road through trees — and are meaningless for a smear of dirt; asked of
every stroke, twenty-one of them over a 110 × 220 board left **eleven** plantable cells on the whole map. The
gate was not wrong about roads. It was being asked of the wrong thing, which is why the answer is a word on
the prop rather than a waiver on the gate: a waiver is for a gate that is right and an author deliberately off
the norm, and it would have hidden this for every later board.

**A route's claim holds against the scatter, never against a building.** Strokes are laid first, and a road is
meant to run to a porch or a door — so a house drawn across the pavement stands, its floor takes the ground
inside its walls, and the stroke simply ends where the wall does. What the claim was ever for is the props
above the buildings: a trunk, a rock or tall cover in the middle of the route is still refused, because a
route with a tree in it is not a route.

**A stroke's material is never inside a building (`DR-INSIDE`).** A path may meet a house at the outer ring of its
footprint, and the house owns every block inside it. The `World` station's check
(`WorldChecks.StrokesStayOutOfBuildings`) reads the build record's routes and raises a complaint, with its
coordinates, for every course a route still paves in a column a house claims whose four neighbours that same
house claims too. A course the house's floor wrote over is the house's, and is not the route's.

**A road ends at a place (`DR-END`).** Each end of the line of every route that claims its ground lies on a
column the build record has claimed for an objective, a spawn, a wool room or a building, on a cave mouth, or on
the line of another road. The road's own paving claims the column it ends on, over whatever stood there, so the
check reads every claim the column has held (`WorldProvenance.HeldAt`) and not the last one alone. A cave mouth is a column the `carves` stage emptied up to the ground's top course, so a
tunnel that passes under the end with its roof kept is not one. The `World` station's
`WorldChecks.RoadsEndAtPlaces` raises a complaint for every end that lies on none of them, with its coordinates.
A stroke that does not claim its ground is paint rather than a way, and has no end to answer for. The map's
places are not handed to the build, so a road ending on a place that holds no stamp is named.

**The road reaches further than its pavement: a standoff, stated per prop kind (`DR-ROAD`).** A trunk against
the kerb reads as trees in the road rather than a road through trees, so a tree keeps **three blocks** of
clear ground between its resting cells and the nearest cell a route claims (the author's number). A boulder
keeps no distance and may rest the **outer ring of its footprint on the road, one block deep**, and no deeper:
a rock slightly over a path is fine, a rock in the middle of one is not, and a route two wide or wider stays
passable past it (`PlacedProp.RestsItsEdgeOnRoutes`; the author's ruling). The rule is the kind's, not the
stroke's: `PlacedProp.RouteStandoff` names each kind's distance, `GroundClaims.NearerThan` measures it
(Chebyshev, strictly-nearer-than, so a trunk exactly three off stands), and the seat check refuses a breach — a
trunk too near, a rock deeper than its edge — with the offending cell and the rule id in the drop report, so
`GET /api/rules?rule=DR-ROAD` answers what the census cited. `ClaimRaster.Seat` asks the same of a box: a
boulder's seat may have the route on its outer row or column. Everything else — cover, fluids, buildings — states
zero and may run right up to the pavement.

The single solid band is the boring case; the imperfect paths are the point, and all five of them are the same
distance field with one extra gate (`Geom.StrokeFill`):

- **Solid** — `dist ≤ R`, a clean utility road.
- **Worn** — and a per-cell dice below a coverage threshold: gravel scattered thin, a trail rather than a road.
- **Rough edge** — `R` perturbed by an `Fbm` sample, so the band's outline is organic, not ruled. The same
  operator family as the G142 roughen pass's edge displacement.
- **Stepping stones** — discs sampled at intervals along the centerline's **arc length**, with gaps between:
  the disconnected band, stones across a void.
- **Tapered** — `R` varied along the arc (fat middle, thin ends).

**A stroke may wander, which bends the line itself rather than the band round it.** The drawn points are
smoothed into a curve through them, so a path of four points is four straight-ish runs with rounded corners —
and a path stated that way reads as ruled however its edge is brushed. `wander` draws that curve aside by up to
that many blocks (at most 8): the line is resampled at one block of arc and pushed along its normal, swinging to
one side and then the other every `wanderLength` blocks of path (16 unstated, 4 to 64), each bend a random 55–100%
of the wander with a finer octave of noise over it so no two bends are the same shape. The drift eases in over
the first and last half bend, so a path still starts at the door and ends at the bridge it was drawn to; a point
it must pass through is an end of its own stroke. The drift is laid in the authored frame before the orbit fan,
so every image of the path bends alike, and the line it makes is the one every reader takes —
`Centerline.Of(points, wander, length, seed)`, which the fill paves round, `StrokeRead` walks and the canvas
twin (`geometry/stroke.js`, `strokePath`) draws, with a fixture pinning the two to the same numbers. Nought, the
default, is the line as drawn, and a stroke that does not wander writes no `wander` at all:

```json
{"kind":"stroke","id":"farm-track","points":[[-127,-30],[-104,-24],[-86,-12]],"radius":1.5,
 "wander":3,"wanderLength":14,"claimsGround":true,"pave":{"kind":"solid","id":3,"data":1}}
```

What a style decides is the **band**; what fills it is the stroke's **pave**, and the pave is a full
`TerrainMaterial` — a solid, a cell fabric, a noise ramp, any pattern the painter offers, edited by the same
`MaterialEditor` a theme bucket is. The two are independent, so a worn cobble and a solid cobble are both
sayable, which they were not while the tiling was a mode of the stroke. A cobbled road is now a `CellMaterial`
at a three-block patch size — the same jittered grid the old style tiled by, said in the vocabulary every other
finish already used. It resolves at the symmetry fold the painter uses (`terrain-painting.md` TP21), so the
images of one stroke are paved alike rather than each falling where its own noise falls; the channel's bank
below does the same. A boulder needs neither, being built in its own local frame and turned into place.

Being a *fill* rather than an *outline* is what makes all five possible. An earlier cut made a stroke a
`SketchShape` whose closed ring was rasterized as terrain, and two of these could not be expressed that way
at all — worn and stepping stones gate cells, not a boundary — so they had to be filed rather than built.
Placing the stroke in the pass instead costs nothing and gets them back, because the pass was already writing
cells one at a time.

The **outline** still exists, in `Geom.StrokeOutline`, and does a different job: it is what the canvas strokes to
show where a route runs. The two deliberately differ — an outline cannot draw a gap — so the preview shows
the corridor and the fill decides what within it is paved.

## 5. Boulders — erratics, standing on the ground (`DR-SC`)

A boulder is the first decoration that is genuinely 3-D, and it is the same shape-mask-in-a-box the
objective stampers already build. Seat a `BlockBox` on `SurfaceTop` (via `SurfaceYOver`), then fill the
cells that pass an ellipsoid test — `((x−cx)/rx)² + (y/ry)² ≤ 1`, the squared-distance mask `StampCore`'s
`Inset` and `StampDestroyable`'s `InPlusSection` are the precedent for. The finish is a material and a
micro-mask: stone, andesite, mossy cobble, blackstone — and moss creeping onto the top-lit faces, itself a
tiny `Unit` mask, so the finish carries its own micro-flora. The moss takes a tenth of those faces: mossy
cobblestone reads as rock only as rare specks beside the stone it grows on (the author's ruling).

**What a boulder is, is a glacial erratic** (the author's ruling): a mass a glacier carried and left, large,
rounded but irregular, standing on the ground with weight. That decides its proportion, its seating and its
surface, and each of the three is a separate statement in `BoulderShapes`.

It stands on the ground rather than emerging from it. `BoulderShapes.Bed` is the share of the rock's height
below the surface — **0.30**, so its middle is lifted clear of `y = 0` and only its foot is under. That is
enough that no course shows daylight beneath it and enough to seat it on a bank; sinking the middle to the
surface instead halves the rock and leaves a dome the full width of the thing and a third of its height,
which reads as a knuckle of bedrock rather than as something carried here. The one form that genuinely
emerges is the **outcrop**, and it is the one whose middle stays at the surface. The lift also puts the
widest course a little above the ground, so a rock overhangs its own foot the way a perched erratic does: on
a size-7 round rock, 23 of its 151 footprint columns stand over air, none by more than three courses.

It is big. A rock's `size` is its reach from the middle and runs **2 to 10**, a default of 4 — a rock a
player takes cover behind rather than a stone they step over. At size 7 an erratic fills about 1,100 blocks,
stands **10 courses** over the ground and measures **15 across**; at 10 it is 3,100 blocks, 14 courses and
22 across.

Its silhouette is its own. `BoulderShapes.Of(form, size, seed)` answers three lobes — a main mass, a haunch
at its foot and a shoulder over it, the latter two thrown out on bearings hashed from the rock's own seed —
so the plan outline is a rounded irregular blob and the elevation leans, and two rocks of one form and size
standing near each other are two rocks. `Geom.Blob` fills them: a quadric eroded by a noise field sampled in
the lobe's own frame at a **scale of three blocks**, which weathers the surface into facets. A field that
turns over every block chews the whole surface at once — the result is lumpy rather than eroded whatever the
amplitude, and at the amplitude an angular rock wants it detaches chips: an `angular` rock of size 7 came
out in three pieces with two blocks standing in mid-air at (−308, 10, 48) and (−312, 11, 51).

**A rock reads as a rock by not being made of the field it sits in** (the author's ruling). Tone families are
`TerrainPalette`'s — the unit a pattern is filled from, and what a player reads at a distance — so the
question is asked in families rather than in blocks: a sandstone rock on sand is two different blocks and one
tone, and it has no silhouette at any size. `DR-TONE` complains where every family a boulder is cut from is
one the ground under it already states, which is *built wholly from* the field rather than merely touching
it — a rock keeping one family the ground does not have is a rock however much else it shares.

**A rock does not stand on a face either, and the board says where its faces are.** A surface graded by angle
(`BandAxis.Slope`) is an angle mask: each band claims a span of degrees, the gradient under a cell decides
which one paints it, and the band covering the steepest ground is the board's own statement of where it stopped
calling the ground a meadow. `Materials.CliffAngle` reads that boundary back — under `hold` the last band
carries into the steepest ground, under `handOver` whatever the stack sits over does — and `DR-STEEP` complains
where a boulder's cell is inclined at least that far. The slope is `SurfaceGradient.Degrees` over the surface
the pass seats on, which is the same reading the bands themselves are cut by, so a rule and a band cannot
disagree about one cell. Ground steeper than **45°** is a face whatever the palette states (the author's ruling): a
boulder of any form stated there is declined under the same rule rather than stood on it, with the angle in
the finding, and a palette whose face angle is under 45° keeps its complaint for the ground between the two. Ground the middle band paints is still ground: a rock on the coarse dirt of a gentle
hillside stands, and only the band that means *bare rock face* is complained about. A surface grading by
nothing states no angle and is read at `Materials.DefaultCliffAngle` — 30°, the median of the 34 authored
themes that do state it, which run 18° to 45°.

That boundary is what the tone rule reads the ground through. `Materials.Resting` answers the bands under the
cliff — a depth stack's top course, a slope stack's graded bands short of its face — because nothing rests on
a face and what a board paints there is not what a rock standing on the meadow below meets; `Materials.BlocksOf`
is the whole-tree walk the rock itself is read with. Taking every block a graded theme can produce would read a
cliff as the ground under the rock, and would fire on the very recipe the tone rule recommends.

So the rock a placement naming no recipe is cut from is **stone, cobblestone and andesite** in shards a few
blocks across, stone taking half of them (`BoulderStyle.DefaultRock`, and what the four seeded recipes carry).
Two families, grey stone and cobble, which reads against sand, grass, dirt and red sand, and against any
single clay, since no two clay colours are close. Where the ground is itself grey stone the rock has to go the
other way — a clay, a dark block, a sand — rather than deeper into the grey.

A `BoulderProp` is placed at a cell and carries its own form (round, angular, outcrop, cairn, arceon), size,
rock material, moss flag and seed. Round and angular are the same erratic at two erosion amplitudes. The rock is a
full `TerrainMaterial` like the stroke's pave and the channel's bank, resolved in the boulder's **own frame**
rather than the map's — offsets from its anchor, before it knows where on the map it goes. That is what keeps
a mirrored pair one rock: resolving against map coordinates would give two teams the same shape in different
colours, which is the thing the whole fan exists to prevent. Depth is measured down from the rock's own crust,
so a layer stack reads as a weathered skin over a core rather than as the terrain bands it names anywhere
else, and the moss mask is laid over whatever the material resolved. A boulder is a solid volume standing on
the ground, so where it stands is cover, which is why it is placed rather than scattered.

**Every form is one piece.** `BoulderShapes.Body` answers the blocks of any form, and it keeps only the largest
piece joined face to face (`Geom.BlockPieces.Largest`): a block touching the rock by no face, at an edge or a
corner alone, is a stray and is dropped (the author's ruling), so no form leaves a chip in the air beside it.

**The fifth form is the Arceon boulder, and it is laid on the ground rather than stood on it.** It is the boulder
brush of the Arceon WorldEdit plugin, as `Geom.ArceonBoulder`: the twelve points of an icosahedron, each
non-zero coordinate scaled by its own random factor in 0.75 to 1.25 and the whole turned by one random angle
about the vertical, every triangle split in four twice (`ArceonBoulder.Smoothness`) with each new midpoint
pushed out a little past its two ends' mean distance, then filled by sweeping each triangle and joining every
surface point to the centre. The stream those numbers are drawn from is the prop's seed, so a rock is the same
rock on every export and two seeds are two rocks. Its `size` is the reach the other forms take, and the brush
is drawn at twice it: a size-4 rock is a body about twelve blocks across and some 450 blocks above the
ground, like the plugin's own `size 8`.

The rock's centre stands on the ground course at its cell, so on level ground it shows its upper half as a
lumpy dome. On a slope it is laid at the slope's angle: the climb under the cell is read with the gradient the
paint is banded by (`SurfaceGradient.Rise`, the plane behind `SurfaceGradient.Degrees`), the body is tipped
so its up axis stands square to that plane, at most `ArceonBoulder.SteepestLie`, 45°, and the ground is taken
as the plane through the cell's course at that climb. Every column of the rock reaches down to one course
under the plane (`ArceonBoulder.Bed`) and no deeper, so its underside follows the slope with no gap and its
downhill rim does not stand over the ground; that bed course replaces the ground it lands in. The pass then
seats the laid rock with its cell's own course at the plane's, rather than on the lowest column under it as an
upright form seats, since a laid rock rests lowest on its downhill side. Ground over 45° is a face, and the rock
is declined there like every form (`DR-STEEP`). On a 30° slope a size-4 rock rests in every column it stands
in on the ground's top block, one course into it at most.

A placement carrying its recipe inline, as `POST /api/terrain/prop-preview` takes one in `propJson`:

```json
{"kind":"boulder","id":"slab-1","x":0,"z":0,"seed":7,"style":"arceon-4",
 "styles":{"arceon-4":{"kind":"boulder","form":"arceon","size":4,"mossy":true}}}
```

**A rock is the one prop that stands in water.** A pool or a channel claims every column of its bed and beach
(§7), and a rock stated there seats on the first course over the bed under the still water rather than on the
ground the fluid cut away, and writes through the water as it writes through air: it stands in the race with
the water round it, and its top shows where it is taller than the water is deep. The columns it stands on are
its own afterwards, so a second rock stated on them is refused by the first (`DR-CLAIM`), while the fluid keeps
its claim against everything else — a tree, a house or cover in the water is refused by the channel. A rock
whose foot reaches the beach seats on the lower of the two, the bed, and meets the bank as any rock across a
step meets the higher ground (§2.1).

## 6. Trees — vanilla and copied (`DR-TR`)

The vanilla tree copies Minecraft's own: a trunk of a known height and a canopy of a known profile,
parameterised per species — oak's blob, birch's tall slim crown, spruce's layered cone, acacia's leaning flat
top, jungle's broad canopy, dark oak's two-wide trunk. Each is a parametric template (trunk height, canopy
radius, canopy profile), not a copied schematic, so adding a species that shares a profile adds a row rather
than a code path, and an oak grove is genuinely all most maps need. Every irregularity in it is hash-keyed off
the seed, so a seed always builds the same tree and a map re-exports identically.

**A willow is the seventh species, and the one whose profile is more than a radius table.** Its crown is a
low dome held up by four short arms rising out of the trunk's top. From the dome's widest ring leaves hang in
curtains most of the way to the ground, from every rim column but a fifth of them, each to a hashed course
between the first and four under the trunk's top: a curtain on every column is a block of leaves, and one gap
in five is what reads as strands. Its wood is dark-oak bark under oak leaves, which is what the author's own
willows in the tree showcase are built of, and at its natural 11 blocks it is an 8-course trunk under a dome
ten across.

A `TreeProp` is placed at a cell and names which of the two it is. **The forms are two trees, not two settings
of one**: a template names a **species** (`TreeSpecies`: its wood, its canopy profile, its proportions) and
scales it by height, while a copy names nothing at all and carries its blocks. What a template can say about
itself is exhausted by those two fields, which is why the picker draws seven species cards that differ in
*shape* — a picker whose cards differ only in palette would be claiming the wood decides the silhouette.

Both trees end at one place that turns cells into blocks, so the wood, the no-decay bit every leaf carries and
the all-bark orientation every log carries are decided once. A built tree's wood is scenery rather than a
felled trunk, so each log takes the all-bark variant (`LogAllBark`, bark on all six faces) instead of the pale
end grain an upright log shows where a branch turns; the wood it paints as still reads through the low two
data bits. `TreeTemplate.Build` answers the vanilla tree's wood and leaves from a `TemplateShape`, its canopy a
radius per course from `CanopyProfiles` (profile-as-data, the same seam `BoulderShapes` uses for a rock's
form). A copy is read straight off its own body.

**Two trees are held apart by their blocks, not by their ground.** No block of a tree, trunk or leaf, stands
on a block of another tree or beside one by a face; two blocks meeting only at an edge or a corner pass. Trees
may stand in a group, and each still reads as its own tree, because no crown grows into another and no stamp
writes over another tree's blocks. The rule is `DR-TOUCH` (author's ruling).

The blocks asked are the ones the stamp would write: once every image of the orbit has seated, each cell of
the tree that finds air at its image is looked up, with its six face neighbours, in `TreeClaims`, the book of
every block a standing tree landed. The lookup costs the candidate's own blocks, however many trees stand. A
tree that would touch is declined whole, at every image, and the decline names the standing tree and the block
it would meet. Two images of one orbit are asked against each other as well, except two on one trunk column,
which are one tree on the axis.

The ground a tree holds is the columns its blocks stand in, claimed as `ClaimKind.Tree`. Every later prop
that is not a tree keeps off those columns as it keeps off any claim, and another tree passes over them,
since its blocks are what decide. A trunk can therefore stand under a taller tree's crown where no leaf comes
within a face of it. The seat raster (`POST …/sketch/seats?kind=tree`) answers another tree's columns as free
ground and names `DR-TOUCH` under `unasked`, because the block test needs the candidate's own blocks.

What each tree landed is kept on the build as `DressingPlacement.TreeOutlines`, one outline per distinct
trunk column: its prop and image, its trunk column and every block it wrote. The World station's
`WorldChecks.TreesStandApart` reads them and raises a `DR-TOUCH` complaint for every pair of trees that share
a block or touch by a face, naming both trees and their trunk columns and the block where they meet, so the
rule holds of the world as built and not only of the pass that placed it.

**A tree stands in soil, and grass and the three dirts are what that means.** A tree is a thing that grew
where it is, so the block under its trunk is the one that says so; on stone, gravel, clay or a path's paving a
trunk reads as a model set down rather than as a wood, and no canopy over it repairs that. `DR-ROOT` complains
where the surface block under a placement is not one `DressingPalette.RootsInto` admits, asked of a tree that
**landed** — one the pass turned away is standing nowhere and has nothing to be rooted in — and at the
placement rather than at every image of its orbit.

That is stricter than the flora overlay's own `SoilShare`, which takes sand and clay at a third, and the
difference is deliberate: a dead bush or a cactus in sand is ordinary and a trunk out of it is not. Two questions with two answers — what will *grow* on a surface, and what a tree may be *rooted* in (the
author's ruling).

The fix for it is usually the **paint** rather than the position. A theme whose surface is rock all the way up
gives the pass nowhere to put a tree, so a board that wants a wood states a soil band under it and
`POST …/sketch/seats?kind=tree` then answers where that ground is — the raster refuses every cell without it
under this same id, so a position taken off the mask cannot raise the complaint.

**A copied body's own block states are `DR-FACE`.** A copy is written block for block with the data it was
cut with — that is what makes it a copy rather than a recipe — so a block whose data *is* a direction has to
point at something the body actually holds. A vine states every side it clings to at once, so a side naming
air is a curtain hanging on nothing, and a pair of *opposite* sides is that same fault seen from the front: a
vine with two faces in one block. A vine under another naming the same side is held by it, which is how a
curtain hangs past the leaf it started on, so only the run that reaches nothing is named. A copy that gives
every vine a face-pair — 5 (north|south) or 10 (west|east) — so that whichever side the leaf is on is always
among them carries the fault in every vine, and the pair protects nothing from the orbit:
`BlockGeometry.Turned` maps each set bit through the image's transform and rebuilds the mask, so a single face
survives a mirror or a quarter-turn without a second bit to protect it. The rule is asked once
per body, since a board draws the same tree thirty times and the fault is in the recipe.

**`copied` means cut out of a world, and the library files nothing else under it.** A `template` tree is
built from two blocks — the species' log and its leaf — so anything else a real tree has (a vine on the crown,
a bush at the foot) and anything that is not a tree at all has nowhere to go but a copied body, which is the
one recipe carrying an arbitrary `[x, y, z, id, data]`. Measured over the 81 copied bodies in
`pgm-studio-mapgen/specs`: 44 are genuinely cut from a world, logs and leaves only; 37 are hand-written, and 27
of those carry a block the generative forms cannot emit. The library takes no hand-built prop (the author's
ruling), so it records each copied row's cut — the world, the foot there, the time — and refuses a `copied`
save without one (`DR-COPY`, `docs/tools/library.md`); no second form word takes the hand-written bodies.

**A map's registry keeps the cut a copied tree was pulled with.** A pull carries the library row's cut into the
recipe as `cut`, `{world, x, y, z, at}`, beside its `builder`, so a copied tree in a map is one the library can
name. The cut is carried, never checked against the library: the export has no database, and a map built next
year builds from what its document holds.

**A body that names no cut is a schematic, not a copied tree.** A map builds whatever prop it needs, and the
library's ruling is the library's alone, so a map's `styles` takes a hand-built body and marks it as one. A
recipe `{"kind":"tree","form":"copied","body":…}` stating no `cut` is read as `{"kind":"schematic","body":…}`,
its `builder` kept and the tree knobs a copy never reads dropped, and every tree placement wearing it becomes a
schematic placement. A write stores it in that shape, and `M0097` carried every stored layout, refinement and
recorded document into it: a stored copied recipe whose body is a cut library row's — the same blocks at the same
offsets, or the same once the planks are left out and each is moved to its own lowest corner — was given that
row's cut and stayed a tree, and every other became a schematic.

**A schematic is stamped as it is, the way a copied tree is.** `SchematicStyle` carries the `body` and the
`builder`, nothing else; `SchematicProp` carries `x`, `z`, a seed and its `style` key. The stamp is the copied
tree's own (`Decorator.Stamped`): the foot course rests on the ground and is asked about ground, protection,
claims and roads like any point prop's, leaves take the no-decay bit, a facing turns with the orbit, and it
stands three blocks off a road as a tree does. Three tree rules do not reach it: it is not asked to stand in
soil (`DR-ROOT`), it is not held a block apart from the trees' own blocks (`DR-TOUCH`), and the foliage
render does not read it, since each of those is about a trunk and a crown. `DR-FACE` does reach it, since a vine side with nothing
behind it falls off a schematic as off a tree. Its builder is credited as the original builder of the
schematics (`DressingPlacement.SchematicBuilders`, `sketch-world-export.md` §4a).

```json
{"kind":"schematic","id":"cart-1","x":4,"z":-6,"seed":1,"style":"schematic-3",
 "styles":{"schematic-3":{"kind":"schematic",
   "body":[[0,0,0,5,0],[1,0,0,5,0],[0,1,0,85,0]],"builder":"rockymine"}}}
```

**The second tree is copied, and it decides nothing about its own shape.** A `TreeForm.Copied` recipe carries
a `body` — every block of a tree an author built, as `[x, y, z, id, data]` offsets from its foot, the lowest
log, which stands at the origin. The stamp writes it block for block: the foot lands on the ground the way a
template's trunk does, the cells at the foot's course are the ones that rest and are asked about ground,
protection, claims and roads like any other prop's, and the crown overhangs whatever it overhangs. Two things
are the stamp's rather than the body's. Every leaf takes the no-decay bit and loses the game's own check bit,
so a crown stands however the source world happened to save it; and a block with a direction in its data
turns with the body round the symmetry — a log laid along x lies along z on a quarter-turned image, a stair
keeps climbing toward the same side of the tree it was cut from (`BlockGeometry.Turned`), and a mirror sends
a facing to its opposite. Everything else — a slab branch, a wool bough, a fence — is written as it was cut.
The crown's reach for the foliage render is measured on the leaf blocks alone, so a copied tree whose
branches are carpentry still answers a radius. `tree-corpus.md` says where the bodies come from.

**A copied tree names who built it, and a map it stands on credits them.** A cut can record the tree's
builder (`docs/tools/library.md`), and a pull carries it into the map's recipe as `builder`, a Minecraft name.
The dressing pass reports the builder of every copied tree that lands (`DressingPlacement.TreeBuilders`), each
once, and the export writes them into `map.xml` as the original builders of the copied trees (`sketch-world-export.md`
§4a). A tree declined everywhere is not in the map and credits nobody.

A placement carrying its recipe inline, as `POST /api/terrain/prop-preview` takes one in `propJson`:

```json
{"kind":"tree","id":"oak-1","x":0,"z":0,"seed":1,"style":"tiny-oak-1",
 "styles":{"tiny-oak-1":{"kind":"tree","form":"copied",
   "body":[[0,0,0,17,12],[0,1,0,17,12],[0,2,0,18,4]],"builder":"rockymine"}}}
```

A grove is therefore a handful of trees an author placed rather than a density field, and that is the
intended trade: a forest that clumps by itself is quicker to get and impossible to aim, and a treeline
across a lane is exactly the thing worth aiming.

**A placement is a position; what stands there is a recipe named once.** A `TreeProp` carries `x`, `z`, a seed
and a `style` key into the dressing document's registry; the `TreeStyle` under that key carries the form and
every knob above. A `BoulderProp` and a `HouseProp` reference the same way. A grove of forty oaks is therefore
forty positions and one recipe, and retuning that recipe retunes the grove — which is what a stand of trees is,
against forty separately-tuned trees that happen to match. `docs/tools/sketch.md` states the registry.

The crown described above is the intent; `tree-corpus.md` is the measured record of what the code builds,
against 75 hand-built trees. It reports the gap — the cluster seated beyond its own branch tip, the missing
tiers — and the thresholds a generated crown can be gated on. It reads the wood the same way, with the
foliage disregarded: a generated limb leaves the trunk at 41° off vertical where an author's leaves at 59°,
and reaches half as far relative to its own trunk; the wood carries half again as many neighbours per block
as an author's and barely thins on the way out. It also locates why generated twigs come apart — a swept ball
between radius 0.5 and 0.866 can fill no cell at all.

### 6.1 Read as a point, not a mass

The category render (`TopDownRender`, §9 below and `docs/world-scan/block-palette.md`) paints
every leaf and log cell it finds, so a wood reads as one irregular violet mass whose internal structure means
nothing: two crowns that touch become one blob, and the tree count — the measure that actually decides whether
a board reads as wooded or as buried — cannot be read off it. A tree is authored as **one prop at one
coordinate**; the isolated `--subject foliage` image can draw exactly that instead of re-deriving a silhouette
from the blocks the build wrote, because the question that layer answers is about the trees themselves rather
than the cover a player crouches behind.

`DressingScope.TreeFootprints` reads every `TreeProp` off the dressing document, fanned across the map's
symmetry the same way every other footprint here is, and pairs each anchor with `Decorator.CanopyRadius(tree)`
— the farthest a leaf cell of the **same deterministic build** (`TreeTemplate.Build`, or the copied body
itself) stands from the trunk, horizontally. This is the **measured** figure, read off the crown's own
geometry before any world exists rather than a species-nominal number: a tree is deterministic and RNG-free
(§2), so the shape `CanopyRadius` measures is exactly the shape the stamp goes on to write, and a taller tree
of the same species answers with a larger radius rather than a fixed one. `TopDownRender`'s `--subject foliage`
picture then plots each point as a circle grown to that radius, softly tinted so overlapping crowns build up
visibly denser rather than fusing into one shape, with a solid one-block trunk mark on top of every one so a
cluster stays countable even where its circles merge.

**This is a mode of the isolated foliage layer, not a second renderer.** The combined view still paints the
mass, and rightly: a player's cover is the leaves, not the centres, so the question the combined picture
answers is unaffected by any of this. Only `--subject foliage` switches, and only when it is given the points to
plot. The points come from the **dressing document** alone — a tree's crown is a pure function of its own
fields and seed, so no built world is needed to measure it — never from `WorldProvenance`, which carries no
tree claim at all and was never meant to (§8's provenance paragraph, and its own docstring, say why: a log and
a leaf already answer the material question a Ground/Structure claim exists to correct, so a tree has nothing
for provenance to fix). A **scanned** world has neither a dressing document nor a build-time provenance record,
so the isolated foliage layer has no points to plot there; it falls back to the leaf/log mass it has always
painted, stated on the console rather than silently substituted, which is the same shape of answer §8's
provenance state gives when a region carries no sidecar. `PgmStudio.RoundTrip --topdown --subject foliage`
takes an optional `--dressing <layout.json>` naming the document a bare region directory cannot otherwise
reach, and falls back to the mass without one.

## 7. Fluid — channels and pools of water or lava (`DR-WA`)

A channel begins exactly where the §4 stroke does — a dragged centerline and a radius, the same swept-disc
band (`Geom.FluidBed` reuses `Centerline.Of` and `Polyline`'s distance field). What makes a fluid its own
tool is that it **cannot drape on the surface** the way gravel can: water laid on a slope reads as blue paint.
A fluid has to sit in a **carved bed** and fill to a **level plane**, so it is the one prop that takes the
ground *out* rather than standing on it.

**The bed is filled with water or with lava, and `fluid` says which.** Everything else about the prop is the
same either way — the carve, the line, the bowl, the bank and the beach — and lava is written as stationary
lava, so it stays in the bed it was given. The two are not the same to a player: water is swum and lava is
not entered at all, so the walk reads a run of lava as a prop's volume rather than as ground (`WorldColumns.ForWalk`)
— neither its top nor the bed under it is a place to stand, where water stays ground at twice the walk, and
the water a walk swims is every column the world tops with it, whichever shape put it there. Lava
sets fire to what burns beside it, so a timber deck, a tree or a grass bank against a lava bed is the author's
to keep clear. Unstated, `fluid` is `water`.

**A body of water or lava is drawn one of three ways, and `shape` says which its points mean.** A `channel` strokes them
as a centerline and takes its width from `radius` — a canal, a river, a moat. A `pool` closes them into a ring
and fills it, corners and all: a harbour, a lake, the shape a stroked line cannot make however wide it is
drawn. A `basin` closes them into a ring too, and cuts nothing: it is the third way because the ground does
the drawing, and it has its own account below. The bowl is the same law either way and only the distance it is measured along
differs, which is the argument for one prop rather than two: a channel's bowl deepens away from its
centerline, a pool's inward from its shore, and on a pool `radius` is read as that **shelf** — how far in the
bed takes to reach full depth, so a harbour shallows against its quays rather than dropping to a trench at the
wall. `edge` wobbles either boundary by a value field, so a lake is not a ruled polygon.

The carve is a shallow U — deepest on the centerline, rising to a single block at the band's edge — so the
fill sits in a bowl rather than a walled trench. `FluidBed` yields a depth per cell from that parabolic law;
the dressing pass (`Decorator.PlaceFluid`) turns each depth into a cut against the surface the cell actually
crosses. The fill stands at a **line**, and where that line comes from decides what the carve may touch.

**Derived** — the default — a pool's line is the lowest surface it crosses, and a channel's steps down its run
in **reaches** (§7.1): the channel flows from its first point to its last, each block of its run takes the
lowest surface beside it, and the line holds level, never climbs and steps down wherever holding would stand
the fluid over that surface — the law a Terraform River's water holds, through the same function
(`Reaches.Floors`). That is what keeps the fluid from floating: every column's surface is at or above its
line, so the pass fills from just above the bed floor up to the line with the stationary fluid and cuts any
bank *above* the line back to air, leaving the channel open. Where one reach falls into the next, the air over
the lower reach is the fall and not a hole, so `DR-DRY` passes over it. The
carve then **only ever touches existing terrain**: it never rises past a column's old surface and skips any
column the surface map does not carry, so a channel dug across a hollow keeps the hollow and one dug over a
stamp leaves the stamp — the same exclusion a stroke respects.

**Stated** — `level`, a world Y — the line is that Y and the fill reaches it whatever the column beneath is
doing. **A basin is a low floor and not a hole**, because the pass skips any column the surface map does not
carry: a subtract takes the whole column out and leaves nothing to fill, so a harbour is drawn as an override
add laying a floor at the depth the fluid is meant to reach down to, inside the shore's own footprint. That is
the only way a basin holds a fluid: ground dug out in the sketch has no surface up at the line
for a derived line to find, so the lowest surface the channel crosses *is* the basin floor and filling to it
puts nothing in the hole. A lake, a harbour, the water a ship floats on can only be stated. What the author
owns then is the **rim**: the fluid rises to the line inside the prop's own footprint and nowhere else — the pass
never floods outward looking for a wall — so a line above the surrounding ground stands as a wall of it
rather than spilling, which is visible the moment it is exported. The bed floor is laid only where terrain
already stood, so a stated line over a basin already deeper than `level − depth` leaves the basin's own floor
alone instead of hanging a shelf in it.

**A basin fills the hollow inside its ring and cuts nothing.** It states its `level` — the reader refuses one
that does not (`DR-DOC`), a basin having no derived line to fall back on — and every column inside the ring
whose ground stands lower than that line takes the fluid from its own surface up to it, while every column at
or above the line is left exactly as it stood: the rim, an island, a dry shore. So the ground draws the
shoreline and the ring only bounds it, which is what lets a ring be drawn loose round a hollow the sketch dug
rather than traced along the contour the water will stand at. `radius` and `depth` are not read, since there is
no bowl to cut; the bank is laid on the floor the fluid covers, and the beach is measured out from the fluid
itself rather than from the ring (`FluidBed.BasinShoreCells`), so both follow the hollow's own edge. Low ground
the ring stops short of leaves the fluid standing against air, which `DR-DRY` names as a wall with the ring as
the thing to widen.

**The water a sketch's modifier stack made is flooded through the same routine, one bed at a time.** The pass is
handed a `StackedWater`: each wet cell with the height its surface stands at and the modifier whose water it is, the
bed material each modifier states, and the lowest floor of the board's ground. The cells of a modifier that states a
`bed_material` are flooded as a basin whose bank is that material, so the floor they cover and their beach are laid
with it; every other modifier's cells are flooded together on the default bank. The same pass then pours the water
off the ground: a wet column with a side that has no ground in the surface map lays flowing water (data 8, falling)
into the cell past it, from the block under its surface down through air to the floor, stopping on any block that
is not air. This is the one place the pass gives the void a fall; a prop's fluid still meets it as the wall
`DR-DRY` passes over, and the falling cells are claimed by nothing. `docs/tools/sketch.md` states it from the
modifier's side.

**A fluid fills round what stands in it and never cuts under it.** The two halves of the pass are different
acts on a column something else keeps clear: carving takes that thing's own ground out from beneath it, which
is what a keep-out is for, while filling puts the fluid in the air beside a hull or a pier — and a harbour dry
under the ship floating in it is not a harbour. So a kept column is filled and never cut, its bed floor is
not laid and it claims nothing; and above any column's own surface the pass writes only into air, so the
fluid goes round a hull, a mast or a stamp rather than through it.

**A kept column the fill leaves dry is ground, and `DR-HELD` says so.** Filling reaches only up to the line,
and a derived line stands no higher than the lowest surface beside it, so a channel across a door's approach on level
ground puts no fluid on the approach at all: the bed there is the ground as it stood. Such a column is not
the channel's in the placement record, so the claims raster, the heightmap text and the fluid count all read
it as the ground it is, and `DR-HELD` — a complaint — counts the dry columns and names the first and what
keeps it clear. Moving the channel off the kept ground, or stating a `level` above it, is what puts the fluid there.

Like every prop, a channel is **fanned across the symmetry orbit**, so both teams get the same fluid from the
same side; a stated line is the same Y at every image, a level plane being level in all of them, and a derived
one is each image's own reaches over its own ground — one line for the whole run where the symmetry carries the
channel onto itself run backwards (§7.1).

The fluid meets the land through a **beach**. The shore is its own pass — the band *outside* the fluid, out to
a width that wanders with a noise field and drops to nothing in places, so the fluid meets the grass directly
in some stretches and spreads into a flat in others (`FluidBed.ShoreCells`). Both the beach and the bed floor
are laid with the channel's **bank**, and the bank is not a block but a full **`TerrainMaterial`** — a solid, or
by default a cellular voronoi of gravel, coarse dirt and sand, the same pattern the painter tiles
and edited by the same `MaterialEditor`. So the floor the shallows show through and the shore the fluid meets
read as one ground, drawn from one palette.

Channels take a **form**, and it drives both the fluid and the land. The three laws live in `FluidBed`, which
cuts the bed and the beach together so they cannot disagree. A clean-banked **canal** holds a uniform width. A
**natural** edge wobbles its width off the nominal by a value field (± the *bank roughness* knob, in blocks). A
**stream beads**: its width runs a rectified sine along the *arc* — pinching to half the radius and swelling
back to it on a fixed beat, never wider than the nominal — so it narrows and widens down its length into a
string of riffles rather than tapering once, and it runs shallower throughout. The **shore** rides just outside the fluid's edge — a beach cell's inner
edge *is* the fluid's, so the bank hugs the fluid whatever shape it takes. Its width is read along the channel's
**arc**, not the plan grid, so at a point down the run both banks take the same width and the beach stays
symmetric about the fluid, widening into a flat here and closing to nothing there *along* the channel rather than
drifting onto one bank the way a plain spatial field does on a bend (the prototype's `shoreWidth` sampled the
grid; carrying it to the arc is the one deliberate departure, and it is what makes the beach fit the fluid). A
**beach edge** toggle switches that wander off for a clean, even band of the full width the whole way. The carve leans toward the **G32-C** elevation
pass rather than depending on it: the bed is negative terrain laid straight into the realized world, so a
channel works on the flat layouts the sketch tool builds today and will read as a cut valley once that pass
gives a layout its heights.

**A pool drawn across a slope digs a pit, and that is `DR-BANK`.** A pool's derived line is the lowest surface
it crosses, and a channel's never climbs, so a channel drawn uphill holds its first reach's line the whole way
and a pool holds its lowest: every bed column standing above it is emptied down to it — and while `depth` says how far
*under* the line the bed goes, nothing says how far *over* it the carve may reach. `opus5-mootgate`'s mere is
two deep by its own word and came out as a five-course vertical wall: grass at y16 on every side, water at y11,
no shore at all. The finding measures the tallest bank the carve cut against the depth that was stated, and
names the cell and the two courses, because a wall is read by standing at the bottom of it. The answers are to
draw the body inside ground that is already level, or to state a `level` and let the fluid fill the hollow
there is instead of making one.

**A fluid standing against a hole is `DR-DRY`.** The bed a pool carves is the pool's own statement about the
lake; the hollow it sits in is very often somebody else's — a Hollow, a shape's floor — and where that
hollow reaches further than the bed does, the extra is excavated and never filled: a trench as deep as the
fluid is, running alongside it. `opus5-scarrow-delph`'s tarn is the case. Its Hollow `pan` digs
z −8…7 down to y4 and the fluid prop fills z −7…6, so both end rows stand four courses of open air against the
water for the lake's whole length, and nothing said so. The test is the line's own course at each of a
wet cell's four neighbours: air there is a fault, **unless the neighbour has no terrain column at all**. That
exception is the whole of the rule's judgement and it is the author's — a pool reaching the board's own edge
meets the void, and a wall of water or lava at the world's rim is what a coast is.

**The pass does not widen the bed to meet the hollow, and that is the ruling** (author). A radius is what the
author said the fluid is, and reading the terrain back to overrule it would have the tool decide how much of a
board is under a fluid — the same overreach as routing a road the author drew. So the band stays the document's
and the two complaints are the whole answer: `DR-DRY` names the open columns with a first coordinate and says
what to do about them — widen the pool onto the ground that was dug for it, or stop digging it there — and
`DR-BANK` names the other direction. Neither needs a person to act on: the open count falls as the radius
grows, and `PATCH /map/{slug}/sketch/props/{propId}` is what changes it.

**Still to come (`G169`).** The reads that take a channel from "a filled cut" to "water that looks like
water," and the closed form: **depth shading** warped off-centre so one bank runs deeper than the other; an
**irregular shoreline** whose width wanders to zero in places; a **voronoi-patterned** bed and shore (sand,
pale gravel, coarse dirt) showing through the shallows; **reeds** on the bank, the half of edge life the §3
flora overlay does not grow yet (its lily pads float on open water, §3) — on a water fill only, since a lava
bed grows none; and **ponds** — the closed
version, an organic basin (the §5 boulder blob read concave), scattered onto low ground and joined to channels
into one watershed on a single line.

### 7.1 Routes and water on ground that is not flat

Both stroke tools in the dressing stage were built against a flat plane, and this settles what each of them owes
ground that is not.

A **path** is a finish laid over ground that already exists, so it drapes over a slope and can run wherever it
is drawn. That is **settled as correct**: a path repaints the top block of each column and adds no cell, which
is what lets a road cross a slope without becoming a ramp. Two operations that would make it obey the terrain
were built in the prototype and measured, and both were declined. **Routing** turns a drawn line into a shortest
path whose cost counts climbing far more than distance — over a board with a ridge across it and one pass
through, a straight line climbs 14 blocks and tops out at y21 where the routed line climbs **0** and tops out at
y7. **Grading** cuts and fills a corridor so its surface never steps more than one block along its length; on
the same board terraced at a three-block step, the drawn line's worst step is 3 and grading takes it to 1. Both
work, and both decide where the author's road goes, which is the tool overruling the person. Terrain a route
*emits* is the draw phase's polyline shape and the erected modes instead, and a polyline whose own height
varies along its length states `anchor_heights` one to one with its drawn points (`docs/tools/sketch.md`).

**Water** is the half that has to obey the ground rather than sit on it. A channel the author draws as a line
is held to the law a river holds, wherever it is drawn: the Terraform River modifier cuts a bed that never
climbs (`docs/tools/sketch.md`), and the dressing fluid prop's derived line follows the same `Reaches.Floors`.
Both flow from the line's first point to its last, take at each block of the run the lowest ground beside it,
and hold their water level in a reach until it drops two blocks or more after ten of reach, or sooner wherever
holding would stand the water over that ground. A single water line becomes a chain of pools, which is what a
stream down a hillside actually looks like and what one lowest-surface line cannot express once the ground has
relief. A prop's line sits flush with the lowest surface beside it, so on ground falling a block every few its
reaches step a block at a time; a River's bed lies `depth` under that ground with `water` in it, and the
difference is the slack that lets it hold a reach.

**Water that finds its own way is the half still to come (`G169`).** Steepest descent from a source stops at the
first cell with no lower neighbour, and a grained surface is full of one-block pits: measured, the descent
stopped after **2 cells**. Water routed on a **depression-filled** copy of the surface, where every basin has
been raised to the level of its lowest outlet, always has a strictly-non-climbing path to the edge of the land;
the same run then covers **65 cells** and holds **14 distinct levels**. The filled copy is only ever for
routing — a pit an author dug is theirs to keep, and the carve goes into the real surface — and a cell the fill
had to raise sits below its own way out, which is the definition of a pond and where a routed channel *ends*,
alongside the map edge.

There is one case where all of that has to be given up, and it is the common one. **A river on the mirror axis
cannot both fall and be fair.** A half-turn, or a mirror the river crosses, reverses the direction of flow, so a
bed that descends from north to south descends from south to north in its own image, and the two cannot both
be the built surface. On the axis a river is therefore a **canal** — one water level for the whole run, a bed
the same shape read from either end — which is what a river down the middle of a competitive map has always
had to be. The case is a line some image of the symmetry carries onto itself run backwards, its points drawn as
their own images (`Symmetry.Reverses`, `MaskArea.RunsBothWays`): a River on one cuts its bed to one level under
the lowest ground anywhere along it, and a fluid channel on one fills every image to the lowest surface it
crosses. A river lying *along* a mirror is its own image run the same way and still falls. Falling water
belongs to the flanks, where it is authored once and fanned like everything else.

## 8. Buildings — a rectangle and a shell (`DR-HO`)

A building is dressing that already had a stamper. The shell a wool cage and a spawn cube are raised in is a
`HouseStyle` over a footprint (`structures.md` §7), and nothing in that stamper knows or cares where the
footprint came from — so a **drawn rectangle** is as good an origin as a plan piece, and a house becomes the
sixth prop.

**A room's building is a house of this kind.** A spawn's and a wool's `house` is wings in the `AuthoredWing` shape
a dressed house is drawn in, and a style it may state of its own; both reach the stamper through one
`BuildingPlan`; both are held to one least span (`RoomFrames.MinFootprintSpan`, `WX2`/`HP2`) and one joint model
(`WingJoints`); and both are drawn in one ink wherever they appear, so a house dressed onto the ground and a
shell raised on a spawn read as one kind of thing. What a room adds is what being played through asks for — a
pad, monuments, chests and an entry contract, all laid in its first wing — and when it is stamped: **before** the
painter rather than after it with the rest of the dressing (`structures.md` §1).

One thing still differs by where a footprint came from, and it is the **ceiling**. A prop is capped at
`MaxFootprint` covered cells; a room's building is bounded by the region it stands on (`WX12`) and capped at
20×20 by `ST9`. Whether those should be one number is the author's, and until it is answered the two are
stated apart rather than quietly averaged.

**The geometry is a third interaction.** A point is a click and an outline is a trace; a building is a
press-drag-release rectangle, because a footprint is what the stamper takes and a stamper takes a box. It is
stored as its **two opposite corners**, which is what lets the fan mirror it as the shape it is: a rectangle
turned through ninety degrees is a rectangle whose width and depth have swapped, and taking two corners round
the orbit says that without the stamp being told it happened. The **door turns with it** — an edge is a
direction, so it goes round the orbit the way an offset does (`DressingSymmetry.TurnEdge`). Fanning the
rectangle alone would put a copy on the far side of the map with its door still on the same compass side, so a
mirrored pair would face the same way and one team would walk out toward the other's half.

**The door lands on the image's matching column, not merely on the image's wall.** It is fitted by the room
stamper's own `HouseStamper.Fit`: centred on the plan's side, clear of both corner posts, and where the run
cannot centre it exactly the spare block is taken from a hand rather than from the low coordinate — the right
hand seen from inside, the left on an image the orbit reflects (`DressingSymmetry.Reflects`). A rotation
carries a hand onto the same hand and a coordinate onto the opposite end, so a door seated by coordinate
would stand a block off on the turned copy; seated by hand, a placed house and its image stand on the same
columns, door included.

**It obeys one part of the keep-out mask, the approach, and never joins the mask itself.** A building is not
generated the way a flora field is: someone drew this rectangle here, and a spawn's own margin is not a reason
to lose it. A door's approach is the exception, because a building is the one prop big enough to close a lane
entirely (§3.1); the decline is reported like every other, so nothing is dropped silently.
Its cells do join the pass's running claim, which is a different mechanism entirely — the rule that keeps grass
from growing through the walls, exactly as a route's cells claim the road. In the ordering that puts buildings
after strokes and before the props that scatter around them — and a route's own claim is the one a building
does not check, because a road is meant to run to a porch (§4): a house collides with a fluid or with another
house, never with pavement.

**What it claims is what it stamps, grown one block outward.** Every other placement already reserves ground
around itself — a goal keeps props off its standoff, a door keeps its approach open, a tree stands three
blocks off the road — and a building used to claim the *wall* rectangles alone, so a verge overhung ground the
pass believed free and the next prop seated under it. The claim is the extent the stamp writes, eaves
included, plus a block of ring; what a placement is **tested** against is the stamped extent rather than the
ring, so the ring is spent once between a pair and two buildings end up with one block of clear ground between
them rather than two. A trunk near enough to drop its crown through a roof is refused as `DR-CLAIM`, and the
owner a later decline names is the ground the building really holds.

What it does need is ground, and that is physics rather than policy: it seats on the **lowest** column of its
own footprint, one course down, so it settles into a slope instead of standing on stilts over the low side.
That seat is why the ground is required under **every** cell of the footprint and not merely under one:
a plan with one cell on land and ten over void would seat on that one and hang off the rest, and nothing else
covers it — the passage walk reads the bands *outside* the footprint, and the excavation skips a missing
column rather than refusing it. Half a building on solid ground is worse than none, so the first bare column
declines the whole prop as `DR-SITE` and the finding names that column.

**And that seat is why the site has to be level enough (`DR-SLOPE`).** Seating on the lowest column means
the terrain standing over that floor runs through the rooms, so the pass carves it out — every footprint
column is cleared from the floor's own course up to its old surface, and the ground outside the walls keeps
its height. That is what lets a house dig into a hillside instead of standing on a plinth, and it has a
limit: where the ground rises across the footprint by as much as the building itself stands — its wall
courses plus the rise of its roof — the uphill side is under the ground beside it *roof and all*, and what
was built is a house nobody can see. The threshold is the style's own height rather than a constant, so a
two-storey barn may stand on a bank a cottage may not.

The failure was generated for real, on `pgm-studio-mapgen`'s `opus5-ravensmere`: four of five houses sited
on rolling downs came out on footprints spanning 8 to 13 courses of relief, and one of them landed inside a
crevasse — declined by nothing, because every cell had ground under it. The fix at the authoring end is the
same one an objective's ground gets: a Level modifier under the footprint, which states the plateau
rather than hoping for one.

**And what the seat digs out is reported (`DR-DIG`).** Nothing bounds the carve: the floor is taken off the
lowest column alone, so a footprint whose lowest cell sits in a pit takes that pit's whole depth out of every
other column, and the building stands in the hole it dug. `DR-SLOPE` reads the same rise against the
building's height, so a shell tall enough to afford it digs in silence without a second reading. `Excavate`
counts what it removes as it removes it, and a building whose deepest carve at any one column is more than
**three blocks** (`DressingRules.SettleDepth`) raises a complaint naming the floor's course, the deepest
carve and its column, the columns carved and the blocks of ground removed — once for the orbit, at the image
that dug deepest. Up to three blocks is a house settling into a slope and is silent; past three the house is
probably submerged (author). It does not refuse: the building is in the world and the complaint is the
number to move it on.

**It must leave a way past itself (`DR-PASS`).** Beside a building there must be **eight blocks** of passable
ground along the whole run of **every** one of its four sides. The eight are counted from **what the building
stamps, not from its walls**: a roof oversails its wall by at least one block whatever the style says
(`HouseStamper.StampedCells`), and the blocks a player has to walk under are the ones that were written, so
the band starts where the building physically stops. It is the same extent the claim test and the route
crossing already read, which is what keeps one account of how much ground a building takes. The band runs
along the **walls** rather than along the stamp, because an eave may oversail the void at a coast and a column
the building does not stand on says nothing about the ground beside it.

Every side is asked, and that is the load-bearing half. **The lane a building stands in is the ground players
arrive on, not a way round the thing blocking them** (the author's ruling): a house eleven blocks wide in a
fifteen-block lane, a block of ground either side and forty blocks of lane running on ahead, corks that lane
as surely as one built wall to wall. Asking one side let it through on the strength of the corridor it was
blocking.

A side the ground stops **flush** against — no ground at all at the first step off the stamp — is the map's own
edge or a hole in it, and a building may stand against one: a coast house is a house. It may not stand against
two facing each other (`DR-SPAN`), which is a building spanning the land rather than one seated at its edge,
and is what a house across the full width of a land leg reads as. Half a side over a hole is a broken passage rather than a
coast, and is the fault.

**The passage is owed round a group of buildings, not round each one.** Buildings standing within a passage
of each other — the eight, plus the block of ring a building holds past its stamp — are one block of
buildings, and the eight is asked round what they make together. A player walks *round* a village rather than
between every pair of its houses, so the ground inside one is the claim ring's to keep and nothing else's:
the floor between two houses in a street is `DR-CLAIM`'s, which is **three blocks between their walls**. The
grouping is transitive, and at one block further apart than the reach each building clears the passage on its
own, so there is no gap between two buildings the rule has no reading of. The ring a group holds past its own
stamp is a way past it, since a ring is held so that nothing *seats* under an eave rather than so that nobody
passes.

Passable means terrain with nothing *built* on it: a road or a channel alongside the wall still counts as a
way past, a building outside this one's group does not.

**It is a complaint, not a decline** (the author's ruling): the building is in the exported world, standing
where it was put. Where a building stands is something an author or an agent moves, and a board that loses
its houses silently is harder to fix than one that says which of them is crowding a lane. Raised once for the
whole orbit, like every other verdict here.

The arithmetic is what an author feels. A lane **15 blocks** across takes a building **7 across including its
eaves** — a 5-block wall footprint, which is exactly `DR-SIZE`'s floor — and only hugged to one wall; nothing
stands in the middle of it. Two buildings that are *not* one block of buildings need **eleven blocks between
their walls**: eight of passage, an eave each, and the block of ring the first one holds. Two that are need
**three**, which is the ring alone. On `example-3`, a board whose lanes are all fifteen wide, **1,072 of the
4,510 sites** a lone 5×5 building can seat on leave a passage, and the largest square that fits anywhere on it
is **15×15**.

**It may end a road but never stand across one (`DR-CROSS`).** A road is meant to run to a porch or a door,
so a building taking the ground a road covers is ordinary: the road ends at its wall and the building wins the
cell (the author's ruling, and why a building checks every claim but `ClaimKind.Route`). A building the road
carries on **past** is the other thing entirely — what was one way through the board becomes two dead ends
facing a wall, and every other gate answers 200 because the ground beside it is wide and the objectives still
connect by some other way.

The two are told apart by **what is left of the paving once the footprint is out of it**: one run of road is
an end, two or more is a crossing (`RouteCrossing`). The count is taken **before and after** rather than
against one, because a stroke's own coverage leaves cells out — a worn road is holes by design and a
stepping-stone crossing is nothing but holes — so what fires is the building *adding* a break. For the same
reason two paved cells within two blocks of each other count as one run. Only a stroke the author marked a
**route** is a way; paint laid to change a finish is ground, and a building on it is a building on grass.

Measured over the thirty-two boards `pgm-studio-mapgen` has built: **7 of 122** buildings stand across a
route, on five boards, and **3** sit at the end of one and stand.

**It must not close a way the board is played along (`DR-WAY`).** `DR-PASS` is local: it asks whether there
is ground beside the building, and a building can leave eight clear blocks on every side and still cork the
one leg the map is walked down, because the ground it leaves open is not ground a player can reach — a house
sealing a spawn room's whole face has open board on the far side of itself and passes.
So the board is walked. Between every pair of the cells the map is **played between** — its spawns, its wool
rooms and monuments, its destroyables, its cores and its capture points — the shortest route over the bare
terrain is taken once, and
the building is then admitted to that board: its whole orbit's footprint comes out of the ground and every
route it stood on is walked again. A pair that had a route and now has none is a way closed. A pair whose
route survives more than **ten blocks** longer is the same fault at a lesser degree — ten is `Walk.Detour`,
how far out of their way a player will go, so a building spending more than that has moved the route rather
than been walked past. Either way the whole prop is declined.

Three things make it cheap enough to ask of every building. The walk is over the **terrain surface**, one
place a column, which is the ground a building is planted on and the ground a route between objectives runs
over. A candidate standing on **no current route** changes nothing and is admitted without a second walk —
the shortest way it does not touch is still there at the price it already cost. And the board is read once,
before the first building, rather than per prop.

Props **accumulate**: an admitted footprint stays out of the ground the next candidate is judged on, so two
buildings that each leave a way and together leave none are caught at the second. The declared route strokes
are not part of this reading — a road is judged by `DR-CROSS` above, on whether it ends at the building or
carries on past it — so a stroke is a finish on the ground here and never a way in its own right.

**It carves the slope out of its own rooms.** Seating on the lowest column means that on a hillside or a
Hill the higher ground runs exactly where the rooms will be — and the stamper deliberately never cuts
terrain (air resolved out of a material is a gap left open, never a hole punched), so without a carve the
relief stands inside the house. The building wins the ground it was drawn on, the same rule that keeps a
trunk from rooting in one: before the stamp, every footprint column is cleared from the floor's course up to
its old surface, so the house sinks into the slope with its interior intact. Only the wall plan is carved —
the ground under the eaves is outside the building, and a hill leaning against the wall is the look the seat
rule exists to produce — and a column whose surface carries a stamp is left whole, as everywhere.

**A building is bounded at both ends.** The floor is the stamper's own — three blocks a side, two walls and an
inside — and the ceiling is the prop's: **192 blocks of footprint**, three times the 8×8 shell a wool cage is
stamped in, so a 12×16 or a 14×13 house is buildable and a 20×30 one is not. The unit is deliberately the room
the map is played through. This is scenery a map is dressed with rather than architecture it is built from, and
scenery covering much more than a few of those stops reading as scenery and starts competing with the
objectives for the ground — these are maps of pieces and lanes, not a landscape with a town in it.

The cap is an **area** rather than a side length, so a long low building is as buildable as a square one. It
bounds what a building costs and how much map it covers, and nothing else. **Height is bounded separately, and
by the roof rather than by the prop**: every form's rise is measured over the building's shorter side
(`structures.md` §7.1), which is what stops a 10×60 hall carrying a lean-to sixty courses over its wall. Two
bounds because they are two questions — a cap on area cannot answer the second, and at a steep pitch a square
building of legal area is the taller one.

The ceiling belongs to the **prop** and never to the stamper. A wool cage and a spawn cube run through the same
`HouseStamper`, and their footprints come from the plan piece they sit on (WX1) — a map's own geometry, which a
dressing limit has no business refusing. The canvas restates the number so a drag can be judged while it is
still in the pointer, and shows an overshoot as refused the way a marker over the void is; a rectangle that has
not yet grown to three blocks is not marked, because that is the first moment of every drag, where being too
big is a thing the author kept dragging to do.

The shell is a **snapshot** on the prop, not a library id — the rule a map's bound room styles follow
(`structures.md` §9). Picking a style from the library copies its JSON in, so editing that row later cannot
rebuild a map's scenery.

**Every whole-prop decline is a `Finding`, in the shape everything else says no in.** A house whose wings
make no building, a house whose ground something already claimed, a house with a cell of its footprint over no
ground, with no way past it
or standing in a door's approach, across a drawn road or across a way the board is played along, a tree or a boulder whose site finds no ground, lands on a column the map
keeps clear or one already claimed, a tree that would touch another tree's block by a face, or breaks its kind's road standoff — each appends one finding to
`DressingPlacement.Declined`: a rule id (`DR-KEEP`, `DR-CLAIM`, `DR-TOUCH`, `DR-SITE`, `DR-ROAD`, `DR-PASS`,
`DR-CROSS`, `DR-WAY`, `DR-SIZE`, or
the building rule that refused a plan), one sentence naming the prop, the cell and the cause, the prop's id
as its subject, and a severity — a decline for a prop the world was built without, a complaint for one that
is in it and worth looking at.

The sentence names **what** stopped the prop, not merely that something did: `KeepOut` says whether a cell is
held for a spawn, a wool room, a stated structure, built ground or a door's approach, and `GroundClaims`
carries the *owner* of every claim, so a collision reads `claimed by the route 'p'` rather than `already
claimed`. The first claimant keeps a cell, so that owner is the one that actually holds the ground.

**The same rules run forwards answer where a prop may stand.** A decline is a predicate over the cells a
prop rests on, so asking every cell of the board instead of one guess answers the other half of the question:
`POST /map/{slug}/sketch/seats?kind=&width=&depth=` takes the layout and answers a mask — `1` where a box of
that size seats with its minimum corner on that cell, `0` where it does not, a space off the board — with the
count of seats and a tally of which rule turned the rest away. `ClaimRaster.Seat` reads it off the same
classification the preview's `claims` raster answers, so a seat and a decline cannot disagree about a cell.

Two things make the answer the pass's own rather than an approximation of it. The standoff is the kind's
(`PlacedProp.RouteStandoff`), measured as `GroundClaims.NearerThan` measures it — a route cell strictly
nearer than the standoff refuses, so a cell exactly at it stands. And **a claim only refuses a kind that
places at or before the claimant's own turn**: cover goes down last, so a bed of flora is not what stops a
tree, while a tree's claim does stop the flora. `PlacedProp.PlacementOrder` is where that order is stated and
`DecoratorTests` pins it against the pass, since the pass records a claim as it places it.

**A building is asked about the way past it too**, which is what makes the mask worth reading for the one
prop that keeps failing on it. A building's `width`/`depth` are its **walls**; the passage is measured from
the roof over them, and the candidate joins the group of any building standing within a passage of it, so a
seat beside a village is judged the way the pass will judge it. The buildings already on the board are read
off the raster's own `structure` cells — one building to a run of them, since two of them are never adjacent
— and grouped once for the board rather than once per anchor. `Passage.Blocks` is the one reading both
directions take, which is what keeps the mask and the pass from disagreeing about a cell; a test asks every
anchor of a board both ways and requires the same answer.

**A building's site is asked to be level by the pass's own arithmetic.** `DR-SLOPE` is the rise across the
footprint against the style's wall courses plus its roof's rise, and `SiteLevel` holds both halves, so the
mask and the pass read one number: the style is the house recipe `?style=` names in the posted layout's
`dressing.styles`, or the default building, and the limit it was asked against comes back as `slopeLimit`.

What is left to the pass is the two that walk the board's routes and waypoints with the footprint taken out —
`DR-CROSS` and `DR-WAY` — and, for a tree, `DR-TOUCH`, which tests the blocks the tree would stamp; the answer
names them under `unasked` (and a `NOT ASKED` line in the text answer), so a seat marked `1` is never read as a promise the pass cannot break. `DR-DIG`, which reports the carve the stamp itself
makes, is the pass's too.

Each one is a **`decline`**, the severity between a refusal and a complaint: the world was built, so nothing
stopped, and this prop is not in it, so there is nothing for the author to ignore — except `DR-PASS`,
`DR-SPAN` and `DR-DIG`, which are complaints, the building standing where it was put. That is what a caller reads off a 2xx to answer *did what
I posted survive*.

The declines travel three ways. Back from `POST /map/{slug}/sketch/columns` and `POST /plan/columns` under
`warnings` beside the payload, which is the loop an agent actually drives. As `region/dressing-report.json`
beside the provenance sidecar (written only when something dropped, deleted on a rebuild that dropped
nothing), **inside the export zip** — the two sidecars are the two halves of one census, provenance saying
what landed and this saying what did not, and an HTTP caller that got only the first could not tell a prop
that was never authored from one the pass refused. And in the **`Pgm-Warnings` header** on
`GET /map/{slug}/export` and `GET /map/{slug}/xml`: the count and each rule id once, which is what a caller
reads without unzipping, and on the XML route — same world, same pass, same drops, no sidecar — the only
answer there is.

**One of the two is ordered, and the order is not obvious.** `DR-KEEP` reads the spawn doors' approaches
and the goal rings, and those come off the map's **intent** — so `sketch/columns` asked before
`PUT …/intent` answers a shorter list than the same call asked after it. A driver that reads the
declines at the end of the sketch stage sees every rule but that one. A stroke's per-cell skips stay unreported; a
band crossing kept-clear ground one cell at a time is the ordinary shape of a stroke, not a decision an author
needs restated.

**The pass answers without building.** `POST /map/{slug}/sketch/dressing` runs it against a posted layout and
stops before anything is written, answering per prop the columns it covers, where it rests, the height it
resolved to, and every prop that did not land as the `DR-*` finding it draws. A keep-out is measured against
what a prop *claims*, and a stroke's claim is decided by its style, its coverage and its seed — none of which
can be reasoned about from the document, so tuning one without this is a guess corrected by drive, read the
declines, move the prop, which lands on the wrong distances in both directions before it lands on the right
ones.

**Its footprint claims provenance the same way a room's does, only later.** `Decorate` reports a
`PlacementClaim` for every building it raises and `WorldBuilder` records each as `WorldProvenance`'s
`Structure` layer, so a house standing on a plaza the painter finished in the same material as its own walls
still reads as a building rather than fusing with the ground it stands on: two different passes claimed the two
sets of cells, whatever either is made of.

**Every other prop claims too, on the `Prop` layer.** A tree, a boulder, a road, a fluid's bed and a bed of
flora each report the columns they covered, under a claim of their own. The record used to stop at the
buildings, on the argument that the rest separate from built ground by material already. They do — what
material cannot say is that a *pass* put them there, or which prop they belonged to, and those are the two
things a read-back has to be able to prove: a flora prop that landed nothing looks exactly like one that was
never authored, which is how two of them once landed nothing with no diagnostic anywhere. The layer keeps the
distinction a reader needs in the other direction as well: `StructureFinder` asks for `Structure` and is
therefore never handed a tree, however that tree's blocks happen to read. It changes no picture — a claimed
prop still draws by its own material, so leaves stay foliage and a road's gravel stays ground.

**And a claim is walked, not carried across as a rectangle.** Every stamper that fills a footprint publishes
the columns it filled — `StructureStamper.FoundationCells` for a room's own plinth, `WallLine.Cells` for an approach wall,
`RedstoneLineCells` for an entrance row — and the claim is made over that walk. The two conventions are
genuinely different and neither is wrong: a stamp's footprint is **max-exclusive**, because that is what an
intent rect means over whole world blocks, and `WorldProvenance.ClaimRect` is **max-inclusive**. So a rect
handed from one to the other is recorded a column wider on each axis than it is built — a 25 × 2 bedrock wall
drawn as a 26 × 3 bar by every read that trusts the sidecar, and a bedrock line's thickness is exactly what
decides whether it can be built over.

**The claim comes from the placement, and that direction is the point.** The pass drops a building **whole**
when any of its orbit images overlaps something already standing (MG7), stands over no ground, or fails its
turn — so a claim rebuilt afterwards from the layout document cannot see any of it, and claims every authored
house on every image regardless. That was the state of it until `B202`: on two authored houses whose stamped
rings overlap, one placed and two claimed, 56 columns carried a `Structure` claim over bare ground, and because
provenance is *preferred* over the material estimate a stage image drew a building that was not there and said
it was certain. So the claim is now built inside the same loop that stamps, from the images that were actually
raised: a dropped building leaves an empty list and nothing is claimed for it. The rule that names this —
a claim is taken from the placement, never rebuilt beside it — is `PlacementClaim`'s own docstring, and it is
the rule `DressingScope.GoalGroundAt` had already been following for a goal's ground.

**Each claim carries an owner, not just the layer, and the owner says which image it is.** The owner is a
`StampId` — `kind`, the authored `unit`, and which orbit `image` of that unit this claim is — and there is one
claim per unit per image rather than a flat cell list. This is what lets a reader (`Render.StructureFinder`)
tell two authored houses apart even when their stamped rings genuinely touch: a layer alone answers "is this
built", and only the owner answers "built by which stamp" — a terrace of houses sharing a wall reads as one
finding per house instead of one finding for the row it would otherwise flood into.

Splitting the unit from the image is what makes a mirrored board readable. The owner used to be a string each
stamp site built for itself, and the sites did not agree about the number in it: a house put its orbit image
there while a spawn, a wool and a destroyable put a running index into the *already-fanned* list. So two
entries of one form meant different things, both images of one thing were separate entries with nothing saying
which thing they were two of, and a reader wanting to pair a stamp with its own mirror had to recover the
pairing geometrically — and got it wrong. Now two images of one unit share an `Identity` and differ only in
`Image`, so the structure render colours a mirrored pair as one thing and a genuinely unpaired structure is
what stands out.

The id is minted **where the fan happens** rather than where the blocks land: `BoardCompiler` sets it as it
fans a plan's placements, `SymmetryExpander` sets it as it fills an intent that carries only one unit, and
`WorldBuilder` gives a list index to anything that arrived without one. A stamper receiving an entry out
of an already-fanned list cannot know which authored unit it came from and can only count, which is exactly
the ambiguity this replaced.

**The claim is the stamp's own reach, not the rectangle someone dragged.** The claim used to be
`HouseProp.Plan()` — the two-corner rectangle a style's walls stand on — and stop there. A roof reaches
past that by its `overhang`, a `verge` is commonly a log, and a `BeamStyle`'s log ends run further still, so
the ring of cells the eaves actually land on kept whatever claim the ground under it had before the house was
placed and read `Foliage` by material — a village of eleven houses drew eleven rectangles outlined in
tree-colour on the category render. `HouseStamper.StampedExtent(ground, style)` answers what the stamp actually
reaches — the wall rectangle grown by the greatest of the overhang, the beam reach and the one-block sill that
rings every footprint regardless of either — read straight off the style's own fields rather than re-derived
from voxels, since `overhang`, `pitch` and `Beams.Reach` are exactly what the stamper itself reads to lay the
roof and the beam ends. The claim reads `HouseStamper.StampedCells` for each wing of the image it just
stamped — the stamper's own function, so the claim and the stamp are one derivation rather than two that agree
today — and the union of the wings rather than one box round the whole plan, because an L or a T has ground in
its notch no eave reaches. That single formula is also what a stamped porch never needs its own case for: a porch is
carved out of the footprint it was handed rather than added past it, so its own canopy overhangs by the same
`Overhang` and never reaches further than the main roof already does.

## 8a. Chests — what a board hands its players

**A chest is one block holding the stacks its author listed.** A `chest` prop names a cell, the side its
front looks at (`facing`, in the words a building's door side takes: `negZ`, `posZ`, `negX` or `posX`) and up to 27 `items`, each a 1.8 item id
(`minecraft:bow`, or `bow`), a `count` of 1 to 64, a `damage` value and its `enchantments` by PGM's names —
`power`, `infinity`, `sharpness`, `efficiency` and their kin — or by the game's numbers. A stack stating a
`slot` takes it, and the rest fill the free slots in order, so the order the list is written in is the order a
player opening the chest reads it in. A slot outside the chest or taken twice, a count outside a stack and an
enchantment neither PGM nor the game names are refused `DR-DOC`, naming the stack.

**It stands on the ground, or at a course the author states.** Unstated, it is a prop like a boulder: seated
on the ground under its cell and held to every rule a placed prop keeps, claiming that cell against what comes
after. A tower's deck, a made thing's floor and a ledge are none of them ground a prop seats on, so `y` puts
the chest exactly at that course on whatever holds it up — refused `DR-SITE` where an image has nothing under
it and `DR-CLAIM` where the course is already taken, in either case at every image. It is fanned like every
prop, each image fronting its own turn of the facing and holding the same stacks, and it goes down after the
buildings and before the boulders and the trees, so a wood grows round it rather than through it.

**Every chest in a built world is set by one placer.** `ChestBuilder.Place` writes the block and the tile
entity carrying its items; a prop's chest, a defence chest and a wool room's corner chests all
go through it, and only what is in them differs. What is written is what the chest holds for the whole match:
the world's own contents, never refilled. PGM's `<lootables>` fills a chest the other way — each item into a
random free slot, cleared and refilled on an interval or a trigger — so a chest that refills cannot keep the
order its stacks were listed in, and the studio does not write one (`WE154`).

## 8b. Clouds — cumulus in glass, floating

**A cloud is the one prop that rests on nothing.** A `cloud` prop states a column (`x`, `z`), the course its
flat base floats in (`y`, between 1 and 255), a `form`, a `size` and a `seed`. The `size` is how far the main
lobe spans from the cloud's middle, in blocks, held to 4–24; the other lobes keep their proportion to it. No
ground is read under it, so none of the ground rules asks it anything and it claims no ground column: the
house or the field beneath keeps its own claim.

```json
{"kind":"cloud","id":"cumulus-1","x":24,"z":-10,"y":96,"form":"heap","size":9,"seed":3}
```

**The four forms are lobe data, the way a boulder form is.** `heap`, `bank`, `cluster` and `twin` are each a list
of domes on one flat base (`CloudShapes`): an ellipsoid of the stated span and rise, cut at its middle, so every
cloud has the flat underside of a cumulus and a lumpy silhouette above it. The seed picks one of the eight ways
the puff can lie — four quarter turns, mirrored or not — so two clouds of a form are not one cloud stamped
twice. The same seed always builds the same cloud.

**The glass is one recipe.** A block with no cloud block under it is the underside, in light grey stained glass
(data 8). Above that, a block past 72% of the way out in every lobe it sits in is the rim, in plain glass, and 35%
of the rim above the base course is left open so the edge reads ragged. Every other block is the heart, in white
stained glass (data 0). No cloud block is anything but those three.

**A cloud that would meet something already standing is turned away whole (`DR-CUT`).** Any block of any image
inside ground, a building, a tree or another cloud declines the prop, and the finding names the block. Where
`DR-CUT` is not enforced, the cloud fills only the air. A block at or over the top of the world is left out. A
cloud goes down last, so it is measured against everything the pass stood up beneath it.

**It is fanned like every prop**, each image the same cloud turned through the symmetry, and each image records
the courses it fills per column (`WorldProvenance.AloftAt`) rather than a column claim. That record is what lets
the top-down render read the ground under a cloud instead of white glass, and what keeps a cloud from reading as
the owner of the column beneath it. The props stage owns its blocks like any prop's. A cloud is scenery: it sits
far above any reach and no walk or objective rule stands on it.

## 9. What it reuses, and what it adds

The stage leans hard on machinery G157 and the sketch tools already shipped; the net-new surface is small
and lands in the same realize seam.

| Concept | Reuses | Net-new | Rule family |
|---|---|---|---|
| Ground cover | `PatternNoise`; `SurfaceTop`; the `TerrainProfile` column read | the overlay pass, gated by a drawn outline — one `SetBlock` above the surface | `DR-FL` |
| Strokes | `CatmullRom`; `Ribbon`; `Polyline`'s distance field; the lasso's own press-trace-release | `StrokeFill`'s six gates; `StrokeOutline` + its `geometry/stroke.js` twin for the drawn outline | `DR-PA` |
| Boulders | `SurfaceTop`; the squared-distance masks the objective stampers fill by | `Blob`; `BoulderShapes`; `ArceonBoulder`; `BlockPieces` | `DR-SC` |
| Trees | the boulder's seating | `TreeTemplate`; `CanopyProfiles`; the species rows | `DR-TR` |
| Clouds | `Blob.Quadric`; `PatternNoise`; the prop fan | `CloudShapes` — four lobe forms; `Decorator.PlaceCloud` — the glass recipe and the whole-cloud decline; `WorldProvenance.AloftAt` | `DR-CUT` |
| Fluid | the §4 path stroke's band (channels); the §5 boulder blob + FBM edge (ponds); the §3 flora overlay (reeds) | `FluidBed` + `Decorator.PlaceFluid` — the carve-and-level bed (shipped); depth shading, the shoreline band, ponds (G169) | `DR-WA` |
| Buildings | `HouseStamper` + `HouseStyle` whole; the room-style library; `DressingSymmetry`'s outline fan | `HouseProp` + `Decorator.PlaceHouse`; the rectangle drag; `TurnEdge` for the door | `DR-HO` |
| The ways past a building | `Walk` + `WalkGround.OfSpans` — the one traversal every distance is measured with, and `Walk.Detour`'s ten blocks | `WayThrough` — the waypoint-pair routes read off the bare terrain, held as each building is admitted to them | `DR-WAY` |
| A road a building stands on | the stroke's own placed cells, per orbit image | `RouteCrossing` — the runs the paving falls into with the footprint out of it, before against after | `DR-CROSS` |
| Where a prop may stand | the same five seat predicates a decline is raised by; the preview's `claims` raster | `ClaimRaster.Seat` — the mask over every anchor, and the tally of which rule refused the rest (`WE34`) | `DR-*` |
| The document itself | — | `DressingParseException` — a parse failure anywhere in the stored document names the prop or the recipe and the field rather than being read as though nothing had been placed; joins the export gate as a 422 (`docs/tools/configure.md`) | `DR-DOC` |

Two neighbours bound the stage. G32-C (structures & elevation, the "second generator") is the sibling pass
that gives a flat layout its heights; a boulder or tree seats on whatever surface that pass leaves, so the
two compose but do not depend on each other — and a fluid, whose carved bed **is** an elevation change, cuts
its bed straight into the realized world, so it works on today's flat layouts and simply reads as a cut valley
once G32-C gives a layout its heights. G142 (the roughen pass) shares this stage's architecture —
last in realize, over the authored unit, symmetry re-fanned — and its edge-displacement operator is the
path's rough edge; if both land, they share the noise operators rather than duplicating them.

## 10. Where the code lives

The organizing rule is the repo's own (`CLAUDE.md`): a unit of code lives in the lowest project that has the
deps it needs and every consumer can reach — push pure algorithms down to the leaf, keep world-writing where
the world is. The dressing stage straddles two projects, and splits cleanly along that line.

**`PgmStudio.Geom/Algorithms` — the pure math, shared by every generator and its JS twins.** The folder was
always meant for geometry algorithms, and the dressing math is exactly that; three of the pieces already sit
there:
- `CatmullRom` — centripetal spline. Smooths the tree limbs and the path/channel centerline (the same
  algorithm the tree prototype reimplements in JS — reuse it, don't re-add it).
- `Ribbon` — offsets a centerline into a strip outline (`Uniform` fixed-width, `Varied` variable/tapered/
  organic). This **is** the DR-PA/DR-WA band; the code is the old orphaned `Lane` class (long-dead sketch-tool
  approaches), kept but **renamed**, because a "lane" is a layout role (a run of pieces), not a geometry
  primitive. `Varied` gives the tapered channel and the jittered shore in one call.
- `PatternNoise` — hash/value/fbm, **migrated here from `Minecraft`** (it was pure but trapped beside the
  terrain-paint materials). The pattern *materials* (`VoronoiMaterial`/`CellMaterial`/`NoiseMaterial`/`WallRunMaterial`)
  stay in `Minecraft` and call it. The move added the one edge that was missing, **`Minecraft → Geom`**, which
  is what lets the dressing stamper reach any of this.
- `Blob` — the eroded quadric a boulder lobe is; `ArceonBoulder` — the Arceon brush's body, laid on a slope;
  `BlockPieces` — the largest piece of a body joined face to face; `Polyline` — the distance field a stroke of
  any width is filled by.
- `TreeTemplate` and `CanopyProfiles` — the vanilla tree: a trunk under a canopy whose profile is a radius per
  course, so a species is a row rather than a code path. No block ever appears in either.
- `StrokeFill` — which cells a stroke paves, one gate per style; `StrokeOutline` — the outline the canvas draws
  it as, and the one C# side of the `geometry/stroke.js` parity pair; `FluidBed` — the same swept-disc band read
  as a carve, a bed depth per cell (deepest on the line, one at the shore) for the three channel forms.
- `OrbitScatter` — which cell of an orbit is its representative, the answer §2's fan is built on.
- `BlueNoise` — even, non-touching scatter sites. Nothing in the shipped stage places by it any more, since
  everything is placed by hand; it stays for the auto-placement ideas of `ideas.md`, which will want it.

**`PgmStudio.Minecraft/Dressing` — the world-writing pass.** `Decorator`, sibling to `ObjectiveStamper` and
`TerrainPainter`: it takes a `DressingContext` (the surface, the placed props, the keep-out mask and what
each cell is held for, the symmetry, the cells the map is played between) and writes blocks via `SetBlock`. It reaches `Geom` for the algorithms and `DressingSymmetry` for
the orbit fan. The props themselves (`StrokeProp`, `FluidProp`, `FloraProp`, `HouseProp`, `TreeProp`,
`BoulderProp` under one `PlacedProp` discriminator) and the block palette live here beside
`Blocks`/`BlockPalette`. `WayThrough` is here too, for the same reason: it reads `Walk` out of `Geom` and
answers a question only the pass asks. A building's own stamper is **not** here — `HouseStamper` sits a folder up, where the
room stampers already call it, and the pass reaches sideways to it rather than growing a second copy.

**`PgmStudio.Export`** — **reading + wiring.** `DressingScope` answers the three things the pass needs from
a map: what was placed, how the map is mirrored, what must be left bare, and the cells the map is played
between (`WaypointsOf`, `DR-WAY`). Unlike `TerrainThemeScope` there
is no scope to resolve — a prop is not a recipe applied to a footprint, so reading it is reading a list.
`WorldBuilder.Build` then calls `Decorator.Decorate` immediately after `TerrainPainter.Paint`.

**`PgmStudio.Api/Services`** — **the preview.** `DressingPreview` draws a prop by placing it — a sample patch
painted with a theme and run through the real `Decorator` — and draws every picker's cards the same way, so a
picker can never offer a look the export does not produce. There is no client copy of any placement: the
inspector's picture is this route's answer. A flora area is re-centred on the sample, so the picture reads
the same spec at a different window of its fields — the share and the clumping are the built world's, the
individual tufts are not.

The side view is a **projection**, not a cut. `Minecraft.BlockSideView` looks through every row and keeps the
nearest block, shading it by how far back it stands; a single row through a crown meets it wherever that row
happens to fall — as often through the air between leaf clusters as through them — so a cut comes out
speckled and missing pieces that are plainly there. It is the model `Analysis.SideView` already draws a whole
map with for the build-height step, with one difference: that one projects vertical *segments*, which carry
no block identity, so its picture is a stone-grey ramp; this projects a real world and keeps the block, so
the colours stay the export's own and only the shading comes from depth. Depth is measured against the
projected box rather than against the depths the view happened to reach, so a block's shade says where that
block is and nothing else — stretching the scale to fit the content would let one block moving back re-shade
every other block in the picture.

Both views look **inside** the sample's outermost ring. The painter reads a footprint's perimeter as its edge
and finishes it as one, a rim course over a wall, so that ring is the sample's own boundary rather than
ground a prop could stand on; seen from the side it is the entire front face, and a tree that stands in grass
was drawn standing behind a wall. Within one picker every card is drawn on one patch, sized to the widest
option, and cropped to the same courses — the tallest option decides the top and the ground decides the
bottom — so the cards sit in a grid with their floors on one line and their heights honestly compared, and a
two-block rock is not four pixels in a sample cut for a tree.

**`PgmStudio.Pgm/Sketch` — storage only.** `SketchLayout.Dressing` is the stored blob and nothing here reads
into it. A path was briefly a `SketchShape` and is not one: it places no terrain, so putting it in the
rasterizer meant the geometry model carried a kind that never contributed a cell.

**`PgmStudio.Client` — the placing tools.** `dressing/dressing-doc.js` is the document (the same wire format,
so there is no second model of a prop), `controllers/dressing-controller.js` the five tools, and
`render/dressing-render.js` how a placed prop and its mirror images look on the canvas. The inspector is
Blazor and owns no state: it reads the bridge's pushed document and writes patches back.

**Symmetry (G162)** is not a place but a rule, and §2 is where it binds.
