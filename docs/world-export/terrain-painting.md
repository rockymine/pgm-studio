# Terrain painting — walls, rims, plateaus (G157)

A second pass over the **realized world**, sibling to the structure stamping of `structures.md` and the
first concrete slice of the theming work. Where the stampers write rooms, cubes and objectives onto the
terrain, this pass dresses the terrain **itself**, bucket by bucket — rim, wall,
surface, fill — through whichever theme applies; unthemed, every bucket stays the raw stone it already is.
It reads the terrain the world builder already placed and rewrites its surface — no new geometry, only
materials.

**Status: the whole model — TP1–TP23, including scoped per-shape theming (TP10), a shape's own material
(TP22) and paint laid over ground rather than being it (TP23) — is built and shipped.**
`TerrainPainter` (`PgmStudio.Minecraft`) paints every sketch export, wired last into `WorldBuilder.Build`;
the four-stage architecture of §5 is in place. A theme is resolved **per cell** through `TerrainThemeScope` (a
sketch shape's own theme, else the map default); themes are authored in the Sketch tool's **Theme** phase and
stored on the sketch layout. Depth is a per-bucket knob (`BucketSetting`
carries a bucket's material, depth and toggle), so a theme sets the rim depth and the surface stack
independently; the built-in default states no finish — stone, one block deep (TP11) — and a picked theme,
such as the library's seeded Meadow finish (grass over two dirt, three deep), states one. Any bucket's material can
be a pattern — voronoi or cell regions, a fractal / turbulence / electric field, wall-runs that wrap the
void-facing perimeter (TP13), those runs sheared onto the diagonal, a checkerboard laid in the face it
paints (TP17), or that same board turning one log upright and on its side (TP20) — every one of them sampled
at the cell folded into the board's primary image, so a mirrored map is painted alike on both sides (TP21) —
and the whole theme serializes to the theme JSON (`TerrainThemeJson`), the data a TP10 scope attaches to a
shape. The model was first validated by a
scratch prototype's figures (two real seeds — `mirror-tiny-map-cliff`, `isolated-spawn` — compiled through
`BoardCompiler` and rasterized through `SketchRasterizer`) and is now covered by `TerrainPainterTests`. Rule
ids here are `TP*` (terrain paint), local to this file the way `structures.md` owns `WX*`. Read alongside:

- `docs/tools/sketch.md` — the tool a theme is authored in (the Palette phase), and the layout it is stored on.
- The elevation this pass dresses arrives as edges with a known drop — a mesa's face, a Hollow's wall — which is
  what the rim/wall rules were written for.
- `docs/world-export/structures.md` §6.4 — the preset seam (style-as-data). Terrain materials attach here.
- `docs/world-export/sketch-world-export.md` — the world the painter runs inside (layer scheme, `level.dat`).
- `TerrainBuilder` (`PgmStudio.Minecraft`) — the terrain this pass consumes: bedrock at y=0, stone
  fill to each column's surface top, and the per-cell `BuiltTerrain.SurfaceTop`.
- `TerrainPainter` / `TerrainProfile` / `TerrainTheme` (`PgmStudio.Minecraft`) — the implementation:
  the pass, the classifier core, and the theme.

---

## 1. The painter's domain

The painter touches **only stone**. Terrain arrives from `TerrainBuilder` as a bedrock floor at y=0 under
every column whose ground reaches it, with a stone column filling `[1, surfaceTop)` above it; every structure
the stampers add — the shells, the approach walls, the objectives — is bedrock, wool, obsidian, anything but
stone. So the pass runs **last**, after every stamp, and rewrites stone blocks only. Bedrock at y=0 is
excluded **by construction**, not by a special case, and so is every course a stamp wrote: what a shell laid
is not stone and nothing the painter is allowed to touch survives under it. This is the one invariant that
makes the rest safe to state simply.

The **ground a room stands on is not a stamp** and is painted like any other. A room levels its own footprint
by filling upward in stone (`structures.md` §7.6), so a hollow under a building comes out in whatever the
board's theme paints there rather than reading as a made thing.

The only input beyond the world is the per-column **surface top** (`BuiltTerrain.SurfaceTop`, the first
air Y over the column) — the elevation the whole model reads from. A column's top solid block sits at
`surfaceTop − 1`.

### The stamps it consults

Every stamped structure is bedrock, wool or obsidian, so the stone-only rule already keeps the painter off
all of them; but the rim and wall rules must additionally **read** them, because a structure that rises above
the terrain is a height the outline turns on and a face the riser must not paint behind. The set the painter
consults splits by how a stamp is anchored:

- **Piece-relative** — the **shells** stamped over the wool/spawn regions
  (`WoolIntent.Protection`/`SpawnIntent.Protection`) and the iron cubes: a whole footprint standing over the
  terrain (`structures.md` WX1). What is read is the building, not the ground under it — the ground is
  painted.
- **Interface-relative** — the **bedrock approach wall** (`StructureStamper.StampWall`, from
  `StructureIntent.Walls`; rule ST4). Not a piece but a **barrier along a line**: two blocks thick across it
  at any angle, filled with bedrock from the bottom of the ground it stands on (y 0 on open ground; the roof's
  floor where it stands over a hall) up to three courses over the **solved** surface — so it stands
  **above** the terrain on both sides. A plan-compiled wall runs down the shared edge between two pieces, the
  interface width along it. It is the solved surface and not the piece's own that decides this: a modifier lifts the ground under
  a seam and the plan's number does not move with it, so a wall measured from the plan is left under the
  terrain (amendment 43). The top is one level over the whole run, taken from the highest ground it crosses.

- **TP6** *A stamped structure is height-bearing, and the painter reads it as a wall, never as a drop.* For
  every rule below, a neighbour that is a structure — a room's shell or an approach-wall barrier — is
  treated as **taller-or-equal terrain that seals the face**: it is never a drop (so it never opens an
  open-rim lip and never paints a clay riser toward the structure — the barrier already covers that seam),
  and it always counts as a boundary for the **`boundary`** rim (the plateau's outline turns at it, TP3). This
  is one rule for both anchorings; the approach wall enters the model through exactly the same door as the
  room piece. The clean way to get it is to read the **finished** world — a neighbour column whose top solid
  is not stone is a structure, and its height is that column's top — so no separate registry is needed,
  though the footprints (`Piece` rects, the `WallStructure` list) are equivalent inputs.

  **The exclusion is of the course, not of the column.** A structure is what stands on the ground, and the
  ground under it is ground: a column carrying a stamp is classified and its bands resolved like any other,
  and what keeps the stamp itself unpainted is the stone-only rule, taken block by block. A room's plate is
  one stated course, so the plinth beneath it takes the rim, wall and fill its neighbours take — which is
  what a raised piece shows on its outside face, that face being the room's own footprint.

## 2. The three outputs

In pipeline order: read the elevation, classify each column by its edges, then paint. Every column
splits into at most three painted parts and one kept part — bedrock (y=0, kept), the **rim** (its
top-most block, when it is an edge), the **wall** (the exposed riser below the rim), and the **interior**
(the top-most block, when it is not an edge).

### Rim — the top-most block

- **TP1** *The rim is a single block — the top of an edge column.* Not a volume: one block, at
  `surfaceTop − 1`, and only where the column is on an edge. A map's rim is therefore a one-block-wide
  line tracing every lip, quartz against the grass.

- **TP2** *Edges are found over the eight neighbours, so a corner never gaps.* A column is an edge when
  **any of its 8 neighbours** is void or carries a strictly lower surface. The four-neighbour test is
  wrong here: at a reentrant (inward) corner of an L or a comb, the corner block's only lower neighbour is
  diagonal, so four-neighbour leaves a one-block hole in the outline and the rim reads as broken. Eight
  neighbours close it. The addition is exactly the reentrant corner cells — a straight edge and a convex
  corner are identical under either test — so the rule thickens nothing, it only completes the turn.

- **TP3** *`rimEdges` picks how wide a net the lip casts — three nested tests, narrowest first.* The base
  answer, **`drop`**, lips only **drops**: a neighbour that is void or lower. It stops wherever a plateau runs
  **up** into a room, an approach wall, or a taller piece.
  **`boundary`** traces the whole plateau outline instead: a column is rim when any 8-neighbour is void, **a
  structure** (room or approach wall, TP6), or **a different plateau** (higher as well as lower). The
  difference is precisely the edges that face something that increases height — the ring of grass abutting a
  wool room, the seam a bedrock approach wall seals, the edge where a low body meets a raised step from below.
  **`void`** narrows instead of widening: a column is rim only where a neighbour is **off the footprint
  entirely**. That is the landmass's true outside, and it is the answer a body built out of stacked plateaus
  wants. A staircase of five shapes each a block above the last is a drop at every tread, so `drop` draws a
  lip on each one and the body reads as five plateaus that happen to touch; `void` caps the outside and leaves
  every tread bare, so it reads as one body with a rim around it. The rim is the only thing that changes — the
  wall has its own face question (TP9) and answers it independently, so a tread's riser is still walled.
  `drop` is the default; the outline and the outside are both opt-in.

### Wall — the exposed riser

- **TP4** *The wall is the stone between the bedrock and the rim, on the exposed face only.* For an edge
  column of height `T = surfaceTop`, the wall is the stone from the **shallowest orthogonal drop** up to
  just below the rim: `y ∈ [drop, T − 2]`, where `drop` is the smaller of the lower orthogonal neighbours'
  surfaces, floored to `1` when the neighbour is void (the bedrock course at y=0 is never wall). A structure
  neighbour is not a drop (TP6): a seam sealed by the bedrock approach wall exposes no face, so no clay is
  painted behind the barrier. Stone below `drop` stays stone — it is buried behind the neighbour that made
  the drop, and painting it would only tint blocks no one can see. A freestanding nine-tall column against
  the void therefore reads, bottom to top, **1 bedrock · 7 wall · 1 rim**; a four-block step onto a lower
  body walls only its four exposed courses.

### Interior — the grass top

- **TP5** *The interior is the top of every non-edge column.* The top course at `surfaceTop − 1` —
  the **surface** bucket (grass in the examples; banded to a depth under TP11) — everywhere the column is
  neither rim nor covered (TP25). The body beneath it is the **fill** bucket (§3).

- **TP27** *The surface thins with the slope.* A theme's surface may state `soil`, its depth by how steep
  the ground is: `[{"below": 25, "depth": 3}, {"below": 38, "depth": 2}, {"below": 55, "depth": 1}]` lays three
  courses under 25°, two under 38°, one under 55°, and none steeper, so the fill — the rock under the turf —
  shows on a face. The entries are read in order and the first the column's slope is under gives the depth;
  absent, every column takes the surface's one `depth`. The palette editor's *On steep ground* row, set to *Thins out*, sets those
  three steps, each editable. The rim keeps its own depth.

- **TP25** *A column something already rests on has no top course of its own.* The painter runs after every
  stamp and before the dressing, and paints made layers first and then the lowest layer, so a block in the
  course over a column's top is a higher layer's ground standing on it — a tunnel wall on the base it rises
  from — a made thing's finished block, or a stamp set down on it. Only a **whole block or a liquid** covers:
  a ladder, a cactus, a dead bush or a line of dust stands on the ground without hiding it, so the ground
  under one keeps its surface — which is what a cactus needs of the sand it stands in. That course is not open ground and takes neither rim nor surface: the wall claims it where
  its face is exposed and the fill where it is not, so the ground under a wall reads as rock in the cliff it
  shows instead of a stripe of turf between two rocks. A covered neighbour bounds a column the way a structure
  does (TP6) — never a drop, always a `boundary` edge — so a `boundary` rim lips a tunnel's floor along its
  walls. It reads the course directly over the top and nothing higher: a floor with air over it and a roof
  above keeps its surface, and a gallery floor under a deck still takes its own turf.

## 3. Materials — the preset seam

TP1–TP5 produce **masks**, not block ids. The masks sort every paintable block into four **buckets**, and
the blocks each bucket resolves to are a **preset** — the same style-as-data seam the room shells use
(`structures.md` §6.4, `DestroyableStyle`'s precedent), so a theme is a data row, never a code path:

- **rim** — the edge lip (TP1).
- **wall** — the exposed riser (TP4).
- **surface** — the top of the interior, a **banded stack** to a configured depth, not fixed at one block
  (TP11) — one block of stone by default; grass over two dirt, three deep, in the seeded Meadow finish.
- **fill** — the interior body below the surface. The **required** bucket: it claims whatever no other
  enabled bucket took, so a theme is never partial (TP12).

A bucket's material is a **spec** (`TerrainMaterial`), not necessarily a single id. Its forms: a single block
(`SolidMaterial`); a **band stack** (`BandedMaterial` — a run of materials each with a thickness, read along a
stated axis, §3.1); the **team tint** (`TeamTintedMaterial`, below); and the
**patterns** that vary the block across the bucket's cells (`VoronoiMaterial`, `CellMaterial`, `NoiseMaterial`,
`TurbulenceMaterial`, `ElectricMaterial`, `WallRunMaterial` — TP13, §6). Each nests any material, so a pattern can embed a tint or another pattern. The quartz / clay /
grass / stone in this document and the prototype are **examples**, chosen only to tell the buckets apart on
sight — none is canonical.

**What authors lay is a mottle, not a pair.** Over the 51 boards in `pgm-studio-mapgen/specs` that carry a theme
registry, 85% of the **277 patterns** carry three entries or more — 51 carry five and 8 carry six or seven — and 15%
carry two. Of the **50 voronois**, 44 paint the surface and none paints the fill.

### 3.1 A band stack, and which way it is read

`BandedMaterial` is a `BandStack` — an ordered run of `(material, thickness)` — plus the **axis** it is read
along. The stack states its bands and what happens where they run out, and deliberately not the distance,
because the distance belongs to whoever is measuring it.

| axis | the distance | what it draws |
|---|---|---|
| `depth` *(default)* | `BucketContext.DepthFromTop`, courses down from the top of the bucket | grass over two dirt; a wall's banded riser (TP11) |
| `inward` | `BucketContext.Inset`, steps in from the landmass's void-facing edge | a cobble rim, two rings of stone brick, then a field |
| `height` | `BucketContext.Y` less the stack's own `from`, courses up from a stated world Y — or, with `follow`, from the smoothed ground (TP26), tilted by `dip` and bent by `fold` | a hull's waterline; a tower banded by course, whatever the ground beneath it does; strata carried with the land |
| `slope` | `BucketContext.SlopeDegrees`, how steeply the ground is inclined here — 0–89 degrees from level | meadow on the flat, coarse dirt on the shoulder, bare rock on the face of the same hill (TP24) |

**One type with the axis named, not four types.** The bands, the thicknesses and the run-out rule are identical
whichever way it is read and only the distance differs, so a second material reading a different property would
have been the same code twice. `depth` is what a banded material always meant and stays the default, which is why
nothing already stored has to be rewritten.

**`ending` decides what happens past the last band, and `beyond` says what shows there.** Under `hold` the
last band claims everything further along — it is held, the bands are not repeated — which is right where the
stack owns its whole space, a bucket. A ring stack usually does not own its whole space: it is meant to run a
few rings in and then stop, so it ends `handOver` and `beyond` answers for everything past it. Unset, `beyond`
is stone, the fill every unclaimed block already falls to. Off the footprint the inward axis is -1, which is
not "past the last band" — there is no ring to be in, so the stack is never asked and `beyond` answers
directly.

**Under `cycle` the bands recur.** Past the last band the stack reads again from its first, as
`BandStack.At(step % span)` with `span` the total thickness of the bands, so a short run of beds — the strata
of a pillar, the courses of a banded wall — covers any distance without being written out longhand. The
modulo is true rather than truncated: a step below the first band wraps from the end, so a `height` stack that
cycles bands the ground below its datum as well, where one that holds hands that ground to `beyond`. A ring
stack that cycles is still never asked off the footprint, and a stack with no thickness to cycle over claims
nothing. A slope stack that cycles has no steepest band, so it names no face and `Materials.CliffAngle` reads
the default.

**The height axis reads the world and not the column, which is what a made thing needs.** `depth` and
`inward` both measure from the shape the block is in, so a colour change along either splits nothing: the band
is a property of the material. A colour change stated as *geometry* is a different matter — a layer holds one
theme, so banding a form by splitting it into a layer per colour costs a layer per band, and that, not the
shape, is what a sculpture costs. Measured over nine models: the layer count the shape alone needs against the
one it took — a starship 2 against 4, a robot 5 against 16, a Rubik's cube, which is a solid box with one run
per column, 1 against 7. Read along `height` the same banding is one material on one layer. `from` is the
world Y the first band starts at and defaults to 0.

**A height stack can follow the ground instead (TP26).** Level bands are what a hull or a tower wants and what
tilting ground does not: a stack pinned to world Y cuts across a slope, so its top bands vanish wherever the
land is low and a board's strata read as a cake sliced on the skew. `follow` lifts the stack's datum with the
ground — `0`, the default, is level, `100` carries the bands with the land and anything between follows it
partly — and `from` then counts from the ground rather than from y 0. The ground is not the column's own top but
`TerrainProfile.Ground`: the layer's surface averaged over the footprint cells `reach` either side, 16 when
unstated and at most 64, so the void beside a coast is not counted as ground at y 0.

**The reach is the choice that decides the look.** Averaged over a few cells the datum rides every bump, and a
slope only ever shows its top band, which is the `depth` axis by another route. Averaged wide it keeps the broad
tilt of the land and lets a hill cut through the bands, which is what reads as strata. A following stack is
usually the fill, the wall and the steep band of the surface's angle mask at once, so every face a board shows —
a cliff, a hill's face, a tunnel's side — cuts the same beds. Because `from` is relative, the stack has to reach
from under the lowest ground to over the highest; a block it does not reach answers `beyond`. The datum is read
at the folded cell (TP21), so both halves of a symmetric board band alike, and a context with no ground — a
swatch, a house course — reads world Y.

A following stack, stored — a belt of stained beds from eight courses under the ground averaged sixteen cells
either side to four over it, in a body of plain terracotta that `beyond` answers above and below the belt:

```json
{"kind":"banded","axis":"height","from":-8,"follow":100,"reach":16,
 "beyond":{"kind":"solid","id":172,"data":0},
 "stack":{"ending":"handOver","bands":[
   {"material":{"kind":"solid","id":172,"data":0},"thickness":3},
   {"material":{"kind":"solid","id":159,"data":1},"thickness":2},
   {"material":{"kind":"solid","id":172,"data":0},"thickness":2},
   {"material":{"kind":"solid","id":159,"data":12},"thickness":1},
   {"material":{"kind":"solid","id":172,"data":0},"thickness":3},
   {"material":{"kind":"solid","id":159,"data":4},"thickness":1}]}}
```

**The slope axis is an angle mask, and a thickness on it is a span of degrees.** A stack of grass at 30,
coarse dirt at 15 and cobblestone at 45 is meadow up to 29°, coarse dirt from 30° to 44° and bare rock above
— read from `ColumnProfile.Slope`, which is Horn's 3×3 gradient over the neighbouring surface tops, so a ramp
climbing one block a cell answers 45 exactly and level ground answers 0. It is a fact about the **surface**,
carried by the whole column, so a face's fill and the block on top of it resolve to the same band and a
hillside comes out finished top to bottom.

Nothing else in the model tells a 45° hillside from a flat field. The wall bucket is the exposed riser, and a
surface climbing one block a cell has no riser at all — its drop is one course, which the top course itself
already claims — so every other axis paints the two alike. The void is deliberately not a slope: a neighbour
off the footprint or carrying a structure reads as level with the cell itself, so a coastline is flat ground
that stops and the ground beside a building does not take the building's roof for a gradient.

**A tread reads as a ledge.** A cell standing level with three of its four neighbours reads at most 30° unless
the gradient around it reads 60° or more (`TerrainProfile.LedgeTread`, `LedgeFace`): the lip of a six-block face
reads 56° two cells either side, and painted as that it would take the cliff's material on its top course, where
it is a terrace's tread with the face as the wall beneath it. The raw gradient the incline read and the rules
measure (`TerrainProfile.SlopeAt`) is not adjusted; the ledge is the paint's reading of a column.

**The gradient is read two cells either side, because a gentle slope in a voxel world is a staircase.** Ground
falling one block every four cells is four flat treads and a one-block riser, and a window one cell wide reads
each riser on its own — 27° on the riser and nothing on the treads — so a uniform gentle grade comes out
speckled with whatever the theme paints at 27, and an isolated contour in an otherwise flat field paints a
stripe across it. The tell is in the distribution rather than in the picture: read one cell either side, a
board authored at `step: 1` puts a quarter of its ground in a spike at 20–29° with almost nothing at 30–39,
which is a board reporting its own quantum and not its shape.

The width is set from both ends and the arithmetic decides it. A **sustained** slope reads its true angle at
every window — one block per four cells is 14° at 1, 2, 3 and 4 — so widening costs a real slope nothing.
What it costs is a face, whose drop is spread over more cells: the lip of a six-block drop reads 72° at one,
56° at two and 45° at three, where it can no longer be told from a walkable ramp. The isolated one-block
contour being suppressed falls 27° → 14° → 9.5° over the same range. Two is where the contour is already
under any threshold an author would set and the face is still unmistakably a face; `TerrainProfile.SlopeWindow`
is where it is written down, and `GET /map/{slug}/incline?window=` is where another can be tried without
rebuilding a board.

**Restricting rings to the top course needs no knob, because the axes compose.** A surface material that
is a `depth` stack whose first band is one course thick and is *itself* an `inward` stack rings the top course
and leaves the courses under it alone — which is also what keeps a grass ring one block thick rather than
three (a palette that repeats grass down every course is the most-repeated authoring mistake in this repo).

The author's own sequence — a rim, two rings of the next block, a checkered ring, five of a field, then the
surface — stored:

```json
{"kind":"banded","axis":"inward","beyond":{"kind":"solid","id":2,"data":0},
 "stack":{"ending":"handOver","bands":[
   {"material":{"kind":"solid","id":4,"data":0},"thickness":1},
   {"material":{"kind":"solid","id":98,"data":0},"thickness":2},
   {"material":{"kind":"checker","size":1,"a":{"kind":"solid","id":159,"data":15},
                "b":{"kind":"solid","id":159,"data":0}},"thickness":1},
   {"material":{"kind":"voronoi","seed":11,"scale":7,"bands":[…]},"thickness":5}]}}
```

A slope mask, stored:

```json
{"kind":"banded","axis":"slope","stack":{"ending":"hold","bands":[
   {"material":{"kind":"solid","id":2,"data":0},"thickness":30},
   {"material":{"kind":"solid","id":3,"data":1},"thickness":15},
   {"material":{"kind":"solid","id":4,"data":0},"thickness":45}]}}
```

**Beds can lean and bend (`dip`, `fold`).** Following the ground carries strata with the land but leaves them
parallel to it; real beds also tilt across a whole cliff and ripple along it. `dip` is `[east, south]`, blocks of
lift per block, so `[0.5, 0]` raises every bed one block for each two blocks east and `[0, -0.25]` lowers them one
block for each four south. `fold` is blocks of lift from fractal noise (three octaves, cells of 24 blocks), at
most `fold` up or down — `fold: 3` moves a bed boundary by no more than three blocks. Both add to the datum
beside `follow`, so the step a block reads is `y − (from + follow share of the ground + dip·(x, z) +
fold·noise)`, rounded once, and both apply whether or not the stack follows: a stack with `follow` 0 and a dip is
level stratification tilted as a plane. Absent, `dip` leans nothing and `fold` is 0, and the stack reads exactly
as before.

**The dip is measured from the world origin, at the folded cell.** The plane is `east·x + south·z` over the cell
the painter folds into the board's primary image (TP21), as the noise is, so a mirrored board paints the
canonical half's plane and noise and every other image carries it mirrored — the beds of the two halves meet
at the same heights. The origin is the world's, which is the centre a symmetry folds about; a board whose
interesting ground sits far from it reaches a bed with `from`, since a dip of 0.5 at x = 200 is a lift of 100.
Each component of the dip is held to ±8 and the fold to 64.

A leaning, folding stack — four beds rising gently east and a little toward the north, rippling by up to three
blocks, following the land at 60%:

```json
{"kind":"banded","axis":"height","from":-8,"follow":60,"reach":24,"dip":[0.25,-0.1],"fold":3,
 "beyond":{"kind":"solid","id":172,"data":0},
 "stack":{"ending":"handOver","bands":[
   {"material":{"kind":"solid","id":172,"data":0},"thickness":3},
   {"material":{"kind":"solid","id":159,"data":1},"thickness":2},
   {"material":{"kind":"solid","id":172,"data":0},"thickness":2},
   {"material":{"kind":"solid","id":159,"data":12},"thickness":1}]}}
```

**Where the cuts go is read off the board rather than guessed.** `GET /map/{slug}/incline` answers how much
ground stands in each ten degrees, which is the only thing that says whether a cut lands where the author
thinks it does — and `?window=` answers the same board read wider, so the two decisions a mask needs are both
made without an export.

**What the schema carries on `banded` beyond the stack itself is seven optional fields** — `axis`, `beyond`
and, for the height axis, `from`, `follow`, `reach`, `dip` and `fold`. A theme naming no axis reads `depth` with no
`beyond`, which is what a banded material always meant, and a height stack naming no `follow`, `dip` or `fold` is
level. `dip` is the array `[east, south]`; any other shape is a fault of the document.

**The editor writes this shape and no other.** A banded material's form offers the axis, the stack's ending,
the `beyond` slot and — on the height axis — `from` and `follow`, with `reach` once the stack follows, and *Tilt east*, *Tilt south* and *Fold* beside them; the band list is reached at `stack/bands`, which is why
`MaterialTree` names a list by a path rather than by a field, `bands` alone naming two lists that measure
different things. The offered words are `BandAxes` and `BandEndings` in `PgmStudio.Vocabulary`, because the
client cannot see the enums, and a test pins each set against the enum it spells. `ending` is written as `"hold"`/`"handOver"`/`"cycle"` rather than 0/1, the way `rimEdges` and `axis` are:
it had never been read by a person before, because nothing authored a stack that ends.

A disc and a cross are the two shapes worth walking this on, because an inner corner seeds ring 0 as surely as
an outer one does.

**Team tint (built).** `TeamTintedMaterial(block, neutral)` stamps a colour-by-damage block (clay, wool,
stained glass) with the owning team's colour — **the same 0–15 damage scale wool uses** (`BlockColors`), so a
team's clay wall matches its wools — falling back to `neutral` on a cell with no team. It is a **material,
not a wall feature**: it works on any bucket (a team-tinted rim or surface is just a theme that puts it
there) and composes inside a `BandedMaterial` or a pattern, because the tint reads the owning team from the
shared `BucketContext`. The painter fills that context per cell from a `teamDamageAt(x, z)` map that `WorldBuilder` gets from
**`TeamTerritory`** — one shared ownership decomposition. It splits the terrain footprint into the
**canonical** islands (`IslandDetector`, the same 1-based ids `islands_json` and the configure canvas use)
and gives each island its team: a stored `intent.IslandTeams` value wins, else a spawn's team on the island,
else a wool's owner, else **neutral**. So a whole team landmass takes one colour and anchorless land (a mid
island) stays neutral.

**Which makes the tint a statement about islands and not about halves**, and that is the thing to know before
reaching for it. Where two teams' spawns stand on **one** island, the first spawn read wins the whole of it —
`anchor.TryAdd` keeps the first and drops the rest — so a board whose ground is one continuous landmass paints
every tinted cell in one team's colour. That is the ordinary shape of a capture board, where the works are one
piece of ground both teams walk onto, and the result is a map tinted red end to end.

**`PT5` is what says so.** `TeamTerritory.Shared` reads the same decomposition for the islands more than one
team's spawns stand on, and the build asks whether the paint on such an island's cells says whose land it is
— `Materials.TintsByTeam`, which walks a material tree, since a tint sits as readily inside a pattern or a
band as at the root of a bucket. Both true and the world carries a complaint naming the island, the teams that
enter it, the colour all of it wears and how many cells that is. It is asked of the themes the painter
**resolves**, on that island's own cells, so a registry theme no shape applies never raises it, and a board
with no shared island never takes the walk. A complaint rather than a refusal, because the map builds and the
answer is the author's: state ownership per structure with a shape's own theme, split the land the tint is
meant to distinguish, or leave the tint off the terrain. `IslandTeams` is populated **once, when it's
cheapest** — the generator pre-fills it (`IslandAssignment`) on the canonical decomposition when it hands a board
over (so ownership is derived once, not re-derived at export),
and the **configure step** overwrites it when the author clicks islands onto teams. Because every side keys
on the one `IslandDetector` id space, the tint the export paints is exactly what configure shows — no second
decomposition to drift. (This reproduces `BoardDeriver`'s ownership exactly: its islands are the same
connected components, and its captive/stepping-stone analysis refines the zone/mid grammar, not who owns the
land — verified cell-for-cell across the plan corpus.) The built-in theme states no tint at all — every
bucket is stone regardless of team; a theme whose wall is a team tint, such as the seeded Meadow finish
(neutral fallback: light-grey clay), is what puts a team's colour on the wall. What is *not* a theme choice
is the domain invariant — bedrock and every stamped structure stay untouched regardless (TP6).

The eventual theme file (a JSON extension) is exactly this record serialized: a `TerrainMaterial` per bucket
— any of which may be a team tint or a pattern that embeds one — plus the depth knobs, resolved per scope
(TP10).

**A scope is a layer and a cell, not a cell.** The board is painted one layer at a time, each against
its own surface, so a cell standing on two layers is painted twice — once per surface it carries. That is
what puts a gallery floor's turf under a deck's meadow rather than giving the deck the paint of what lies
beneath it, and it is why `TerrainThemeScope.ThemeAt` answers `(layer, x, z)` and
`SketchRasterizer.ShapeThemeOwners` keys `(layer, cell)`. Across layers there is no contest at all — each
surface shows its own.

**Within a layer it is the same rule read one storey down: paint follows the shape that forms the surface.**
Among the shapes covering a column, only those reaching its visible top may own its paint; among *those* the
smallest area wins, which is what keeps a patch a scope. Height first is what stops a shape running *under*
another from painting a surface it does not form — the documented way to give a tier an organic edge is to let
the tier below run beneath it, and by area alone that lower tier keeps its own paint over ground the upper one
owns. Where two shapes tie on height nothing changes: two at one height are a theme scoped to a patch, and the
smaller one is the scope. A shape stating a `height_mode` is outside the test both ways — it stands in the
terrain rather than being it, and the top it settles at is read against the ground under its own
footprint when the owners are resolved.

**A stroke lying on ground has to state that ground's height, or it owns nothing.** A shape with no `floor`
and no `height` is one course thick, so the top it is read at is 1 — below every terrace a board is cut
at, and so never the surface of a cell it covers. A path, a worn patch or a road marking therefore states
`floor: 0` and the `height` of the terrace it runs over: that ties it with the terrace and lets area
decide, and where a modifier reshapes the ground the stated height changes nothing about where the stroke ends up,
because the modifier owns the ground. The failure is silent — the stroke rasterizes, the theme resolves, the
census counts the theme at zero cells and the board paints as though the shape were not there.

**A structural annotation is a scope over ground it did not place, and that is how a room's floor is stated.**
A spawn, a wool room and the building footprint inside one reach the sketch as role-tagged rectangles drawn in
from the intent, over terrain the fused island already holds, and the theme or material one states lives in
the layout's `rooms` record under its id. They place nothing, so they are read exactly the way a `height_mode` shape is — a candidate for the
paint on the cells they cover at whatever height they carry, never the surface another shape is measured
against. Area still decides between an annotation and the island under it, so a room's rectangle wins on its
own footprint and the board keeps its own ground everywhere else; an annotation stating no theme states
nothing. Without this there is no shape a room's ground can be scoped to, and the only reading available is
whatever the fused component paints. The **group** read (`SketchRasterizer.GroupOwners`, which answers the
group a cell belongs to) excludes them through its own scope predicate: an annotation belongs to no
island's `shapeIds`, so letting one own a cell there would drop that cell's group rather than report it.
The passes cannot tread on each other because of the stone-only invariant: a course a lower layer has already
finished is no longer stone.

**That invariant is what makes the pass order load-bearing, so the order is the stack's and not the
document's.** Each pass paints its column from the bedrock course upward, so whichever layer runs first takes
every course under it — and a storey painted before the one it stands over leaves that lower ground already
finished, with no bands of its own. **Made layers go first**: a made thing is what it is stated to be in every
course it spans, so one laid into the ground's top course — a bed of sand under a cactus in a sandstone field —
lands as stated, and the ground under it reads what the made thing finished to (TP25). The painter then walks
the remaining layers from the bottom of the stack up,
ordered by the lowest surface each carries, and layers standing at the same height keep the order the
document draws them in, so where two genuinely meet flush the earlier one still wins. A compiled plan emits
its ground as `layers[0]`, and that ground is not the bottom of every board: an undercroft appended after it
is drawn later and stands lower, which is an authoring accident rather than a statement about the stack.

**The invariant is over the whole block and not over its id.** Stone's id is shared by granite, diorite,
andesite and their polished forms, so a lower layer finishing a course in one of those leaves a block whose
id still reads as stone; a guard testing the id alone counts it as unpainted ground and the pass above paints
straight through it. A plinth in polished diorite under a red prop comes back red. The read compares the pair
— `(id, data)` against `(Stone, 0)` — which is what the write beside it has always compared.

### 3.1b Paint rules — the ground's own conditions, read first

**A board's paint rules lay a material where the ground is what they ask for, ahead of every theme (TP28).** A
theme chooses its bucket by the column's place on its shape — edge, interior, riser — and a band stack by one axis
of it; neither can say *sand beside the river* or *gravel on the steep high ground in patches*, which are facts
about the ground and not about the shape that drew it. The layout's `paint[]` says them: each rule a `material`
and any of `slope` `[above, upTo]` in degrees (steeper than the first, at most the second), `y` `[from, to]`
of the top course, `noise` `{cell, above, seed}` — value noise `cell` blocks across, read 0 to 1, laying where
it reads above `above` — and `near`, the ground within `width` blocks of one holder on every image the symmetry
fans it to. The rules are read in order, a column takes the first whose every stated
condition holds, and it lays its `material` over that many top courses (`depth`, one unstated) of whatever band
holds them, bedrock aside. A column no rule meets paints its theme, and a shape that states its own `material` is
made of it and takes no rule. A rule `off` lays nothing and keeps its conditions.

```json
"paint": [
  { "id": "scree", "material": { "kind": "solid", "id": 13 }, "slope": [40, null], "y": [70, null] },
  { "id": "bank",  "material": { "kind": "solid", "id": 12 }, "depth": 2, "near": { "modifier": "river", "width": 3 } },
  { "id": "moss",  "material": { "kind": "solid", "id": 48 }, "noise": { "cell": 8, "above": 0.6, "seed": 2 } }
]
```

Gravel on anything steeper than 40° above y 70, two courses of sand within three blocks of the River `river`, and
mossy cobblestone in patches over four tenths of what is left. The noise is read at the folded cell (TP21), so the
two halves of a mirrored board meet the same rules; the water a River, Lake or Coast floods is laid after the
paint, so its own beach covers the first blocks of a bank and the rule shows past it
(`TerrainThemeScope.RulesOf`, `PaintRule`).

**A rule is held to a modifier or to a place, and `near` names exactly one.** `{modifier, width}` holds it to a
modifier of the layout: inside its mask, a line's band or an outline's rim, and `width` blocks past it.
`{place, width}` holds it to a place of the map's places (`docs/tools/sketch.md`): the ground the place holds —
inside a box or a ring, within `PlaceAreas.Reach`, two blocks, of a point or a line — and `width` blocks past it,
so `width` 0 is the place itself. A place is fanned by the board's symmetry like a modifier, so a place drawn on one
team's half paints both. A `path` place is the painted path its kind names, laid by a rule held to it.

```json
"paint": [
  { "id": "yard", "material": { "kind": "solid", "id": 13 }, "near": { "place": "forecourt", "width": 0 } },
  { "id": "verge", "material": { "kind": "solid", "id": 3, "data": 1 }, "near": { "place": "hill-track", "width": 1 } }
]
```

Gravel over the place `forecourt` and coarse dirt within three blocks of the line `hill-track` — its own two
blocks of reach and one more. A rule whose `near` names a modifier the layout does not state, a place the map's
places do not hold, both or neither lays nothing and is complained of as `PT7`, among the document checks
`GET /map/{slug}/findings` answers (`TerrainThemeScope.HeldToNothing`).

### 3.1c The patch floor — a small patch takes the ground round it

**A connected patch of one surface smaller than its theme's `patchFloor` takes the surface of the ground round it
(TP29).** A paint rule cut on slope, y or noise lands on whatever columns its conditions single out, and on
ground quantised to whole blocks that is a speckle: single columns of gravel in a meadow, a dozen two-column runs
of sand along a bank. The painter therefore decides every column's surface before it lays any block
(`TerrainPainter.Decide`), and `SurfacePatches.Settle` reads those decisions as patches: the 4-connected columns of
one theme whose top courses were decided alike — the same bucket, the same paint rule, and the same material out
of any slope or height stack the column's ground picks (`Materials.Decided`). A patch of fewer columns than the
floor takes the choice most of its bordering columns in kept patches of its theme and bucket hold, and its top
courses are painted with it; a patch with no such neighbour keeps its own.

**The floor is 12 columns unless a theme states another, and 0 keeps every patch.** Twelve is the author's number.
A column a rule held to a place or a modifier decided is never part of a patch and never what one takes, because
a place is drawn at the size it is meant to be. The patches are found over the whole board, and a tie between two
bordering choices goes to the one whose column folds to the least cell (TP21), so every image of a symmetric
board settles alike. The settle runs after the rules and the bands decide and before anything is laid, so the
strata, the fill and the wall under a settled column are the theme's as they were; the top-down preview
(`POST /map/{slug}/sketch/paint`) asks the same `Decide`.

```json
"themes": { "meadow": { "surface": { "material": { "kind": "solid", "id": 2 }, "depth": 1 }, "patchFloor": 20 } }
```

### 3.1d Snow — on the ground only, smoothed, never on a tree

**A theme stating `snow` lays snow on its ground once every prop stands (TP30).** The build's `snow` stage runs
after `props` (`StagedWorld.Stages`), so a tree, a boulder or a house is standing when the snow falls, and it lays
only on a column still claimed as ground (`ProvenancePass.Ground`), at the terrain's own surface, into air. A
column a prop or a stamp claimed takes none, and a block standing in the course over the ground — a trunk, a
flower — keeps its course and stops the snow there. Snow therefore never rests on a leaf or a log. A made thing
claims a column only where it is the column's top, so the cover over an enclosure's roof is ground and takes its
snow like the land round it.

**The snow surface is the ground averaged plus a depth, in eighths of a block.** `snow` is `{above, depth, reach}`:
`above` is the snow line, the lowest y the ground's top course stands at to take snow (absent, every column the
theme paints); `depth` the eighths laid over the ground averaged `reach` columns either side (2 and 6 unstated;
`reach` 0 lays on the ground as it stands). The average is the ground TP26 follows (`SmoothedGround`), so snow drifts
deeper at the foot of a step and thinner over its brow. A column takes whole snow blocks for every eight eighths and
a snow layer for the rest (`SnowCover`).

