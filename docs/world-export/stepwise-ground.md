# The stepwise ground

**A stepwise ground is a ground made in steps, each step's result kept, and the studio builds on it the way it
builds on a sketch's ground.** A `StepwiseGround` (`PgmStudio.Domain`) holds the board, the blocks of its drawn part
as each step left them, and the record of what each step did. `BuildGround.OfSteps` turns the last ground step into
the `BuildGround` that `WorldBuilder.BuildOn` takes, and everything after the ground — the rooms, the goals, the
paint, the observer — is the one path every map is built through (`docs/world-export/sketch-world-export.md`, *the
build is two halves joined at the ground*).

**A stepwise ground is obtained in one of two ways, and both answer the same type.** `StepwiseGround.Run(board,
steps, stopAfter)` (`PgmStudio.Pgm.Stepwise`) runs C# steps over a volume in the studio and keeps a record;
`StepwiseGround.Read(directory)` (`PgmStudio.Minecraft.Anvil`) reads the per-step blocks pgmvox's Python steps
wrote as a hand-over, with no record. The frame below is the half that runs; the hand-over is described after it.

## The board

**A `StepwiseBoard` states the symmetry, the part that is drawn, the courses the steps write in and the places
they read.** Only the drawn part is stored. Every other cell of the board is an image of a drawn cell under the
symmetry, and `Fold(x, z)` answers which drawn cell that is, by taking the cell through each image of
`PgmStudio.Geom.Symmetry.Cell` until one lands in the drawn part; a cell no image brings there is off the board.

| Field | Is |
|---|---|
| `Name` | the board's name |
| `Symmetry` | the studio's word (`rot_180`, `mirror_x`, `mirror_z`, `rot_90`), or null for a board drawn whole |
| `CentreX`, `CentreZ` | the point the symmetry turns about, on the studio's lattice where block `x` spans `[x, x + 1)` |
| `Drawn` | the drawn part, a `BlockRect` in world blocks, min inclusive and max exclusive; its images do not overlap it |
| `Bottom`, `Height` | the lowest course a step writes, and how many courses up from it |
| `Places` | the places the steps read, the studio's own `Place` as `PUT /map/{slug}/places` stores it, on the drawn part |

`Whole` is the rectangle holding the drawn part and every image of it, and `Cells()` every cell of the board, x
outermost.

## The volume and its writer

**A `GroundVolume` holds one block and one owner per position of the drawn part.** The owner is the index in the
record of the step that placed the block, or `Nobody` for air. Every read — `BlockAt`, `OwnerAt`, `Solid`,
`GroundBelow`, `Top` — takes a world position and folds it, so a step reads the whole board and a read at an image
answers the drawn block. A position off the board, or outside the board's courses, reads as air.

**A step changes the volume only through its `StepWriter`.** `Place(x, y, z, block)` writes a block that the step
then owns, `Cut(x, y, z)` turns a block to air, and `Read(placeId)` answers the board's place and notes it as read;
a write at any image of the board lands on the one drawn block, so every image agrees by construction. The blocks a
stepwise ground lays are `GroundVolume.Stone` and, under the floor, `GroundVolume.Bedrock`.

## A step and the record

**A `GroundStep` is a name and a function of the volume, the record so far and a writer.** Its name is unique
among a run's steps; the record and the row of stages name the step by it.

**The writer keeps the step's `StepEntry`: its name, the places it read, the runs it placed and the runs it cut.**
A run is a `ColumnSegment` over the drawn part, a column with a floor and a top. A placed run is a block the step
wrote and still owns when it ends, on the layer named for the step. A cut run is a block an earlier step owned at
the start and no longer owns at the end, whether cut to air or placed over, on the layer named for the step that
owned it, so a cut always says whose ground it took. `GroundRecord` lists the entries in step order, and a block's
owner is the step whose entry placed it last and that no later entry cut — the owner the volume holds.

## The run

**`StepwiseGround.Run(board, steps, stopAfter)` runs the steps in order over an empty volume.** After each step it
keeps the drawn part's blocks as a `StepBlocks` of kind `ground` and adds the step's entry to the record, and it
stops after the step named `stopAfter` where one is named, so the record ends there too. Two steps of one name, or
a `stopAfter` no step has, are refused with `ArgumentException`. The answer's `Palette` holds every block a step
wrote, index 0 air; `Record` holds the entries.

