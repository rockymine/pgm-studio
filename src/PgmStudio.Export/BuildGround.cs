using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Relief;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>The ground a build stands on: the laid terrain, the solid span per cell it was laid from, and which
/// of the spans' layers are made things rather than ground. Every stage of <see cref="WorldBuilder.BuildOn"/>
/// reads the board through it, so a ground arriving from any source is built on the same way.
/// <para><b>History</b> — how the ground was made, step by step, each with the courses it wrote per column, in
/// the order it ran; the build record files these ahead of the laid ground. Null for a ground that states
/// none.</para>
/// <para><b>Raised</b> — what the <see cref="CheckStation.Ground"/> station found, asked after each stage of
/// the history; the build carries it into <see cref="BuiltWorld.Declined"/>.</para>
/// <para><b>Enclosures</b> — the underground sections the ground holds, drawn ones and images alike, each with
/// the cells of its floor, its void, its surround and its roof. Null for a ground that states none.</para></summary>
public sealed record BuildGround(
    BuiltTerrain Terrain, IReadOnlyList<ColumnSegment> Columns, IReadOnlySet<string> MadeLayers,
    IReadOnlyList<(string Stage, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Courses)>? History = null,
    IReadOnlyList<Finding>? Raised = null,
    IReadOnlyList<Enclosure>? Enclosures = null)
{
    /// <summary>The ground a sketch layout draws: its layers rasterized and its modifier stack run
    /// (<see cref="SketchRasterizer.RasterizeColumns(string)"/>), laid as bedrock and stone. The made layers are
    /// read before the terrain is laid, so the terrain answers where the <em>ground</em> is rather than what is
    /// highest. The <see cref="CheckStation.Ground"/> station is asked once per stage of the history.</summary>
    public static BuildGround OfSketch(string layoutJson)
    {
        var columns = SketchRasterizer.RasterizeColumns(layoutJson);
        var madeLayers = SketchRasterizer.MadeLayers(SketchLayout.Stated(layoutJson));
        var raised = new List<Finding>();
        foreach (var stage in SketchRasterizer.GroundStages(layoutJson))
            raised.AddRange(Checks.Run(CheckStation.Ground, stage));
        return new BuildGround(TerrainBuilder.Build(columns, madeLayers), columns, madeLayers,
                               SketchRasterizer.GroundHistory(layoutJson), raised, SketchRasterizer.Enclosures(layoutJson));
    }

    /// <summary>The ground a stepwise process made, as its last ground step left it
    /// (<see cref="StepwiseGround.Laid"/>), over the whole board: the drawn part and every image of it under the
    /// board's symmetry, each block kept as the step left it, bedrock and unbreakable courses included. A cell's
    /// solid runs are its columns: the highest is on the <see cref="SketchLayer.GroundId"/> layer, and each run under
    /// it — a lane's floor under its roof, a room's floor — on the layer of the <paramref name="spaces"/> box its top
    /// course lies in, else on <c>under 1</c>, <c>under 2</c>, … counted down from the surface.
    /// <see cref="History"/> holds one entry per ground step with the courses it changed against the ground step
    /// before it, the first against air.</summary>
    public static BuildGround OfSteps(StepwiseGround steps, IReadOnlyList<GroundSpace>? spaces = null)
    {
        var laid = steps.Laid;
        var world = steps.World(laid);
        var bottom = steps.Board.Bottom;
        var top = Math.Min(VoxelWorld.MaxHeight, bottom + steps.Board.Height);
        var cells = steps.Cells().Select(cell => (cell.X, cell.Z, Column: steps.ColumnAt(cell.X, cell.Z)!.Value)).ToList();
        var columns = new List<ColumnSegment>();
        foreach (var (x, z, column) in cells)
        {
            var depth = 0;
            var y = top - 1;
            while (y >= bottom)
            {
                if (steps.BlockAt(laid, column, y).Id == 0) { y--; continue; }
                var runTop = y + 1;
                while (y >= bottom && steps.BlockAt(laid, column, y).Id != 0) y--;
                var layer = spaces?.FirstOrDefault(space => space.Holds(x, runTop - 1, z)).Layer
                            ?? (depth == 0 ? SketchLayer.GroundId : $"under {depth}");
                columns.Add(new ColumnSegment(x, z, y + 1, runTop, layer));
                depth++;
            }
        }

        var history = new List<(string Stage, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Courses)>();
        StepBlocks? before = null;
        foreach (var step in steps.GroundSteps)
        {
            var changed = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
            foreach (var (x, z, column) in cells)
                for (var y = bottom; y < top; y++)
                {
                    var now = steps.BlockAt(step, column, y);
                    var was = before is null ? (0, 0) : steps.BlockAt(before, column, y);
                    if (now == was) continue;
                    changed[(x, z)] = changed.TryGetValue((x, z), out var span) ? (Math.Min(span.Floor, y), Math.Max(span.TopCourse, y)) : (y, y);
                }
            history.Add((step.Name, changed));
            before = step;
        }

        var madeLayers = new HashSet<string>();
        return new BuildGround(TerrainBuilder.Over(world, columns, madeLayers), columns, madeLayers, history);
    }
}