**The snow surface stands at most one eighth over a neighbour's, unless its own ground stands higher, and it
fades out at its edge.** Every column beside one the snow does not fall on — under the snow line, painted by a theme
stating none, or the void — takes one eighth, and the snow is lowered column by column until no column's snow
surface stands more than one eighth over the snow beside it, except where the column's own ground already stands
higher. On level ground the depth therefore changes by one eighth at most from a column to the next, the snow thins
to a single layer where it ends instead of ending in a wall, and drift banked against the foot of a step stays,
since the ground over the step stands higher still. A column a prop claimed does not end the snow: it is a hole
in it, and the snow round a house runs to its walls at full depth. No column holds more than 16 eighths, two whole blocks
(`SnowCover.Deepest`), and the world check `PT6` complains of snow resting on a block of a standing tree or of a
column of snow over the board's ground more than two blocks high, wherever it came from — a theme painting its
surface in snow blocks three courses deep raises it too.

```json
"themes": { "peak": { "surface": { "material": { "kind": "solid", "id": 2 }, "depth": 1 },
                      "snow": { "above": 60, "depth": 3, "reach": 6 } } }
```

### 3.2 What a shape is made of, as against what paints the ground it is part of

A theme is a recipe for **ground**, and which of its buckets a block takes is decided per column by whether
that column is an edge (TP1–TP5). That is the right question for terrain and the wrong one for an object. A
shape every one of whose columns touches the void — a two-block stilt under a canopy, a one-block kerb, a
stair tread, a rail — is an edge column at every cell under every `rimEdges` setting there is, so the rim and
the wall are the only buckets that ever paint it and the surface and the fill are unreachable. A stilt themed
like the platform it stands on comes out one course of the rim material over the wall material, and the
checker, the noise or the band stack the theme was chosen for cannot appear on it at any size.