**A step reads every step before it through the record and the volume.** A road branch finds the road it leaves
by that road's entry; a later step asks which blocks a road owns by their owner. The order of steps is the board
script's, and the frame fixes what a step reports, never which steps exist.

## The steps

**`Floor.Rectangle(top)` is the step named `floor`.** Every column of the drawn part is laid from the board's
bottom course, in bedrock, up to course `top` in stone; the fold carries it to every image.

**`Road.Lay(placeId, parameters)` lays a road along a `road` line place, and its step is named `road <placeId>`.**
The place is a line of two knots or more, each `[x, z, y]` with its height; a knot stands at the centre of its
block, `(x + 0.5, z + 0.5)`. The line is a natural cubic `BezierSpline` through the knots, and the ribbon is laid
along it at five samples a block of its length: each sample lays the blocks under `max(2, ⌈3 × width⌉)` points
spread evenly across the line over the full width, from the sample's course down `Thickness` courses. A course is
the block a height falls in, a height within `Road.HeightTolerance` (10⁻⁹) under a whole block taken as that block,
so knots at one height lay one course. A road of 5 blocks or shorter is refused.

**A road whose first knot is the board's centre runs on through it.** Where every image of the symmetry leaves the
first knot in place, the knots of the first image are put before it in reverse, so the line is one curve across
the seam and the ribbon is the same seen from either side.

**A branch starts on the road it leaves.** With `Leaves` naming a road place an earlier step laid, the branch's
first knot moves onto the point of that road's line nearest it on the drawn part, sampled about every
`Road.LineStep` (a quarter block), at that point's course; the left road's line is rebuilt from its own place and
its own entry, so a branch of a branch starts where its road really runs.

**A bedded road fills the ground under it.** In every column where a road step owns a block, the courses from the
next block below the lowest road block up to it are laid in stone and owned by the road, so the ribbon stands on
the floor rather than over air.

| `RoadParameters` | Default | Is |
|---|---|---|
| `Width` | 4 | the ribbon's full width across the line, in blocks |
| `Thickness` | 2 | the ribbon's courses, down from the line's height |
| `Bedded` | true | whether the ground under the ribbon is filled down to what stands below it |
| `Leaves` | null | the road place this one branches from, laid by an earlier step |

**A width is measured across the line, so an axis-aligned road through block centres is one block wider than it.**
Width 4 spreads its points over `[−2, +2]` from a line at a block's centre, which reaches the centres of five
blocks; width 3 reaches four.

A board of a floor, a road through its centre and a branch, run and built on (from `BuildGroundTests`):

```csharp
var board = new StepwiseBoard("two roads", "rot_180", 0, 0, new BlockRect(-20, 0, 20, 30), 0, 32,
[
    new Place("main", "the road", PlaceShapes.Line, [[-0.5, -0.5, 10], [6, 8, 10], [4, 15, 11], [-5, 21, 12]], Kind: PlaceKinds.Road),
    new Place("branch", "to the camp", PlaceShapes.Line, [[-2, 18, 12], [-9, 20, 12], [-15, 24, 13]], Kind: PlaceKinds.Road),
]);
var road = new RoadParameters(Width: 3);
var steps = StepwiseGround.Run(board,
    [Floor.Rectangle(4), Road.Lay("main", road), Road.Lay("branch", road with { Leaves = "main" })]);
var ground = BuildGround.OfSteps(steps);
// History: floor, road main, road branch; the ground covers all 40 × 60 cells and every cell pairs with its image
```

## What it reads from a hand-over

**A hand-over is one directory.** `ground.json` names the board, its symmetry and centre, the box every step is
written in, the palette and the steps in order; each step is a gzip file of one palette index per block, and a
`places.json` beside them, where there is one, is the places document the board's places are read from.

| Field | Is |
|---|---|
| `name` | the board's name |
| `symmetry` | the studio's word (`rot_180`, `mirror_x`, `mirror_z`, `rot_90`, `none`) |
| `centre` | `[x, z]` the symmetry turns about, on block indices: a block stands at its own index, so `-0.5` is the line between blocks `-1` and `0` |
| `origin` | `[x, y, z]`, the world block of the box's lowest corner |
| `size` | `[nx, ny, nz]`, the box in blocks |
| `palette` | index → `[block id, data]` in the 1.8 numeric format; index 0 is air |
| `steps` | `{name, file, kind}` in the order they ran; `kind` is `ground` or `marks` |

