# The stepwise ground

**A stepwise ground is a ground made in steps, each step's result kept, and the studio builds on it the way it
builds on a sketch's ground.** The ground arrives as a record of every step — the whole board as it stood after
that step — and `BuildGround.OfSteps` turns the last ground step into the `BuildGround` that
`WorldBuilder.BuildOn` takes. Everything after the ground — the rooms, the goals, the paint, the observer — is the
one path every map is built through (`docs/world-export/sketch-world-export.md`, *the build is two halves joined
at the ground*).

**Today the steps are made outside the studio.** pgmvox's Python steps (`ground/stepwise` in
`pgm-studio-mapgen/freeform`) write the record as files, and the studio reads them. That producer is a stand-in:
`WE195` and the entries after it write the steps in C#, against the same `BuildGround`, and the record on disk
stops being the hand-over then. What is described below is the half that stays — a ground source over per-step
volumes with a build record, steps drawn as stages, a board as a C# script.

## What it reads

**The record is one directory.** `ground.json` names the board, its symmetry and centre, the box every step is
written in, the palette and the steps in order; each step is a gzip file of one palette index per block.

| Field | Is |
|---|---|
| `name` | the board's name |
| `symmetry` | the studio's word (`rot_180`, `mirror_x`, `mirror_z`, `rot_90`, `none`) |
| `centre` | `[x, z]` the symmetry turns about, on block indices: a block stands at its own index, so `-0.5` is the line between blocks `-1` and `0` |
| `origin` | `[x, y, z]`, the world block of the box's lowest corner |
| `size` | `[nx, ny, nz]`, the box in blocks |
| `palette` | index → `[block id, data]` in the 1.8 numeric format; index 0 is air |
| `steps` | `{name, file, kind}` in the order they ran; `kind` is `ground` or `marks` |

**A step file holds the whole board, both halves, in world coordinates.** It is `nx·ny·nz` bytes laid
`index = (x·nz + z)·ny + y` — x outermost, y innermost — so the reader needs no symmetry of its own.
`StepwiseGround.Read(directory)` reads it (`PgmStudio.Minecraft.Anvil`), moves the centre half a block onto the
studio's lattice — where block `x` spans `[x, x + 1)`, so a stated `-0.5` is the studio's `0`, the centre
`PgmStudio.Geom.Symmetry` turns block `x` onto block `-1 - x` about — and refuses a step whose length is not the
box's or whose index is past the palette (`InvalidDataException`).

**A `ground` step lays or cuts ground; a `marks` step only places review markers.** The build stands on the last
`ground` step (`StepwiseGround.Laid`), so a marker — a wool click, a glass mesh point — never reaches the built
world. The producer guarantees that step holds only ground and structure blocks: stone, bedrock, block 36 where
the floor rule wants it, air.

## The ground it lays

**Every block of the last ground step is kept as it was handed over.** The world is that step's box
(`StepwiseGround.World`); the terrain maps are read over it without writing a block (`TerrainBuilder.Over`), so a
bedrock enclosure, a bedrock floor and the block-36 underside of a floating island stand where the steps put them.
The painter finishes stone only, which leaves both untouched.

**A cell's columns are its solid runs, and a run's layer says which storey it is.** The highest run is on the
`ground` layer: what `BuiltTerrain.Ground` answers and what every placement naming no layer stands on. A run
under it — a lane's floor under its roof, a room's floor under the ground over it — is on the layer of the
`GroundSpace` whose box holds its top course, and otherwise on `under 1`, `under 2`, … counted down from the
surface. A placement naming that layer (`WoolIntent.Layer`, `DestroyableIntent.Layer`, …) reads
`BuiltTerrain.SurfaceFor(layer)`, which is how a wool room stands on the floor of a hollow the ground left rather
than on the roof over it.

**`History` holds one entry per ground step, with the courses it changed.** Per column, the lowest and the
highest course whose block differs from the ground step before it; the first step is compared against air. The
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
`#:project ../../../pgm-studio/src/PgmStudio.Export/PgmStudio.Export.csproj`, reads the record and the places,
builds the intent, and calls the studio:

```csharp
var steps = StepwiseGround.Read(handover);
var spaces = new List<GroundSpace> { new("wool room", new BlockBox(50, 37, 86, 61, 39, 95)) };
var built = WorldBuilder.BuildOn(BuildGround.OfSteps(steps, spaces), intent, options);
var composed = MapExportComposer.ComposeBuilt(doc, built, intent);
WorldFolder.Write(mapDir, name, composed.Xml!, built, null, writtenAtMs);
var row = StagedWorld.SideBySide(StagedWorld.StagesOf(steps),
                                 stage => StagedWorld.BuildAt(steps, spaces, intent, options, stage));
```

`MapExportComposer.ComposeBuilt` is the export leg after the build, the one `BuildAndCompose` runs for a sketch:
the `World` station, the projection, the `Xml` and `Walk` stations and the `Document` station, then the XML. `specs/map-hybrid-r5/build.cs` is the first such board.

## Limits

**The steps are not the studio's.** Until `WE195` lands, nothing in the studio makes a step, checks one (the
`Ground` station is `WE197`) or knows which place a step read; the record carries names and blocks only.

**A space is named by a box the script states.** The places document says where a room or a lane is, but the
studio does not read places into spaces yet: the script turns each `room`, `hall`, `lane` and `stair` place into
a `GroundSpace` itself.