/// <summary>A space a stepwise ground left hollow, named so a placement can stand in it: the solid run whose top
/// course lies inside <see cref="Box"/> is on the layer <see cref="Layer"/>, and
/// <see cref="BuiltTerrain.SurfaceFor"/> of that layer is the space's floor.</summary>
/// <param name="Layer">The layer's name, as a placement's <c>layer</c> states it.</param>
/// <param name="Box">The blocks the floor's top course may lie in, inclusive.</param>
public readonly record struct GroundSpace(string Layer, BlockBox Box)
{
    /// <summary>Whether the block at (x, y, z) lies in the box.</summary>
    public bool Holds(int x, int y, int z) =>
        x >= Box.MinX && x <= Box.MaxX && y >= Box.MinY && y <= Box.MaxY && z >= Box.MinZ && z <= Box.MaxZ;
}

/// <summary>What the stages after the ground read from a map besides its intent: the room shells, the symmetry
/// every prop and paint cell is folded through, the paint resolver, the carves, the dressing, the cells kept
/// clear of it, the water the ground holds, and the biome field.</summary>
/// <param name="Shells">The building every wool room and every spawn room is finished with.</param>
/// <param name="Symmetry">The frame every prop is fanned through and every paint cell folded into.</param>
/// <param name="ThemeAt">The paint a cell of a layer takes.</param>
/// <param name="Carves">The tunnels, chambers and shafts cut into the finished ground.</param>
/// <param name="Props">Everything placed on the ground by hand: trees, boulders, buildings, strokes.</param>
/// <param name="KeepClear">Cells drawn as not ground to dress, kept clear exactly, with no margin.</param>
/// <param name="StackWater">The water the ground's modifier stack made, filled before any prop is placed; null
/// where there is none.</param>
/// <param name="Biome">The biome field every chunk takes its byte from; null leaves plains.</param>
/// <param name="StopAfter">The stage the build stops after (<c>ground</c>, <c>structures</c>, … as the build record
/// names them), answering the world as it stood then; null builds every stage. What a replay of the build to
/// one of its stages asks for.</param>
public sealed record BuildOptions(
    RoomShells Shells,
    DressingSymmetry Symmetry,
    Func<string, int, int, CellPaint> ThemeAt,
    IReadOnlyList<CarveSpec> Carves,
    IReadOnlyList<PlacedProp> Props,
    IReadOnlyCollection<(int X, int Z)> KeepClear,
    StackedWater? StackWater,
    BiomeField? Biome,
    string? StopAfter = null)
{
    /// <summary>Everything a sketch layout states for the stages after its ground, with the map's places a paint
    /// rule may be held to.</summary>
    public static BuildOptions OfSketch(string layoutJson, string? placesJson = null)
    {
        var stated = SketchLayout.Stated(layoutJson);
        return new BuildOptions(
            RoomStyleScope.StylesOf(layoutJson),
            DressingScope.SymmetryOf(layoutJson),
            TerrainThemeScope.ThemeAt(layoutJson, placesJson),
            SketchRasterizer.CarvesOf(stated),
            DressingScope.PropsOf(layoutJson),
            SketchRasterizer.KeepClearCells(SketchLayout.Parse(layoutJson)),
            DressingScope.StackWaterOf(layoutJson),
            BiomeScope.FieldOf(layoutJson));
    }
}
