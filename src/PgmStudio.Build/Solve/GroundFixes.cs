using PgmStudio.Build.Change;
using PgmStudio.Build.Lay;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>The fixes run over a laid sketch ground, each evening one family of artefact in ground nothing holds.</summary>
public static class GroundFixes
{
    /// <summary>The columns a fix moves, with their new tops; <paramref name="pass"/> counts the runs of the fix before this one.</summary>
    public delegate Dictionary<Column, int> Change(
        IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable, int pass);

    /// <summary>One fix: its name, its change, and the strongest hold whose ground it may move.</summary>
    public sealed record Fix(string Name, Change Change, GroundHold Reach = GroundHold.None);

    private static readonly Fix Single = new("single blocks", (tops, movable, _) => Levelling.OfSingleBlocks(tops, movable));
    private static readonly Fix Contours = new("contours", (tops, movable, _) => Clearing.OfNarrowArms(tops, movable));
    private static readonly Fix Strips = new("edge strips", (tops, movable, _) => EdgeShift.OfEdgeStrips(tops, movable));
    private static readonly Fix Walls = new("walls", (tops, movable, _) => Settling.OfSteepWalls(tops, movable));
    private static readonly Fix Corners = new("corners", (tops, movable, _) => Levelling.OfRightAngles(tops, movable));
    private static readonly Fix Creases = new("creases", (tops, movable, _) => EdgeShift.OfCreases(tops, movable));
    private static readonly Fix Staircases = new("staircases", (tops, movable, _) => EdgeShift.OfStraightEdges(tops, movable));
    private static readonly Fix Edges = new("step edges", EdgeShift.OfLongEdges);
    private static readonly Fix OnLines = new("single blocks on lines", (tops, movable, _) => Levelling.OfSingleBlocks(tops, movable), GroundHold.Line);

    /// <summary>The fixes, in the order they run. A fix listed twice runs again over the ground the fixes between
    /// left.</summary>
    private static readonly Fix[] Chain = [Single, Contours, Walls, Corners, Single, Creases, Staircases, Corners, Edges, Corners, Strips, OnLines];

    /// <summary>How many fixes run.</summary>
    public static int Count => Chain.Length;

    /// <summary>Every run's stage name, in the order they run.</summary>
    public static IReadOnlyList<string> Stages { get; } = GroundMove.Counted(Chain.Select(fix => GroundMove.NameOf(PieceKinds.Fix, fix.Name)));

    /// <summary>Runs the layout's fixes over the segments in place and answers each run as the fix step it is.</summary>
    internal static List<GroundMove> Run(
        SketchImages sketch, List<ColumnSegment> segments, IReadOnlyList<GroundMove> history, IReadOnlySet<Column> wet,
        IReadOnlySet<Column> modified)
    {
        var (fold, solved) = (sketch.Fold, new SolvedHalf(sketch.Fold));
        var ran = new List<GroundMove>();
        var through = Math.Clamp(sketch.Fixes ?? Chain.Length, 0, Chain.Length);
        if (through == 0) return ran;
        var movableBy = new Dictionary<GroundHold, HashSet<Column>>();
        IEnumerable<Column> Images(Column cell) =>
            solved.Further.Select(image => solved.On(cell, image)).Prepend(cell).Distinct();
        bool StandsFor(Column cell) => fold.Canonical(cell.X, cell.Z) == cell;
        var passes = new Dictionary<Fix, int>();
        for (var at = 0; at < through; at++)
        {
            var fix = Chain[at];
            var pass = passes[fix] = passes.GetValueOrDefault(fix, -1) + 1;
            if (!movableBy.TryGetValue(fix.Reach, out var movable))
                movableBy[fix.Reach] = movable = Movable(sketch, history, wet, modified, fix.Reach, Images);
            var topOf = SketchTerraform.TopsOf(sketch, segments);
            var tops = topOf.ToDictionary(entry => entry.Key, entry => segments[entry.Value].YTop);
            var moved = new List<(Column Cell, CourseSet Before, CourseSet After)>();
            var beside = SketchRasterizer.Beside(segments, topOf);
            foreach (var (drawn, top) in fix.Change(tops, movable.Contains, pass))
            {
                if (!StandsFor(drawn) || Steepens(tops, movable, drawn, top)) continue;
                foreach (var cell in Images(drawn))
                {
                    if (!topOf.TryGetValue(cell, out var index) || !movable.Contains(cell)) continue;
                    var found = segments[index].YTop;
                    segments[index] = segments[index] with { YTop = Math.Max(segments[index].YFloor, top) };
                    var left = segments[index].YTop;
                    var (floor, others) = (segments[index].YFloor, beside.GetValueOrDefault(cell));
                    if (found != left) moved.Add(SketchRasterizer.Moved(cell, CourseSet.Span(floor, found - 1), CourseSet.Span(floor, left - 1), others));
                }
            }
            ran.Add(new GroundMove(GroundKinds.Fix, new PieceId(PieceKinds.Fix, fix.Name, 0)) { Name = Stages[at], Reach = fix.Reach }.Between(moved));
        }
        return ran;
    }

    private static bool Steepens(IReadOnlyDictionary<Column, int> tops, HashSet<Column> movable,
                                 Column cell, int top)
    {
        foreach (var next in cell.Beside())
        {
            if (movable.Contains(next) || !tops.TryGetValue(next, out var fixedTop)) continue;
            if (Math.Abs(top - fixedTop) > Math.Max(1, Math.Abs(tops[cell] - fixedTop))) return true;
        }
        return false;
    }

    private static HashSet<Column> Movable(SketchImages sketch, IReadOnlyList<GroundMove> history,
                                                   IReadOnlySet<Column> wet, IReadOnlySet<Column> modified,
                                                   GroundHold reach, Func<Column, IEnumerable<Column>> images)
    {
        var last = new Dictionary<Column, GroundMove>();
        foreach (var stage in history)
            foreach (var cell in stage.Columns)
                last[cell] = stage;
        if (history.LastOrDefault(stage => stage.Kind == GroundKinds.Modifier) is { } modifier)
            foreach (var cell in modified)
                if (last.GetValueOrDefault(cell)?.Kind != GroundKinds.Modifier) last[cell] = modifier;
        var places = history.Where(stage => stage.Hold is GroundHold.Structure or GroundHold.Place).SelectMany(stage => stage.Columns).ToHashSet();
        var (held, riders) = SketchRasterizer.StackRelations(sketch);
        var kept = new HashSet<Column>(riders.SelectMany(rider => rider.Cells));
        foreach (var cell in held)
            if (!(last.TryGetValue(cell, out var by) && by.Hold != GroundHold.None && GroundMove.Moves(reach, by.Hold)
                  && !places.Contains(cell)))
                kept.Add(cell);
        foreach (var cell in wet) kept.UnionWith(cell.Within(1).Cells());
        var movable = new HashSet<Column>();
        foreach (var (cell, stage) in last)
            if (stage.Kind is GroundKinds.Mesh or GroundKinds.Modifier
                || GroundKinds.Standing.Contains(stage.Kind) && (GroundMove.Moves(reach, stage.Hold) || stage.Sides.Contains(cell)))
                movable.Add(cell);
        foreach (var cell in SketchRasterizer.MeshCells(sketch))
            if (!last.TryGetValue(cell, out var stage) || stage.Kind is GroundKinds.Shapes or GroundKinds.Mesh)
                movable.Add(cell);
        movable.ExceptWith(kept.SelectMany(images));
        return movable;
    }
}