**So a shape may state a `material` instead of a `theme`** (TP22): one `TerrainMaterial` — a solid, a pattern,
a band stack, anything a bucket takes — painted over the shape's whole span. It arrives at the painter as the
theme it means, `TerrainTheme.OfMaterial`: that material in the fill bucket with the rim, the wall and the
surface off, which leaves `TerrainPainter.Resolve` a single band from the shape's floor to its top. One band
rather than four equal ones is what makes a depth-axis stack read its depth from the shape's own top instead
of restarting at every bucket boundary. The bedrock rule stays the board's, because what a thing is made of
does not decide where the world's floor is.

**And the other end of the same question: a theme may say its edges are the ground's** (TP23,
`edgesFromGround`). A theme is a whole column, which is right for a theme that *is* the ground and wrong for
paint laid **over** it — a road marking, a worn patch, a stroke. Scoped to a shape lying on a landmass, such a
theme takes that landmass's top course and its face with it: a stroke reaching the board's edge repaints the
rim and runs its own material down the whole exposed wall, which is the map's own face restated in paint and
taller the deeper the drop. Measured on `opus5-quatrefoil`, the `brake` stroke at the void edge (44, 19) stands
five courses of its dirt against two on the ground three cells inside it, and at
`opus5-lindenkreuz` the car park's white bay lines are a stone column three deep under a single white cap,
striping the cut face wherever the ground is opened.

