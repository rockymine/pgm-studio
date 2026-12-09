using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// The fixes run over a sketch ground once its stages have laid it, in order, each taking one family of artefact
/// (<c>docs/tools/sketch.md</c>, <i>The ground's fixes</i>). A fix moves only ground nobody holds: the mesh, ground
/// a modifier moved, a lofted side and a standing shape that does not hold; never a held shape, a rider, a play
/// room, water or its bank, or a drawn slab. Each is a stage of the ground's history named <c>fix &lt;name&gt;</c>, after the
/// rooms and before the enclosures.
/// </summary>
public static class GroundFixes
{
    /// <summary>What every fix's stage name starts with.</summary>
    public const string Prefix = "fix ";

    /// <summary>The fixes, in the order they run: each a name and the change it makes to the ground's tops,
    /// answering the columns it moves and the top each is given.</summary>
    private static readonly (string Name, Func<IReadOnlyDictionary<(int X, int Z), int>, Func<(int X, int Z), bool>, Dictionary<(int X, int Z), int>> Change)[] Chain =
    [
        ("single blocks", SingleBlocks.Even),
        ("contours", ContourSmoothing.Smooth),
    ];

    /// <summary>How many fixes there are.</summary>
    public static int Count => Chain.Length;

    /// <summary>Every fix's stage name, in the order they run.</summary>
    public static IReadOnlyList<string> Stages { get; } = [.. Chain.Select(fix => Prefix + fix.Name)];

    /// <summary>Runs the fixes over <paramref name="segments"/> in place, as many as the layout's <c>fixes</c> keeps,
    /// and answers each one's stage name and, per column it moved, the courses between the top it found and the top
    /// it left (the lower of the two to one under the higher). <paramref name="history"/> is the ground's stages
    /// so far, which say who laid each column, and <paramref name="wet"/> the columns under water.</summary>
    internal static List<(string Stage, Dictionary<(int X, int Z), (int Floor, int TopCourse)> Courses)> Run(
        SketchLayout? state, List<ColumnSegment> segments, IReadOnlyList<GroundStage> history, IReadOnlySet<(int X, int Z)> wet)
    {
        var ran = new List<(string, Dictionary<(int X, int Z), (int Floor, int TopCourse)>)>();
        var through = Math.Clamp(state?.Fixes ?? Chain.Length, 0, Chain.Length);
        if (through == 0) return ran;
        var movable = Movable(state, history, wet);
        foreach (var (name, change) in Chain.Take(through))
        {
            var topOf = SketchTerraform.TopsOf(state, segments);
            var tops = topOf.ToDictionary(entry => entry.Key, entry => segments[entry.Value].YTop);
            var courses = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
            foreach (var (cell, top) in change(tops, movable.Contains))
            {
                var index = topOf[cell];
                var found = segments[index].YTop;
                segments[index] = segments[index] with { YTop = Math.Max(segments[index].YFloor, top) };
                var left = segments[index].YTop;
                if (found != left) courses[cell] = (Math.Min(found, left), Math.Max(found, left) - 1);
            }
            ran.Add((Prefix + name, courses));
        }
        return ran;
    }

    /// <summary>The columns a fix may move: those the last stage to move them was a mesh, a modifier, a lofted side
    /// or a standing shape that does not hold, and a mesh's own columns no later stage moved; less every column a
    /// held shape, a rider or a play room claims, every column a mesh states a point at, and every column under
    /// water or beside it, so a bank is never lowered under the water it holds.</summary>
    private static HashSet<(int X, int Z)> Movable(SketchLayout? state, IReadOnlyList<GroundStage> history, IReadOnlySet<(int X, int Z)> wet)
    {
        var last = new Dictionary<(int X, int Z), GroundStage>();
        foreach (var stage in history)
            foreach (var cell in stage.Courses.Keys)
                last[cell] = stage;
        var (held, riders) = SketchRasterizer.StackRelations(state);
        held.UnionWith(riders.SelectMany(rider => rider.Cells));
        foreach (var (x, z) in wet)
            for (var dx = -1; dx <= 1; dx++)
                for (var dz = -1; dz <= 1; dz++)
                    held.Add((x + dx, z + dz));
        held.UnionWith(SketchRasterizer.MeshPointCells(state));
        var movable = new HashSet<(int X, int Z)>();
        foreach (var (cell, stage) in last)
            if (stage.Kind is GroundStageKind.Mesh or GroundStageKind.Modifier
                || stage.Kind == GroundStageKind.Standing && (!stage.Held || stage.Sides.Contains(cell)))
                movable.Add(cell);
        foreach (var cell in SketchRasterizer.MeshCells(state))
            if (!last.TryGetValue(cell, out var stage) || stage.Kind is GroundStageKind.Drawn or GroundStageKind.Mesh)
                movable.Add(cell);
        movable.ExceptWith(held);
        return movable;
    }
}