**A step file holds the whole board, both halves, in world coordinates, so the board read is drawn whole.** It is
`nx·ny·nz` bytes laid `index = (x·nz + z)·ny + y` — x outermost, y innermost — the layout `StepBlocks` holds, and
the board's drawn part is the whole box, every cell its own fold. `StepwiseGround.Read(directory)` moves the
centre half a block onto the studio's lattice — a stated `-0.5` is the studio's `0`, the centre
`PgmStudio.Geom.Symmetry` turns block `x` onto block `-1 - x` about — and refuses a step whose length is not the
box's or whose index is past the palette (`InvalidDataException`). The ground it answers has no record.

**A `ground` step lays or cuts ground; a `marks` step only places review markers.** The build stands on the last
`ground` step (`StepwiseGround.Laid`), so a marker — a wool click, a glass mesh point — never reaches the built
world. The producer guarantees that step holds only ground and structure blocks: stone, bedrock, block 36 where
the floor rule wants it, air.

## The ground it lays

**`BuildGround.OfSteps` fans the drawn part over the whole board, and every block of the last ground step is
kept as the step left it.** The world is that step's blocks at every cell of the board, each read through the fold
(`StepwiseGround.World`, `PgmStudio.Minecraft.Anvil`); the terrain maps are read over it without writing a block
(`TerrainBuilder.Over`), so a bedrock enclosure, a bedrock floor and the block-36 underside of a floating island
stand where the steps put them. The painter finishes stone only, which leaves both untouched. A ground run in the
studio and a ground read off a hand-over take this one path.

**A cell's columns are its solid runs, and a run's layer says which storey it is.** The highest run is on the
`ground` layer: what `BuiltTerrain.Ground` answers and what every placement naming no layer stands on. A run
under it — a lane's floor under its roof, a room's floor under the ground over it — is on the layer of the
`GroundSpace` whose box holds its top course, and otherwise on `under 1`, `under 2`, … counted down from the
surface. A placement naming that layer (`WoolIntent.Layer`, `DestroyableIntent.Layer`, …) reads
`BuiltTerrain.SurfaceFor(layer)`, which is how a wool room stands on the floor of a hollow the ground left rather
than on the roof over it.

**`History` holds one entry per ground step, with the courses it changed.** Per column of the whole board, the
lowest and the highest course whose block differs from the ground step before it; the first step is compared
against air. The
build record files these ahead of `ground` and the stages of `BuildOn`, so `GET …/record` and the provenance
sidecar name the step that wrote a course.

## The steps in a row

**A stepwise board's steps stand in the same row as its build's stages.** `StagedWorld.StagesOf(steps)` lists every
step by name, then `ground`, `structures` … `observer`. `StagedWorld.BuildAt(steps, spaces, intent, options, stage)`
answers a step's box as that step left it, or `BuildOn` stopped at the stage; `StagedWorld.SideBySide(stages,
buildAt)` stands the answers along x sixteen blocks apart, each signed with its number and name past its south edge
on as many signs side by side as the name needs — the same row and the same signs a sketch map's stages stand in.
A board script may leave a stage out of the list it passes; `map-hybrid-r5` leaves out each build stage its build
record shows writing nothing, and says which in its `stages.json`.

## The geometry the steps call

**The steps that lay flats and fill the mesh are thin over pure algorithms in `PgmStudio.Geom.Algorithms`.**
Each reads arrays and answers arrays: no volume, no block, no symmetry. A grid is row-major with x along a row
(`index = z·width + x`), the layout `DistanceTransform` already took, and each algorithm gives pgmvox's answer on
the same input.

**`Loft.Blocks(frames, perBlock)` is Arceon's loft, and it answers the block under every sample.** A frame is a
line of clicked blocks and the curves run through their centres. Every frame is brought to the longest frame's
click count by sampling its own `BezierSpline` — the natural cubic Bézier spline through its clicks, one parameter
unit per pair of clicks — at even steps; the j-th points of the frames are joined by a rail spline; the surface
is cut `5 × longest rail` times, and each cut is the spline through the rails there, sampled `perBlock` times a
block of its length. The answer is one block per sample in the order drawn, so a block can repeat. Stacking a
sample down to the ground below it, and skipping the columns a mask keeps, is the step's, because both read the
volume.

```csharp
var blocks = Loft.Blocks([[new Vec3(0, 5, 0), new Vec3(2, 6, 0)], [new Vec3(0, 5, 2), new Vec3(2, 7, 2)]], perBlock: 1);
// 24 samples on seven blocks: (0,5,0) (0,5,1) (0,5,2) (2,6,0) (2,6,1) (2,7,1) (2,7,2)
```

**`Morphology` dilates, erodes, closes, opens and fills holes over a cell mask.** The structuring element is
the four-neighbour cross, an iteration count repeats it, and a cell past the grid's edge counts as unset — so a
closing of a mask that runs to the board's edge eats that edge, as scipy's does. `FillHoles` sets every unset
cell that no four-neighbour path of unset cells joins to the edge.

**`DistanceTransform.Nearest` answers which source cell is nearest, beside `ToNearest`'s how far.** Both are
one transform; where two sources are equally near, the row pass keeps the lower x and the column pass the lower
z, which is the source scipy's `distance_transform_edt(..., return_indices=True)` names. A flat fills the
columns it missed to the height of the nearest column it changed, so the tie order decides a height.

**`Delaunay.Triangulate(points)` triangulates by Bowyer–Watson, and `Triangulation.Raster` reads heights over
it.** The triangles are counter-clockwise index triples covering the points' convex hull; a repeated point is
left out. `Raster` answers the barycentric height at every cell of a grid, and a cell outside the hull the
height of its nearest point. Heights equal scipy's `LinearNDInterpolator` with `NearestNDInterpolator` behind it
everywhere except inside four or more points on one circle, where either triangulation is Delaunay and the two
can split the quad along different diagonals.

**`Gaussian.Blur(field, width, depth, sigma)` is a separable blur cut at `round(4σ)` cells.** Past the edge the
field is mirrored about the edge's outer face, which keeps a constant field constant and the field's sum
unchanged: scipy's `gaussian_filter` with its defaults. The mesh eases toward it at σ 1.0 and a bowl at σ 2.2.

## Driving it without the UI

**A board is a C# script that references the export project.** `pgm-studio-mapgen/specs/<slug>/build.cs` opens with
`#:project ../../../pgm-studio/src/PgmStudio.Export/PgmStudio.Export.csproj`, obtains the stepwise ground, builds the
intent, and calls the studio:

```csharp
var steps = StepwiseGround.Run(board, [Floor.Rectangle(4), Road.Lay("the-road", new RoadParameters(Width: 3))]);
// or, from a hand-over pgmvox wrote: var steps = StepwiseGround.Read(handover);
var spaces = new List<GroundSpace> { new("wool room", new BlockBox(50, 37, 86, 61, 39, 95)) };
var built = WorldBuilder.BuildOn(BuildGround.OfSteps(steps, spaces), intent, options);
var composed = MapExportComposer.ComposeBuilt(doc, built, intent);
WorldFolder.Write(mapDir, name, composed.Xml!, built, null, writtenAtMs);
var row = StagedWorld.SideBySide(StagedWorld.StagesOf(steps),
                                 stage => StagedWorld.BuildAt(steps, spaces, intent, options, stage));
```

`MapExportComposer.ComposeBuilt` is the export leg after the build, the one `BuildAndCompose` runs for a sketch:
the `World` station, the projection, the `Xml` and `Walk` stations and the `Document` station, then the XML.
`specs/map-hybrid-r5/build.cs` in `pgm-studio-mapgen` builds three boards over a hand-over.

## Limits

**The run frame and the hand-over are leaving.** The author's decision of 4 December 2026 (`D38`) states the lofted
ground in the sketch document: a road and a crest as polylines, a flat as a polygon, a loft and a mesh as shape
types, an underground section as a polygon with the operation `enclose`. Those are `WE224` and `WE199` to
`WE227`. `map-hybrid-r5` is a stored sketch map built by the export (`docs/world-export/sketch-world-export.md`),
`-r6` and `-r7` are not restated, and `WE211` deletes this frame, the hand-over reader and `BuildGround.OfSteps`.

**Two steps are written in C#, and tests are their only caller.** The floor and the road run in the studio; no
board builds through them.

**Nothing checks a step of a hand-over.** The `Ground` station is asked after each ground stage of a sketch
(`docs/refusals.md`), and `BuildGround.OfSteps` does not ask it.

**A road's knots stand at block centres.** A road place's `[x, z]` is read as a clicked block, as the hand-over
writes it; a place drawn at a fractional position in the studio is laid half a block from where it was drawn.

**A space is named by a box the script states.** The places document says where a room or a lane is, but the
studio does not read places into spaces yet: the script turns each `room`, `hall`, `lane` and `stair` place into
a `GroundSpace` itself.