With the word set the shape keeps its `surface` and its `fill` and takes every **geometry-chosen** bucket —
the rim, the wall, `rimEdges`, `wallEnabled` — from the map default, composed as `TerrainTheme.OverGround` at
the moment the scope is read. Composed then rather than stored composed, because the same paint scoped onto a
board with a different default has to take that board's edges. It is the mirror of TP22: a `material` says
*this shape is made of that* and owns every bucket; `edgesFromGround` says *this is paint on ground* and owns
only the two the geometry does not choose.

**It says nothing about walking, and that is the point.** `kind: "made"` is a *layer* word and it takes the
whole layer out of the ground everything rests on, out of the reachability walk and out of the stacking rules
— right for a train or a statue, wrong for a stair, which is the way onto a storey. `material` is a *shape*
word about paint alone: a stair tread stating one is still terrain, still walked, still stacked on, and still
the ground a room or a goal seats against. The two are independent and a shape may carry either, both or
neither.

**A theme that cannot show itself is a complaint, not a refusal** (`SK23`). The board builds and what it
builds is the rim over the wall, which may be exactly what was wanted; what is worth saying is that the rest
of the theme is not in the world. It is reported once per layer and theme rather than once per shape, because
the decision that answers it is one — turn that theme's rim off, or say what those shapes are made of — and a
board drawn out of small pieces has hundreds of them. `opus5-slipway` raises 1,760 shapes' worth as eleven
lines. It is judged only where the theme's **rim paints**: with the rim off the top course falls to the
surface (TP12) and the theme shows exactly as written, which is the honest way to paint thin ground. Boards
drawn as terrain raise none of it — `opus5-mootgate`, `opus5-alderfen`, `fable-millrace-revamp` and
`opus5-quatrefoil` are silent — and boards drawn as objects out of themed shapes raise it everywhere.

**Stating both is refused** (`SK24`). The two answer one question at two grains; the build takes the material,
being the narrower statement, and a theme nothing reads is the silence the sketch gate exists to end.


### 3.2b The lining of an underground section

**An enclosure is painted by the first of its shapes that states its paint.** The floor, the fill, the bedrock
ring and the passages of an `enclose` stand on a made layer of their own, `enclosure <id>`
(`docs/tools/sketch.md`, *An underground section*), and `TerrainThemeScope` scopes every cell of that layer, on
every image of the enclosure, to the `theme` or `material` of the first of its shapes stating one. With none
stated the map default paints it. The ground over the roof — the cover, the hill and the lips that hang from it
— is the drawn layer's and takes that layer's paint, however the enclosing shape's stated height compares with
the land's: an `enclose` shape is no scope on the layer it is drawn on (`SketchRasterizer.ShapeScopeOwners`), so
land 8 high over a hall floored at 8 keeps its own grass over every floor column.

**The hall's lining is that theme's `wall` bucket, and the profile gives it without a rule of its own.** The
void beside the floor holds no column of the made layer, so to the made layer it is off the footprint: the
innermost ring of the fill is a void edge, its wall runs from the bedrock course to its top, and its top is the
roof's underside, since the slab over it covers it (TP25) and its top course is no rim and no
surface. The floor's own face toward the void is a wall the same way. Where the fill stands against the floor,
a passage or void held back, the drop is to ground and is walled only where the theme states
`wallOnTerrainFaces`. The ring behind the lining is fill, and the bedrock is never painted (TP6). Built, a lane
9 wide under a slab at y 21 reads its lining at (-8, 35) as wall from y 1 to y 20, and the fill at (-9, 35)
as fill over the same courses.

**A team band is a height stack in that wall.** A `banded` material on the `height` axis whose one band is a
`teamTint` puts the owning team's colour at one course of every face of the hall, and `beyond` is the stone
round it. Ownership is the island's (*Team tint*, above), so on a board whose halves are separate land each
half's hall takes its own team's colour. The lining a theme states, stone with one course of clay at y 18:

```json
{"wallEnabled": true, "wallOnTerrainFaces": true,
 "fill": {"kind": "solid", "id": 1, "data": 0},
 "wall": {"kind": "banded", "axis": "height", "from": 18, "beyond": {"kind": "solid", "id": 1, "data": 0},
          "stack": {"ending": "handOver", "bands": [
            {"material": {"kind": "teamTint", "blockId": 159, "neutral": {"kind": "solid", "id": 159, "data": 0}},
             "thickness": 1}]}}}
```

**A paint rule reaches the floor and never the lining.** A rule is met by a column's top course (§3.1b), and
every column of the surround is covered by the slab, so the floor's top is the one course under the roof a rule
lays over.

## 4. The cases — and the tests they drive

Each scenario the prototype separated is a test fixture; several are now written as `TerrainPainterTests`
(the void-edge stack, the terrain step, the depth knobs, the structure-facing edge), and together they cover
the model.

- **Disjoint, void-bounded plateau.** A shape surrounded entirely by void: its rim outline coincides with
  its wall footprint, and there is no internal rim. The base seeds are this case (their shapes never
  overlap in height), which is why they cannot exercise the interesting rules — the test asserts
  `openRim == wallFootprint` and `closedAdds == 0`.

- **Nested step.** A higher plateau resting on a lower body (real: `mirror-tiny-map-cliff` at five levels,
  `isolated-spawn` at three): the step's rim faces the lower terrain, not the void, so the rim strictly
  exceeds the void wall. Asserts internal-rim cells exist and each has a lower orthogonal neighbour.

- **Reentrant corner.** An L or comb outline (the real `h` comb body carries several): the fixture is the
  small window where four-neighbour and eight-neighbour disagree — eight-neighbour must add exactly the
  concave cell and nothing else.

- **Room abutment.** A plateau running up into a wool/spawn room: open rim stops at the room edge, `closed`
  lines it, and **neither** ever paints a block inside the room piece. Asserts `closedAdds` covers the
  room-facing ring and the room-piece footprint stays bedrock.

- **Approach-wall seam (TP6).** A bedrock approach wall straddling a seam between two pieces (real:
  `mirror-tiny-map-cliff` has two, `isolated-spawn` four): the barrier is never painted, the terrain either
  side of it is lined by `closed` (not by open, since the barrier rises above — not a drop), and the clay
  riser that a bare drop would earn is **absent** where the barrier seals the face. The cross-section is the
  oracle: bedrock barrier standing above the terrain, grass tops beside it, no clay buried behind.

- **Multi-level stack (the cross-section).** A vertical slice through terraced terrain: per column, bedrock
  / wall / rim / grass in the right order, buried stone under a step's drop, and a room column painted
  nothing. This is the readable oracle for TP4's riser bounds.

- **Bedrock floor and full room piece.** The negative control: y=0 and every stamped structure stay
  exactly as the terrain builder and stampers left them, because only stone was ever eligible.

## 5. Architecture — a shared core, modular themes

The whole point of the design is a **separation**: a geometric core that knows nothing about materials, and a
theme layer that knows nothing about geometry, meeting at one data type. That is what lets the system be highly
flexible (any depth knob, any pattern, any scope) without becoming tangled — each kind of change lands on
exactly one seam, and the core never moves.

