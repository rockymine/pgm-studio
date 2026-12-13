using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// The fixes run over a sketch ground once its stages have laid it, in order, each taking one family of artefact
/// (<c>docs/tools/sketch.md</c>, <i>The ground's fixes</i>). A fix moves ground nothing holds: the mesh, ground a
/// modifier moved, a lofted side and a standing shape that does not hold; the last also evens the single blocks a
/// held line leaves (<see cref="GroundHold"/>). None moves a held place, a rider, a play room, water or its bank,
/// or a drawn slab. Each run of a fix is a stage of the ground's history named
/// <c>fix &lt;name&gt;</c>, counted where a fix runs again (<see cref="StageNames"/>), after the rooms and before the
/// enclosures. A fix moves each image of a mirrored board alike: it keeps the moves it makes on the member of each
/// orbit that stands for all of it, and every other image takes the same top.
/// </summary>
public static class GroundFixes
{
    /// <summary>What every fix's stage name starts with.</summary>
    public const string Prefix = "fix ";

    /// <summary>The change a fix makes to a ground's tops: the columns it moves, each with the top it is given, of
    /// <paramref name="tops"/>, moving only where <paramref name="movable"/> allows; <paramref name="pass"/> is how
    /// many times the fix ran before over this ground.</summary>
    public delegate Dictionary<(int X, int Z), int> Change(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable, int pass);

    /// <summary>One fix: its name, its change, and the strongest hold whose ground it may move.</summary>
    public sealed record Fix(string Name, Change Change, GroundHold Reach = GroundHold.None);

    private static readonly Fix Single = new("single blocks", (tops, movable, _) => SingleBlocks.Even(tops, movable));
    private static readonly Fix Contours = new("contours", (tops, movable, _) => ContourSmoothing.Smooth(tops, movable));
    private static readonly Fix Strips = new("edge strips", (tops, movable, _) => EdgeStrips.Trim(tops, movable));
    private static readonly Fix Walls = new("walls", (tops, movable, _) => SteepWalls.Grade(tops, movable));
    private static readonly Fix Corners = new("corners", (tops, movable, _) => RightAngles.Round(tops, movable));
    private static readonly Fix Creases = new("creases", (tops, movable, _) => StaircaseCreases.Jog(tops, movable));
    private static readonly Fix Staircases = new("staircases", (tops, movable, _) => StaircaseSmear.Smear(tops, movable));
    private static readonly Fix Edges = new("step edges", StepEdges.Break);
    private static readonly Fix OnLines = new("single blocks on lines", (tops, movable, _) => SingleBlocks.Even(tops, movable), GroundHold.Line);

    /// <summary>The fixes, in the order they run. A fix listed twice runs again over the ground the fixes between
    /// left.</summary>
    private static readonly Fix[] Chain = [Single, Contours, Walls, Corners, Single, Creases, Staircases, Corners, Edges, Corners, Strips, OnLines];

    /// <summary>How many fixes run.</summary>
    public static int Count => Chain.Length;

    /// <summary>Every run's stage name, in the order they run.</summary>
    public static IReadOnlyList<string> Stages { get; } = StageNames.Counted(Chain.Select(fix => Prefix + fix.Name));

    /// <summary>Runs the fixes over <paramref name="segments"/> in place, as many as the layout's <c>fixes</c> keeps,
    /// and answers each run as the <see cref="GroundStageKind.Fix"/> stage it is, with per column it moved the
    /// courses between the top it found and the top it left (the lower of the two to one under the higher).
    /// <paramref name="history"/> is the ground's stages so far, which say who laid each column, and
    /// <paramref name="wet"/> the columns under water.</summary>
    internal static List<GroundStage> Run(
        SketchLayout? state, List<ColumnSegment> segments, IReadOnlyList<GroundStage> history, IReadOnlySet<(int X, int Z)> wet)
    {
        var ran = new List<GroundStage>();
        var through = Math.Clamp(state?.Fixes ?? Chain.Length, 0, Chain.Length);
        if (through == 0) return ran;
        var movableBy = new Dictionary<GroundHold, HashSet<(int X, int Z)>>();
        var (cx, cz, axes) = SketchRasterizer.FrameOf(state);
        IEnumerable<(int X, int Z)> Images((int X, int Z) cell) =>
            axes.Select(axis => Symmetry.ApplyCell(cell.X, cell.Z, axis, cx, cz)).Prepend(cell).Distinct();
        bool StandsFor((int X, int Z) cell) => Images(cell).All(image => (cell.Z, cell.X).CompareTo((image.Z, image.X)) <= 0);
        var passes = new Dictionary<Fix, int>();
        for (var at = 0; at < through; at++)
        {
            var fix = Chain[at];
            var pass = passes[fix] = passes.GetValueOrDefault(fix, -1) + 1;
            if (!movableBy.TryGetValue(fix.Reach, out var movable))
                movableBy[fix.Reach] = movable = Movable(state, history, wet, fix.Reach, Images);
            var topOf = SketchTerraform.TopsOf(state, segments);
            var tops = topOf.ToDictionary(entry => entry.Key, entry => segments[entry.Value].YTop);
            var courses = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
            foreach (var (drawn, top) in fix.Change(tops, movable.Contains, pass))
            {
                if (!StandsFor(drawn) || Steepens(tops, movable, drawn, top)) continue;
                foreach (var cell in Images(drawn))
                {
                    if (!topOf.TryGetValue(cell, out var index) || !movable.Contains(cell)) continue;
                    var found = segments[index].YTop;
                    segments[index] = segments[index] with { YTop = Math.Max(segments[index].YFloor, top) };
                    var left = segments[index].YTop;
                    if (found != left) courses[cell] = (Math.Min(found, left), Math.Max(found, left) - 1);
                }
            }
            ran.Add(new GroundStage(Stages[at], courses, GroundStageKind.Fix, GroundHold.None, new HashSet<(int X, int Z)>()) { Reach = fix.Reach });
        }
        return ran;
    }