**The runtime seam.** `TerrainPainter` runs **last** in `WorldBuilder.Build`, after the stampers, and
rewrites **only stone** — so bedrock and every stamped block are excluded by construction and a re-run is
idempotent. The test is per block, so a stamp keeps its own courses and nothing more. It reads inputs already in hand: the finished world (column heights + materials), the per-cell
surface grid (`BuiltTerrain.SurfaceTop`), and — only for scoped theming — the shape footprints the rasterizer
already walks. Running after the stampers is what makes TP6 free: the rooms, cubes and approach walls
are already non-stone columns, so "consult the stamps" is just "read the finished world."

**The surface grid is the terrain's, plus every room's plinth.** A foundation levels the dip under a room's
footprint in stone precisely so the painter will finish it, and stone is what the painter rewrites — but the
painter reads a *surface map*, and the fill sits **above** the top that map states, so it is a course the pass
never addresses. Left alone that is a room's ground staying raw stone on a board painted everywhere else,
which is what it did. So each room's levelling reports the surface it leaves
(`StructureStamper.FoundationTops`, read by the same walk that writes the courses), and `WorldBuilder` folds
those tops into the map it hands the painter — into the layer the plinth was levelled from, matched by the top
it replaced, so a storey standing under a room on a stacked board keeps its own surface. The terrain's own
maps are untouched: what reads them afterwards asks where the *ground* is — the dressing pass seats a tree on
it, the walk prices a step over it — and a plinth is ground with a building on it. Where the room's shell or
its wool pad covers the plinth the painter leaves it alone anyway, because those columns are no longer stone;
where the footprint is too small to carry walls (WX2) the plinth **is** the floor, and that is where the
difference shows.

**The four stages.** The pass is one pure function assembled from four separable stages, in pipeline order:

1. **Profile — the shared core (theme-agnostic).** Classify every column into neutral geometric facts
   (`ColumnProfile`): its `surfaceTop`, its plateau, whether its own top course is a stamp (`Structure`),
   whether each face drops (to void, to lower terrain, or is
   sealed by a structure — TP6), its membership of all three nested rim-edge tests (void · open · closed, the
   three a theme's `rimEdges` chooses between), its void/terrain drop floors, and its
   **perimeter arc** — the index around its landmass's outer void-facing boundary that a wall-run reads (TP13).
   The arc comes from splitting the footprint into connected landmasses and Moore-tracing each one's outline.
   Nothing here depends on a theme, so the same `TerrainProfile` serves every theme, scope and pattern. **This
   is the shared core**, and it is the only stage that touches geometry.

   The stage also measures the axis running the other way — the column's **inset**, how far *in* from the
   void-facing edge it stands, 0 on the edge itself and −1 off the footprint. The arc says how far *round* the
   edge a cell sits and the inset how far *in* from it: same pass, same struct, and the pair is what a band can
   be read along in either direction. Both come from one place, `GridBoundary` — `TracePerimeter` for the arc
   and `StepsInward` for the inset — which is the same pair a building's own plan reads for its wall runs and
   its floor zones, so a wall and the plateau beside it cannot answer at different scales.

   **The inward walk crosses an elevation step.** It runs over the whole footprint, seeding only from the
   geometric outer face, so a staircase of plateaus gets one set of bands running across the treads and up the
   hill rather than a set per tread. That is an authoring call rather than a derivation: the concept is reached
   for on flat ground most of the time, where the two readings coincide, and it is stated in this direction so
   that varying heights stay available rather than being ruled out by the seeding rule. The seed is the
   *geometric* edge either way, not the `rimEdges` toggle — a rim mode chooses which drops a rim caps, which is
   a different question asked further down the pipeline.

   **What reads the inset is `BandedMaterial` under `BandAxis.Inward`**, described in full under *A band
   stack and its axis* above: a theme that names no axis resolves exactly as it did before the axis existed,
   and one that names `inward` reads its bands as rings.

2. **Theme resolution — the scope layer.** A `Theme` is a data row: the bedrock mode, the `rimEdges` and
   wall-face knobs, plus a `BucketSetting` per top bucket (its material, depth and toggle) and a material for the wall and
   fill — each bucket's depth living with its bucket, not as a loose scalar. Scoping (TP10) resolves the theme
   **per cell**: `TerrainThemeScope` picks the **whole** theme of the narrowest scope over a cell — the
   shape's own theme, else the map default, winner-takes-all, not a field merge — reading the sketch shape
   footprints the rasterizer produces (a cell → shape → theme resolver, the `TeamTerritory` shape), so it adds
   only the lookup, no new geometry.

   **The resolver answers which orbit image a cell is painted on, alongside its theme.** The rasterizer's
   footprint walk (`SketchRasterizer.ShapeScopeOwners`) records for every cell both the shape that owns it and
   the image of that shape's orbit that claimed it — 0 for the drawn footprint, `k` for the `k`-th axis a
   mirroring group is fanned by — and `TerrainThemeScope.ThemeAt` hands the painter a `CellPaint`: the theme,
   and the turn that image applies to a direction (`DressingSymmetry.TurnCell`, about the origin, since a
   direction has no position to mirror). The image is the fan's and never the fold's, so a shape the author
   drew on the far half of a group that does not mirror is image 0 there and is not turned a second time. A
   cell the map default paints belongs to no shape's orbit and takes no turn.

3. **Bands — the resolver (pure depth math).** Given `(Profile column, resolved Theme)`, compute the vertical
   band assignment: which y-range is bedrock, rim, wall, surface, fill. Every depth and toggle rule lives here
   and nowhere else (TP7/TP8/TP9/TP11/TP12) — bedrock claims the bottom, rim or surface the top, wall the
   exposed riser, fill the remainder; a disabled bucket reroutes down its fallback chain; each band takes only
   what the band above left. Output: an ordered list of `(yRange, bucket)` per column. One pure function,
   unit-tested per column against synthetic profiles.

   **A column starts at its own base, and a layer's base is its own floor.** `ColumnProfile.Base` is the
   lowest course a column's bands run from, and `TerrainPainter.Paint` takes it for **every** layer from
   `BuiltTerrain.FloorByLayer`. The bottom of a board states floor nought wherever it holds ground, so the
   bedrock band is stated there and fill reaches down to it, exactly as before; a storey standing at y20, a
   deck hung over a gorge and a hull flying at y24 each resolve their bands over their own span instead, and
   where a base is stated the resolver emits no bedrock band and lets fill stop there.

   **A layer's limit is its own shapes, and that is a different fact from what a block is made of.** Reading
   the base only off `made` layers left every plain storey resolving from the bedrock course, so its fill band
   claimed the twenty courses beneath it and the only thing between the two was the stone-only invariant —
   which is about whether a block has been finished, not about whether this layer may address it. A ground
   theme filling in plain stone therefore handed its whole column to whatever was drawn above: `y 42..39 Iron
   Block` the viaduct rail, `y 29..27 Stone Bricks` the street lid, `y 26..1 Iron Block` — twenty-six courses
   of city painted as rail, on a board where nothing refused anything. The invariant still does its job at a
   seam; it is no longer the only thing doing it.

4. **Materials — the painter (the pattern seam).** For each band, the bucket's `TerrainMaterial` resolves the
   actual block per `BucketContext` (`x/y/z`, bucket, depth-from-top, team nibble, perimeter arc, the image's
   turn) and writes it.
   The material is the plug-in point: `SolidMaterial`, `BandedMaterial` (surface's grass-over-dirt, a wall's
   vertical bands), `TeamTintedMaterial`, and the patterns `VoronoiMaterial` / `NoiseMaterial` (area) and
   `WallRunMaterial` (perimeter stripes) — composable (each nests any material) and deterministic (hashed from a
   seed and the cell, never RNG, the same discipline as the rest of the generator). Adding a pattern was a new
   `TerrainMaterial` and nothing else; the whole graph serializes through `TerrainThemeJson` under one `kind`
   discriminator.

   **A block a material states turns with the image it is painted on.** The turn rides on
   `BucketContext.Turn`, and a `SolidMaterial` — the leaf every picking pattern ends in — writes its data
   through `BlockGeometry.Turned`, so a ladder, a stair, a log's axis, a wall torch, a fence gate and every
   fronted block stated on the authored half faces the image of what it faced there: under `mirror_x` a stair
   climbing east climbs west and a ladder looking north still looks north, and on the four images of a
   `rot_90` board it takes each quarter in turn. A pattern sampled through the fold (TP21) picks the same leaf
   at every image, and the leaf's turn is what makes the pick face the right way there.

   **A direction a material reads off the ground is already the image's and is not turned.** `LaidLogMaterial`
   and `LogCheckerMaterial` take a log's axis from the wall's own run (`BucketContext.PerimeterRun`, TP20),
   which the profile measures on the image being painted, so a beam course on a quarter-turned image lies along
   its own wall rather than across it. Only their log floor — laid along x where there is no run — is a
   statement, and it turns with the image.

**Why the split holds.** Each kind of change touches exactly one seam:

| To … | touch only … |
|---|---|
| add a depth/toggle knob (TP7–TP9, TP11–TP12) | the `Theme` record + the band resolver |
| add a material pattern (TP13) | a new `TerrainMaterial` |
| scope a theme to a shape (TP10) | the theme-resolution lookup |
| change the geometry (a new edge kind, a new stamp to consult, TP6) | the Profile core |

The core never learns about materials; the materials never recompute geometry; the resolver is the only place
depths interact. The bucket vocabulary — **bedrock · rim · wall · surface · fill** — is the shared contract
every stage speaks. And the interface-relative principle proven for the approach wall (TP6) is the same one
that lets a per-shape theme resolve at a seam rather than over a shape interior: a cell is rim/wall by its
**geometry** and themed by its **owning shape**, so a boundary between two same-height shapes has no rim to
contest, whatever their themes differ on. Every stage is pure over explicit inputs, so each tests directly —
the Profile against the §4 fixtures, the resolver against synthetic columns, the specs on their own — with no
DB and no IO, exactly as the stampers do.

## 5b. The biome — the one colour that costs no block

Everything above decides which block goes where. A **biome** decides nothing of the sort: it is one byte per
column that the client reads to tint grass, leaves, vines and water, so a board painted with biomes varies in
colour without a single extra block being placed. Every chunk carried `plains` before there was a field to
state, and an unstated field still does.

**It is answered per column, and its numbers are in blocks** — the same units a terrain pattern is written in,
so one vocabulary covers both. A chunk carries 256 of these bytes and they need not agree. Answering once per
chunk is the tempting shortcut and it is the wrong one: it turns every field into a grid of chunk-sized
rectangles, and a board a few chunks across has too few of them to hold a pattern at all. A ten-by-fourteen
chunk board is a hundred and forty pixels; the same board is thirty-six thousand columns.

**What a boundary costs is softness, not correctness.** The client blends a biome's tint across a small
neighbourhood, so a region never reaches its own colour within a few blocks of its edge. That is a reason to
choose a **scale** — a field whose features are four blocks across blends into an even wash — and not a reason
to quantise the field. At any scale worth looking at, a boundary reads as a soft edge rather than a lost one.

**A biome field is its own family, not a `TerrainMaterial` read for its id.** A biome is not a block. Reusing a
material would put a block picker in front of a choice between forest and river, and a `solid` of 4 would mean
cobblestone to every reader of the document and forest to the one pass that consumed it. The kinds are named
after the material ones on purpose — `solid`, `cell`, `noise`, so an author who knows what a cell does to a
wall knows what it does here — and both rest on the same `Voronoi` and `PatternNoise` primitives underneath,
which is where the sharing belongs.

The field is map-wide, stated on the layout beside the other finish keys:

```json
{ "biome": { "kind": "cell", "seed": 91, "cellSize": 28, "jitter": 85, "palette": [2, 5, 21] } }
```

`PgmStudio.Minecraft.Palette.Biome` names every biome 1.8 stores — the forty base ids and the twenty-one
mutations past 128 — with the grass, foliage and water colours each tints with, read off the 1.8 colour maps
at the biome's temperature and rainfall; mesa, swampland and roofed forest override the maps, and a mutation
takes its parent's colours. Many are one colour — plains and beach, the eight frozen and cold biomes, every
desert and savanna — and all are listed anyway, so a document names the biome it means. `GET
/api/terrain/biomes` answers each with its three colours and the biomes it shares them with, since two of one
colour side by side are one biome to a player. The pass runs after every pass that could add a chunk — a chunk arriving later would otherwise
keep the plains it was created with — and folds every column through the board's symmetry the way the painter
folds every cell (TP21), so a mirrored board answers one biome at a cell and at its image rather than putting
a desert against a forest across the axis. **On a mirrored board the field therefore only varies over the
primary half**, which is the half a scale should be chosen against.

**A field is a library row, picked rather than authored where it is applied.** Choosing a kind, a scale and
a palette is the same weight of decision a material recipe is, and the same thing worth naming once and
reusing — so a field is a row in the biome library (`docs/tools/library.md`), and the map states which one it
copied. One flat pattern is seeded per biome, so a board that is simply desert is a pick with nothing to author. A map takes a **snapshot** the way it takes a theme: `biome` holds the field itself and
`biomeSource` the row it came from, so editing the library retints nothing already built.

**Swampland paints itself, and no other biome does** (author, confirmed in 1.8.9 and in WorldEdit). Vanilla
gives swampland — and swampland M — its own grass colour noise, choosing between a brown and a dark green over
large cells, so its ground reads splotchy whatever a field says about it. It is the one biome that cannot show
a flat colour, which makes it a poor choice for a region meant to read as one thing and a good one where
mottled ground is wanted.

**The studio's pictures show it.** The block palette's stored colours carry a temperate tint baked into every
biome-coloured block, so a render tints by *rescaling* that — dividing the reference tint out and multiplying
the biome's in (`BiomeTint`) — rather than by holding a second table of colours. A block whose texture is
nearly white, the grass block, therefore comes out as the biome's own colour; one with a colour of its own
keeps it and shifts. Which blocks read which of the three tints is `BlockTints`: the grass colour for the
grass block, the short plants and sugar cane, the foliage colour for vines and for the four biome-tinted
woods' leaves, and the water colour, which only swampland moves off white. Spruce and birch leaves are
deliberately absent — the game tints those constantly, so they are the same green in a desert as in a jungle.

Two surfaces read it, and both take the biome off the world the pass has already painted rather than resolving
the field a second time: the Palette phase's **Blocks overlay**, whose swatch is keyed by the colour a column
resolved to rather than by the block pair, and the **3-D preview**, whose column palette is keyed the same
way. Swampland is approximated rather than reproduced: its two colours and the scale of its mottling are
vanilla's, and the field that places them is the studio's own `PatternNoise`, so the picture shows that swamp
is two-tone at about the right size without claiming to be the same splotches the client will draw.

**The Palette phase is where a board's field is chosen.** It sits in the board defaults beside the map default
theme, because it is the same kind of statement: what every column falls back to. It is a select over the
library's rows and nothing more — the kinds, the numbers and the palette are the library editor's, where there
is room for them.

## 6. Extensions

The base model (TP1–TP6) and the per-column extensions below share one **resolution order** (`TerrainPainter.Resolve`):
the bedrock floor is claimed first (it sets how much stone a column even has), then from the top down the rim
(on an edge) or the surface stack (on an interior), then the wall fills the exposed riser below the rim to the
drop, and **fill** — the required base — takes every block no enabled bucket claimed. Every band takes only
what the band above it left and the bedrock floor always wins the bottom, so a short column runs out of stone
gracefully rather than overlapping. Two rules are orthogonal to the depth stack and both are built: the theming
*scope* (TP10) and the material *patterns* (TP13), which slot into the material seam.

- **TP7** *(built)* *Rim depth is configurable; the wall takes the rest.* The rim is the top **`Rim.Depth`**
  blocks of an edge column, not always one (2 or 3 are ordinary). The wall then occupies the remaining
  exposed height **below** the rim, down to the drop. The rim never overrides the bedrock floor: it is clamped
  to the stone available above bedrock, so a column with only one paintable course is all rim and no wall, and
  the bedrock course is never recoloured. Default `Rim.Depth = 1` — the base model. Depth lives on the bucket's
  `BucketSetting`, not a loose theme scalar, so the rim and the surface each carry their own.

- **TP8** *(built)* *Bedrock floor thickness is configurable, in two modes.* The bedrock floor (`BedrockSpec`)
  is that many blocks up from y=0, at least **1**, never more than the column is tall. It is claimed before
  anything else, so rim, wall, surface and fill all divide only the stone it leaves — and when the thickness
  equals the column height (a piece exactly as tall as its floor), **no stone remains and rim and wall stop
  altogether**. Two ways to set it: **absolute** (a fixed block count, `BedrockSpec.Absolute`), or
  **terrain-relative** (`BedrockSpec.TerrainRelative`) — you name the intended *terrain depth* (how thick the
  painted stone shell should be measured down from the surface) and the bedrock takes the rest of the column,
  `thickness = columnHeight − terrainDepth`, per column. Terrain-relative keeps the dressed shell a constant
  depth over uneven ground (thick bedrock under a tall plateau, thin under a low one).

- **TP9** *(built)* *Wall on terrain-to-terrain faces is a toggle.* The void-facing wall is fundamental, but a
  face between two **terrain** pieces is exposed to air too — the mid-island case where one piece docks a
  neighbour four blocks shorter shows raw stone on the taller piece's inward side. That face is wall when
  `WallOnTerrainFaces` is on: with `Rim.Depth = 1`, an adjacent height difference of **≥2** leaves, after the
  one rim block, one-or-more wall blocks on the taller side (a difference of 1 is covered by the rim alone, no
  wall). Off, only void-facing faces paint and internal risers stay fill/stone.

- **TP10** *(built)* *Theming is scoped: a map default, overridden per shape.* One theme covers the board as
  the **map default** — the lower layer, covering every cell no narrower scope claims — and a theme also
  attaches to a **sketch shape**, the higher one. A cell resolves to exactly one theme, **whole**, by the
  narrowest scope covering it: **shape assignment › map default**. A scope supplies a complete theme, not a
  field patch — every theme field already has a default, so "one theme applied" is the whole thing, and the
  lower layer is simply ignored for that cell.

  The resolution mirrors the team-ownership decomposition (`TeamTerritory` / `IslandTeams`): the semantic
  assignment is stored on the sketch layout, the geometry is resolved at export. The layout carries a **theme
  registry** (`themes`, `themeId → theme JSON`) and the **map default** (`mapTheme`), and a shape carries the
  id of the theme it takes (`shape.theme`). At export `TerrainThemeScope` walks the rasterizer's own shape
  footprints — the primary plus every orbit copy, since a mirrored image keeps its shape id — and hands the
  painter a per-cell `themeAt(x, z)` instead of one theme, carrying the turn of the image the cell lies on (§5);
  an image carries **what its shape states** as well
  as where it stands, both grains of it, because the resolver asks a shape whether it states a `theme` or a
  `material` and an image that answers neither is ground the map default finishes; because the band resolver and the materials already
  run per column against one theme-agnostic `ColumnProfile`, the per-cell lookup needs no new geometry. A
  layout that themes nothing resolves to a constant map default and allocates nothing per cell.

  **The scope is the shape, rasterized fresh at export**, so reshaping a shape moves its paint with it — which
  is the whole reason the scope keys on sketch geometry rather than on a plan piece frozen at compile. Where
  two themed shapes overlap the **smaller** — the more specific — wins; a subtract and a role-tagged structural
  shape are never scopes, since neither places terrain of its own.

  "Resolved at interfaces" then falls out with no special case: a shape's rim and wall appear only where
  **its** cells are edges (the profile already computes that per cell), a shape dead-centre among same-height
  neighbours has no edge and so no rim or wall the way an interior column does, and a seam between two
  differently-themed shapes is borne by the **taller** side's edge cell — so that cell's shape, and its theme,
  paint the seam, unambiguously.

  Authored in the Sketch tool's **Theme** phase (`docs/tools/sketch.md`): Create edits a theme against live
  previews, Apply assigns it to a shape or to every shape of a group, and the map default is named beside
  them. A plan states no paint at all — `themes`, `mapTheme` and `themeScopes` on a plan document are dropped
  on parse.

- **TP11** *(built)* *The surface is a banded stack with its own depth.* Not one block: an ordered run of
  layers (`BandedMaterial`) claimed from the top of an interior column — the seeded Meadow finish's being
  **one grass over two dirt**. It has a total depth (`Surface.Depth`) like the rim, and the same clamp: it
  cannot descend past what the bedrock floor leaves (bedrock takes priority), so a shallow column drops the
  surface stack's **deepest** layers first and keeps the topmost. Below the surface, fill takes the rest.
  Default `Surface = BucketSetting(SolidMaterial(Stone), Depth: 1)` — a bare depth-1 band, not a stack; a theme
  states a banded surface by naming one.

- **TP12** *(built)* *Surface, rim and wall are toggleable; fill is required and is the fallback.* Fill always
  claims every block no enabled bucket took, so a theme is never partial. The fallbacks follow the treatments'
  roles: turn **wall** off and its riser blocks become fill; turn **rim** off and its top blocks fall to
  the **surface** stack first (an edge then reads as surface right up to the lip), and to fill only if
  surface is off too; turn **surface** off and its blocks become fill. So any block resolves to its own
  bucket if enabled, else the next treatment down that chain, else fill.

- **TP13** *(built)* *Buckets take patterns, not just a block.* A bucket's material can be a **pattern** that
  varies the block across the bucket's cells, at the same seam as a solid — each entry itself a material, so a
  pattern nests a team tint or another pattern. Six of them, in two families plus the wall's own.

  The **region** patterns tile the footprint with a jittered grid — one deterministic seed point per grid cell
  of period `CellSize`, every block belonging to the nearest region, pure per cell with no global precompute —
  and differ in what they do with that tiling. **`VoronoiMaterial`** takes an ordered list of `Bands` measured
  **inward from the cell boundary**: band 0 sits on the boundary and so draws the grid as one connected network
  of lines, each later band is a concentric ring further in, and the last takes the middle. A cell too small to
  reach a band never shows it, which is what gives cell size a meaning — small cells come out filled by whichever
  band they did reach. Depth is the Worley `F2 − F1` gap, whose contours are hyperbolic rather than straight, so
  the inner bands round off the cell's corners while the outline stays sharp. **`CellMaterial`** takes the same
  regions and gives each *whole* region one material from a palette, having first displaced the lookup position
  by a noise field of its own (`Warp`) and loosened the sites off their grid squares (`Jitter`). Where a voronoi
  draws a diagram, a cell draws a fabric: flat organic patches, any two of which may meet.

  The **field** patterns cut a fractal field into bands by an ordered ramp of N `Stops`, so `n` stops give `n`
  materials and only neighbouring stops ever share a boundary. They differ in one thing: how each octave is bent
  before the sum. **`NoiseMaterial`** leaves it alone — cloudy regions fading into one another.
  **`TurbulenceMaterial`** takes its distance from the midpoint, folding the field at every crossing into a
  crease: billowed, marbled bands. **`ElectricMaterial`** inverts that fold and squares it, so the crossings
  become thin branching filaments with everything else falling away from them. The sum is normalised by its own
  deviation rather than by its amplitude total, which is what keeps the spread constant as `Octaves` rises —
  dividing by the amplitude total averages independent samples, so the field crowded towards its middle and the
  first and last material an author named all but vanished (measured at 1.0% each at five stops, three octaves).

  Every area pattern — both region patterns and all three field patterns — carries a **`Rise`**: the vertical
  period of its field in blocks, or 0 for none. A pattern of the plane answers a whole column at once, so it
  decides the ground and leaves a wall face as vertical stripes, which is what a wall-run draws on purpose and
  what an area pattern drew by accident. A positive rise samples the field over the *volume* instead, at that
  vertical period, so a wall carries the same fabric its surface does. The period is separate from `CellSize`
  or `Scale` because terrain is a slab — hundreds of blocks across and a dozen tall — so cells as tall as they
  are wide would put barely one layer of them in a wall. It defaults to 0 for two reasons: it is the more
  expensive field (a volume voronoi searches the 3×3×3 neighbourhood, three times the sites of the plane
  search, and measures 3.4× the plane's wall-clock over a whole board's paint — 1114 ms against 331 ms), and on a surface one to three courses deep
  there is nothing for it to vary. It earns its cost on the buckets that are tall, which are the wall and the
  fill. A volume octave is measurably narrower than a plane one — trilinear interpolation averages eight
  lattice corners where bilinear averages four — so a risen field carries its own mean and deviation, without
  which its outer stops would starve exactly as the un-normalised fBm's did.

  **`WallRunMaterial`** is the wall's own: a list of `(material, length)` runs that repeat in order along the
  **void-facing perimeter**, reading the arc index the profile assigns each outer-wall column, so any number of
  stripes of any widths cycle continuously around every corner (a cell off the outer wall reads as arc 0, the
  first run). A wall's *vertical* bands up the riser are the existing `BandedMaterial`.
  **`WallDiagonalMaterial`** (TP17) is that same cycle sheared: each course begins `Slope` cells further round
  the loop than the one beneath, so at a slope of one a stripe travels one cell along per course up — 45° on a
  square-blocked face — while larger slopes lay it flatter, a negative slope leans it the other way, and zero is
  the vertical run again. The shear reads world height rather than height above the footing, so two walls of
  unequal height standing together meet with their diagonals in line.
  **`CheckerMaterial`** (TP17) alternates two materials over squares `Size` on a side, laid **in the face it
  paints**: the perimeter arc and height on an outer wall, the two ground axes anywhere else. That choice is the
  same one `Rise` answers for the area patterns — world x and z everywhere would answer a whole column at once
  and come out as stripes down a wall rather than squares on it. Square indices are floored rather than
  truncated, since a truncating divide folds at the origin and seats two squares of one colour together there.
  **`LogCheckerMaterial`** (TP20) lays that same board with **one** log and varies how it is turned rather than
  what it is made of: upright on one square, on its side on the next, so the grain runs vertically and then
  across and a single block reads as a woven board. It is its own material rather than a checker over two
  solids because the two squares are one block and two orientations, and an orientation is not something a
  solid can carry — a log's data nibble *is* its axis, so a material resolving that nibble from the cell's
  coordinates would turn every log the same way and paint a flat patch of wall. **A log on its side lies along
  the wall, never across it**: the axis decides which two of its six faces are the sawn ends, and a log laid
  across a wall puts one of them straight out at the viewer. The wall's own run answers that — the third
  perimeter fact beside the arc and the turn (`GridBoundary.RunAt`), taken from the chord over the same window
  the turn is measured on. A **corner** has faces on both axes and no lying log shows bark to both, so it
  stands, which is what a timbered corner post is anyway. Off a wall there is no face to protect and the
  squares read as bark against sawn end, which is a log floor. The pattern is the timbering nearly every
  hand-built house on the corpus uses; `alpine_mining_ii` does it in acacia, and the rule that a horizontal
  log runs along the wall was read off its walls rather than guessed.
  **`WallFrameMaterial`** (TP19) inks the top and bottom courses and the corners of the shape the wall wraps,
  filling the panel between. A corner is a **turn**, not a change of direction — the profile measures each
  boundary column's bend over a span either side (`GridBoundary.TurnAt`, TP18), which cancels the raster's
  staircase and leaves curvature, so a vertex reads its exterior angle and one threshold separates a corner
  from a curve. A shape drawn round reaches it nowhere and the frame becomes its two courses, which is a layer
  stack. Every choice is a
  deterministic hash of a seed and the cell — never RNG — so a map exports the same pattern every time. The
  slice was cleanly separable exactly as planned: a pattern changes only *which block* a cell resolves to, never
  *which cells* are in the bucket, so TP1–TP12 (the geometry) were untouched — the one new geometric fact is the
  outer-perimeter arc (below).

- **TP21** *(built)* *A pattern samples the cell folded into the board's primary image.* A pattern is a
  function of position — a voronoi asks which site is nearest, a field asks what the noise reads — so on a
  mirrored board a cell and its mirror ask about two different places and come out two different blocks. The
  fault is not in any one pattern; it is in the coordinate every pattern reads. What a mirrored map claims is
  that its halves are the same ground, and the ground includes what it is made of, so a floor pattern that
  does not match across the axis and a middle that is not symmetric with itself are the map failing its own
  claim.

  The painter therefore hands each column a **sample point** (`BucketContext.Sample`) beside the cell it is
  painting: the cell put through `OrbitScatter.Canonical` — the same fold the dressing pass already scatters
  props on — which answers the one member of a symmetry orbit that stands for all of them. Every cell of an
  orbit samples that member, so every cell of an orbit resolves to the same block; a cell on the axis is its
  own representative and folds to itself. The fold is of the **plane** only, because no symmetry mode this
  studio has turns the vertical: a risen pattern (TP15) samples the folded column at its own height, so a wall
  carries the same fabric on both sides while still varying up its face.

  The cell being painted is untouched — `Sample` sits beside `X`/`Z` rather than replacing them — because the
  two are different questions. Where a block is written is a fact about the world; where its material is read
  from is a fact about the board's symmetry, and a context built off a world with no orbit to fold into (a
  style swatch, a house course, a board authored freeform) samples its own cell, which is the answer it had
  before there was a fold at all. A **team-tinted** material is the one thing that must *not* fold: it reads
  `TeamData`, which is a fact about the cell, so each side keeps its own colour under a pattern the two share.
  The fold is taken once per column rather than once per block, since it does not depend on height.

  The same point is handed to the two dressing materials resolved at world cells — a path's **pave** and a
  fluid prop's **bank** — so a cobbled road is cobbled the same way on both sides. A boulder needs nothing:
  it is built in its own local frame and turned into place, so its material was already asked in coordinates
  its images share.

## Rule catalog

| id | rule |
|---|---|
| **TP1** | The rim is one block — the top of an edge column, at `surfaceTop − 1`. |
| **TP2** | Edges are found over the 8 neighbours (void or lower), so a reentrant corner never gaps. |
| **TP3** | `rimEdges` picks the edge test: `void` (only where the footprint meets the void — no lip on the treads of a stacked body), `drop` (the default — void or lower), `boundary` (the full plateau outline, also lipping edges facing a room or a taller plateau). |
| **TP4** | The wall is the exposed riser, `y ∈ [drop, surfaceTop − 2]`; buried stone and the y=0 bedrock course are left. |
| **TP5** | The interior is the top course of every non-edge column that nothing rests on. |
| **TP6** | A stamped structure (piece-relative room/cube, or the interface-relative bedrock approach wall) is height-bearing: never painted, never a drop (no open lip, no clay behind it), always a closed-rim edge. The exclusion is of the **course**: only the stamp's own blocks are kept, and the ground under it is classified and painted like any other column. |
| **TP7** | Rim depth is configurable (`Rim.Depth`, default 1); the wall takes the height below it, and the rim never overrides the bedrock floor. |
| **TP8** | Bedrock floor thickness is configurable — absolute, or terrain-relative (bedrock = column height − intended terrain depth); ≥1, ≤ column height. When it equals the height, no rim or wall. |
| **TP9** | A toggle paints wall on exposed terrain-to-terrain faces (adjacent height difference ≥2 after the rim), not only void-facing ones. |
| **TP10** | Theming is scoped: map default › shape, winner-takes-all (whole theme). A `themes` registry + `mapTheme` + each shape's own `theme` on the sketch layout; a per-cell `themeAt` resolver (`TerrainThemeScope`, the `TeamTerritory` shape) walking the rasterizer's shape footprints at export, the smaller shape winning an overlap. Authored in the Sketch tool's Palette phase. Resolves at interfaces with no special case. |
| **TP11** | The surface is a banded stack to a configured depth (`Surface.Depth`; one block of stone by default, grass over two dirt in the seeded Meadow finish), clamped by the bedrock floor. |
| **TP12** | Surface, rim and wall are toggleable; fill is required and claims the rest. Rim off → surface, then fill; wall/surface off → fill. |
| **TP13** | Buckets take patterns, not just a block. Region: `VoronoiMaterial` (bands inward from the cell boundary — band 0 is the grid line, the last is the middle, a small cell never reaches it), `CellMaterial` (one material per warped region). Field: `NoiseMaterial` · `TurbulenceMaterial` · `ElectricMaterial` (an N-stop ramp over a fractal field, bent plain / folded / ridged; spread held constant across octave counts). Wall: `WallRunMaterial` (N stripes wrapping the void-facing perimeter arc). All deterministic, and each entry nests any material. |
| **TP14** | A theme is authored as a form, not as JSON: one section per bucket carrying its toggle, its depth and a material editor that switches the bucket between every kind and recurses into the materials a composite nests. Blocks are picked from `TerrainPalette` — the curated offer list, named and coloured by `BlockPalette`, so a swatch cannot promise a colour the export will not place — with the three sixteen-shade colour families offered as a colour row rather than forty-eight dropdown lines. The offer is not a restriction: a block it does not carry is typed as an id/data pair beside the name. The editor writes the theme node itself, so there is no second model of a material; every edit re-renders the server swatch through the real materials. |
| **TP15** | Every area pattern carries a `Rise`: the vertical period of its field in blocks, 0 for the plane. At 0 a column resolves to one block and the pattern decides only the ground; above it the field is sampled over the volume, so the wall and the fill carry the pattern too. Off by default — it is the more expensive field and a three-course surface has nothing to vary. A volume field carries its own octave statistics, so its outer stops hold. |
| **PT1** | *A block that surfaces ground is never painted below the course it surfaces.* Grass, podzol, mycelium and farmland are each exactly one course thick in the world — what lies under one is soil — so a bucket deeper than a course filled with one writes it into every course of its depth, and the ground comes out made of its own skin. The rule is about **depth**, which is where a theme's materials and its buckets meet: a `banded` material is a stack and may carry a surfacing block as its **top band at one course**, which is what the seeded Meadow finish's grass-over-two-dirt surface does; every other kind is a **pick**, so whichever block it picks fills the whole depth and a surfacing block cannot go in one at any depth over one. The fill claims everything under the buckets above it, so a surfacing block there is buried by definition. Refused where a layout is stored, alongside the house styles (`docs/tools/sketch.md`'s Refusals); podzol is answered by its variant, since it shares an id with the dirt under it. |
| **PT2** | *A pattern states a band, a stop or a side and carries no material in it.* The three pair-carrying members — a `banded`'s `stack` band, a `voronoi`'s `bands` entry and a wall run's stripe — are each a value type, so an entry naming only its depth or its width binds with an **empty** material rather than refusing to bind at all; a bare list of materials handed to `bands` by analogy with `noise`'s `stops` produces exactly that, one empty band per entry. Nothing reads the member until the painter does, by which time the world is being built, so it is looked for where the layout is stored. The finding names the path to the member (`fill.bands[1]`). |
| **PT3** | *A sampled pattern's brush is finer than the blocks it paints.* A `cell`'s and a `voronoi`'s `cellSize`, and a `noise`, `turbulence` or `electric` field's `scale`, are the period the pattern varies over in **blocks**; below two it changes faster than the ground it is laid on can show, every block is its own feature, and the pattern reads as noise at any distance however good its palette. The floor is **2** and it is a guard against a pathological number rather than a judgement about taste — how coarse a brush should be is the author's, and only a brush finer than one block is nobody's; the shipped presets sit at four to ten and a test holds every one of them silent. Asked of every pattern in the tree, so a fine field nested in a coarse voronoi's band is named where it sits (`fill.bands[1].scale`). A `checker`'s square and a wall run's stripe are **drawn** rather than sampled — geometry an author placed at the width they meant — so neither is asked. |
| **PT4** | *A sampled field paints a face and states no vertical period.* A field of the **plane** gives every block in a column the same answer, which is a fabric read from above and a run of vertical stripes read edge-on; a `rise` is the vertical period that samples the volume instead and gives a face its grain. Asked of both tall buckets. The **wall** is a face by definition, and is asked only where it paints. The **fill** is the face every cut through a board leaves — a cliff, a tunnel, a void edge — and is the bucket a shape's own `material` reaches, so it is asked the same way; a fill flat through its whole depth stripes exactly where a player stands closest to it (author). Every band of a stack is asked whatever its thickness: a course sits against the courses around it, so a field flat through one still meets its neighbours in a straight seam, and **a rise is never nought on a face**. Only a **sampled** field is asked, which is the five kinds that carry a `rise` at all — `voronoi`, `cell`, `noise`, `turbulence`, `electric`. Everything else is **drawn**: a `checker`'s square, a `logChecker`'s, a `wallRun`'s stripe, a `wallDiagonal`'s, a `wallFrame`'s edge and a `laidLog`'s axis are geometry an author placed and each already states what it does with height, while a `solid`, a `banded` and a `teamTint` vary with something that is not position. None of them has a rise to state and none is asked for one. The committed bodies give the number its scale — two or three blocks against a `cellSize` of nine or ten, so the fabric turns over every few courses without the face reading as noise. *The pair the finding was read off separates on it: `probe-plains-1` raises nothing across its eight themes, `probe-plains-2` eight across its five and on 31 of its 39 shape materials — one agent gave every field a rise by hand, the other shipped striped tunnel walls. Three of the ten probe boards raise nothing on their themes at all.* |
| **PT5** | *A team tint paints land more than one team enters.* The tint is one colour per canonical island, which is what makes it readable — a player standing anywhere on a landmass knows whose it is — so an island two teams' spawns stand on wears whichever team the ownership resolved, everywhere, and on a board whose ground is a single landmass that is the whole map. `TeamTerritory.Shared` names those islands off the same decomposition the tint paints through and `Materials.TintsByTeam` walks a material tree for the tint itself, since one sits as readily inside a pattern or a band as at a bucket's root and a bucket its own toggle turns off states no colour. Asked of the themes the painter **resolves**, on the shared island's own cells, so a registry theme no shape applies never raises it and a board with no shared island never takes the walk; the finding names the island, the teams, the colour and how many cells wear it. A **complaint on a built world**, because the map builds and the answer is the author's: ownership per structure with a shape's own theme, a split in the land, or the tint left off the terrain. |
| **TP22b** | **A tone family is a colour, and a block is also a texture.** The palette answers one mean per block, which is the right answer for a pixel and a poor one for a choice: `stone` and `cobblestone` are four counts apart per channel and differ by a factor of **2.5** in contrast, and `stone_andesite` and its polished variant are four apart and close in contrast, separated only by a bevel. So each block also carries, **per face**, the sprite it wears and what that sprite reads as — `contrast` (the standard deviation of luma over the sprite's opaque pixels), `colours` (distinct RGB values in its 256: five is a hand-picked ramp, two hundred a generated field) and `construction` (`inlaid` · `masonry` · `tiled` · `panelled` · `bevelled` · `dithered` · `ramped` · `grained-x` · `grained-y` · `flat`, not exclusive). **Two faces because a theme paints two**: the surface and rim buckets write the top, the wall and fill the side. Sandstone, smooth sandstone and the double sandstone slab all wear `sandstone_top`, so a *surface* pattern built from two of them holds one block whatever the document says, while a *wall* pattern from the same two holds two. Measured off the 1.8 textures and stored as a table (`BlockLookData`) rather than computed: the sprites are Mojang's and are not in the repository, which is what makes the numbers a result worth committing — the same division the mean colours already sit under. A biome-tinted block is greyscale in the file and tinted at render, so `grass_top` reads here as the grey it is stored as while its swatch carries the tint; `grass_side` needs no such caveat, shipping with its green fringe drawn in. Served on `GET /terrain/blocks`, with `GET /terrain/looks` naming the construction words. |
| **TP16** | `TerrainPalette` is grouped by **tone family** — the set of blocks that read as one ground with a texture — and a family is the unit a material's list is filled from: one entry per block, in the family's light-to-dark order, replacing what the list held. An author then removes the blocks that ground does not use, which is shorter than picking each one by hand. Only full cubes are named; an ore sits with its stone, planks are in where logs are out, and bedrock has no family because it is the map's floor and the shell of its walls. Where colour and use disagree the use wins — gravel is cobble, not grey stone, because it is laid at the water's edge. **A neutral family holds neutral blocks**, though: where a family's own colour is a grey every block in it has to read as one, since asking the picker for the pale grey and being handed a yellow-tan is the swatch lying about what it offers — which is why mushroom pores and stem sit with sand, whose colour they actually read as, and the two caps with dirt and rust, and why a test holds every grey family to it with the two by-use exceptions named rather than derived. The same table names ground in the surface analysis, so what an author paints and what a report measures cannot drift apart — which is what makes the table's completeness load-bearing: `SurfaceReport` counts a full cube no family names as **unnamed material** and legends it magenta, so a block missing from a family reads as a fault in the board rather than as a hole in the vocabulary. Two things follow. A **data variant** of a claimed id is claimed too wherever it reads as the same ground — smooth sandstone beside sandstone, chiselled stone brick beside stone brick — and the **blocks a board's own fixtures are built of** are named, since an iron block left out put a permanent magenta speck on every board carrying an iron cube. |
| **TP17** | The wall's stripe cycle is also read sheared and squared. `WallDiagonalMaterial` starts each course `Slope` cells further round the perimeter than the one beneath, so a stripe travels one cell along per course up at slope 1 (45° on a square-blocked face), lays flatter as the slope rises, leans the other way when it is negative, and is the vertical run again at 0 — read off world height, so two walls of unequal height meet with their diagonals in line. `CheckerMaterial` alternates two materials over squares `Size` on a side, laid **in the face it paints**: the perimeter arc and height on an outer wall, the two ground axes anywhere else, since world x and z everywhere would answer a whole column at once and come out as stripes down a wall rather than squares on it. Square indices are floored rather than truncated, so the board does not fold at the origin. |
| **TP18** | A corner is a **turn**, not a change of direction. A wall exists only as squares, so a boundary that is not axis-aligned is drawn as steps and its direction changes at nearly every cell; the profile instead measures how far the boundary bends over a span either side (`GridBoundary.TurnAt`), which cancels the staircase and leaves curvature. Each boundary column carries that angle (`BucketContext.PerimeterTurn`) beside its arc, so a material asks one threshold and a shape drawn round reaches it nowhere. |
| **TP19** | `WallFrameMaterial` inks the top and bottom `Thickness` courses and the corners of the shape the wall wraps, filling the panel between. `Angle` is how sharp a turn (TP18) has to be to be inked, and the same number sets how far the ink wraps round each corner, because the measured turn ramps to a vertex rather than switching on at it. A circle reaches no usable threshold, so it has no corners and the frame falls back to its two courses — a layer stack, which is the right answer for a shape with nothing to pick out. A wall too short to hold two courses is all edge. |
| **TP20** | `LogCheckerMaterial` lays a checkerboard with **one** log and varies how it is turned rather than what it is made of: upright on one square, on its side on the next, so a single block reads as a woven board. Its own material rather than a checker over two solids, because the two squares are one block and two orientations and a log's data nibble *is* its axis. **A log on its side lies along the wall, never across it** — the axis decides which two faces are the sawn ends — so it takes the wall's own run (`BucketContext.PerimeterRun`, the third perimeter fact beside the arc and the turn); at a corner no lying log shows bark to both faces, so it stands. `LaidLogMaterial` is that pattern with one of its two squares taken away: the beam course running through the masonry everywhere. |
| **TP21** | A pattern samples the cell **folded into the board's primary image**, not the cell itself. Every pattern is a function of position, so on a mirrored board a cell and its image sample two different places and resolve to two different blocks — a floor that does not match across the map and a middle that is not symmetric with itself. The painter fills `BucketContext.Sample` with the cell put through `OrbitScatter.Canonical`, the one member of a symmetry orbit that stands for all of them, so every image resolves alike and a cell on the axis folds to itself. The fold is of the plane only — no symmetry mode turns the vertical — so a risen pattern (TP15) samples the folded column at its own height. The cell being painted is untouched: a context with no orbit to fold into (a style swatch, a house course, a freeform board) samples its own cell. A team tint does not fold, since `TeamData` is a fact about the cell and each side keeps its colour. The same point is handed to a path's pave, a fluid prop's bank and the flora overlay's own fields (`decoration.md` §3); a boulder needs none, being built in its own local frame and turned into place. |
| **TP23** | A theme may say **its edges are the ground's** (`edgesFromGround`). A theme is a whole column — bedrock, fill, wall, rim, surface — which is the right shape for a theme that *is* the ground and the wrong one for paint laid **over** it: a road marking, a worn patch, a stroke. Scoped to a shape lying on a landmass, such a theme takes that landmass's own top course and its face with it, so a stroke reaching the board's edge repaints the rim and runs its own material the whole height of the exposed wall — the map's own face restated in paint, and taller the deeper the drop. With the word set the shape keeps its `surface` and its `fill` and takes every **geometry-chosen** bucket from the map default: the rim, the wall, `rimEdges` and `wallEnabled`, resolved as `TerrainTheme.OverGround` at the moment the scope is read rather than stored composed, since the same paint on a board with another default takes that board's edges. Bedrock is the ground's for `TP22`'s reason: what paint a cell wears does not decide where the world's floor is. Unset — the default — a theme owns its whole column exactly as before. |
| **TP22** | A shape may state a **`material`** in place of a theme: one `TerrainMaterial` painted over its whole span, with no rim, no wall and no surface depth. A theme chooses its bucket per column by whether that column is an edge, so on a shape with no interior column — a stilt, a kerb, a tread, a rail — only the rim and the wall ever paint and the theme's own surface is nowhere on it; `material` is the statement for a thing that is *made of* something rather than ground with a top and a face. It reaches the painter as `TerrainTheme.OfMaterial` — the material in `fill`, the three geometry-chosen buckets off — which leaves one band over the shape's span, so a depth-axis stack reads from the shape's own top. It is a **shape** word about paint and says nothing about walking: `kind: "made"` is the *layer* word that takes a thing out of the walks and out of the ground everything rests on, and a stair needs the paint without the exile. A theme scoped to a shape it cannot show on is `SK23`, grouped per layer and theme; stating both is `SK24`. |
| **TP24** | Every paintable column carries how steeply its surface is inclined (`ColumnProfile.Slope`, `BucketContext.SlopeDegrees`): Horn's 3×3 gradient over the surface tops `TerrainProfile.SlopeWindow` cells either side, in whole degrees from level, 0–89. A ramp climbing one block a cell answers 45 exactly and level ground 0. A neighbour off the footprint or carrying a structure reads as level with the cell itself — the void is not a slope, and a building's roof is not the terrain's gradient (TP6's exclusion, applied to the same walk). `BandAxis.Slope` reads it, which makes a band stack an **angle mask**: a thickness on that axis is a span of degrees, not a count of blocks. It is the only thing in the model that tells a 45° hillside from a flat field — such a surface has no exposed riser, so the wall bucket never sees it and every other axis paints the two alike. The whole column takes the answer its surface gave, so a face's fill and the block on top of it resolve to the same band. **The window is two** because a gentle slope on ground quantised to whole blocks is a staircase, and a one-cell window reads the stair rather than the grade: it answers 27° on each riser and 0 on each tread, so a uniform grade paints speckled and a lone contour paints a stripe. A sustained slope reads the same angle at any window, so widening costs it nothing; a face softens (a six-block drop reads 72° at one, 56° at two, 45° at three) and that is what bounds it. `GET /map/{slug}/incline` is the reading — the tens of degrees per cell, and how much ground stands in each ten — and `?window=` tries another without rebuilding. |
| **TP25** | A column something rests on — a higher layer's ground, a made thing's whole block or a stamp in the course over its top; a liquid counts, a block that does not fill its cube does not — has no rim or surface: the wall takes its top where exposed, the fill where not. A covered neighbour bounds like a structure: never a drop, always a `boundary` edge. |
| **TP26** | A height stack may **follow the ground** (`follow`, 0–100%): its datum is `from` plus that share of `TerrainProfile.Ground`, the layer's surface averaged over the footprint cells `reach` either side (16 unstated, at most 64; void is not ground). A wide reach keeps the land's broad tilt and lets a hill cut the bands, a narrow one lays them along every bump. Read at the folded cell (TP21); with no ground supplied — a swatch, a house course — the stack reads world Y. `follow` 0, the default, is the level stack. `dip` (`[east, south]`, blocks of lift per block from the world origin) and `fold` (blocks of noise lift, cells of 24) add to the same datum and are read at the same folded cell (WE171). |
| **TP27** | The surface may state `soil`, its depth by slope — the first entry the column's slope is under gives its courses, none steeper than the last, so the rock under it shows on a face — and the paint reads a cell level with three of its four neighbours as a tread of at most 30° below 60° (`TerrainProfile.LedgeTread`, `LedgeFace`). |
| **TP28** | A layout's `paint[]` lays a material over a column's top courses where its slope, its y, noise or nearness to a modifier or a place say so; the first rule a column meets wins over its theme, a shape stating its own `material` takes none, and bedrock is never laid on (§3.1b). |
| **TP29** | A connected patch of one decided surface smaller than its theme's `patchFloor` (12 unstated, 0 keeps every patch) takes the surface most of the kept ground round it holds, decided for every column before any is laid; a column a held rule decided is never settled, and ties go to the least folded cell so a symmetric board settles alike (§3.1c). |
| **TP30** | A theme's `snow` `{above, depth, reach}` lays snow after the props on ground columns only, into air: the ground averaged over `reach` plus `depth` eighths, its surface at most one eighth over a neighbour's unless its own ground stands higher, one eighth beside where the snow ends, and never over two blocks (§3.1d). |
| **PT6** | *Snow rests on a tree, or a column of snow is more than two blocks high.* A world check over the built board: every standing tree's blocks (`DressingPlacement.TreeOutlines`) with snow directly over one, each named with the snow's coordinates, and the ground columns holding a run of snow over `SnowColumnMost` blocks, counted with the first. A complaint. |
| **PT7** | *A paint rule is held to nothing.* Its `near` names a modifier the layout does not state, a place the map's places do not hold, both or neither, so it lays nothing. A document check and a complaint. |