    private static readonly IReadOnlyList<(int X, int Z)> Around = Column.Steps(Neighbours.Four);

    /// <summary>Whether giving <paramref name="cell"/> the top <paramref name="top"/> makes its step to a neighbour
    /// the fix may not move taller than a block and taller than it was: a fix never steepens ground against what it
    /// must leave, such as a bank, a held place or a room.</summary>
    private static bool Steepens(IReadOnlyDictionary<(int X, int Z), int> tops, HashSet<(int X, int Z)> movable,
                                 (int X, int Z) cell, int top)
    {
        foreach (var (dx, dz) in Around)
        {
            var next = (cell.X + dx, cell.Z + dz);
            if (movable.Contains(next) || !tops.TryGetValue(next, out var fixedTop)) continue;
            if (Math.Abs(top - fixedTop) > Math.Max(1, Math.Abs(tops[cell] - fixedTop))) return true;
        }
        return false;
    }

    /// <summary>The columns a fix reaching <paramref name="reach"/> may move: those the last stage to move them was a
    /// mesh, a modifier, a lofted side or a standing shape whose hold the reach moves (<see cref="GroundStage.Moves"/>),
    /// and a mesh's own columns no later stage moved; less every column a held shape the reach does not move, a rider
    /// or a play room claims, every column a held structure or place laid even where a line crosses it, and every column under
    /// water or beside it, so a bank is never lowered under the water it holds; each of these is kept on every image
    /// of a mirrored board (<paramref name="images"/>).</summary>
    private static HashSet<(int X, int Z)> Movable(SketchLayout? state, IReadOnlyList<GroundStage> history,
                                                   IReadOnlySet<(int X, int Z)> wet, GroundHold reach,
                                                   Func<(int X, int Z), IEnumerable<(int X, int Z)>> images)
    {
        var last = new Dictionary<(int X, int Z), GroundStage>();
        foreach (var stage in history)
            foreach (var cell in stage.Courses.Keys)
                last[cell] = stage;
        var places = history.Where(stage => stage.Hold is GroundHold.Structure or GroundHold.Place).SelectMany(stage => stage.Courses.Keys).ToHashSet();
        var (held, riders) = SketchRasterizer.StackRelations(state);
        var kept = new HashSet<(int X, int Z)>(riders.SelectMany(rider => rider.Cells));
        foreach (var cell in held)
            if (!(last.TryGetValue(cell, out var by) && by.Hold != GroundHold.None && GroundStage.Moves(reach, by.Hold)
                  && !places.Contains(cell)))
                kept.Add(cell);
        foreach (var (x, z) in wet)
            for (var dx = -1; dx <= 1; dx++)
                for (var dz = -1; dz <= 1; dz++)
                    kept.Add((x + dx, z + dz));
        var movable = new HashSet<(int X, int Z)>();
        foreach (var (cell, stage) in last)
            if (stage.Kind is GroundStageKind.Mesh or GroundStageKind.Modifier
                || stage.Kind == GroundStageKind.Standing && (GroundStage.Moves(reach, stage.Hold) || stage.Sides.Contains(cell)))
                movable.Add(cell);
        foreach (var cell in SketchRasterizer.MeshCells(state))
            if (!last.TryGetValue(cell, out var stage) || stage.Kind is GroundStageKind.Drawn or GroundStageKind.Mesh)
                movable.Add(cell);
        movable.ExceptWith(kept.SelectMany(images));
        return movable;
    }
}
