using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Change;

/// <summary>Runs a layout's modifier stack over the ground its layers built.</summary>
internal static class SketchTerraform
{
    /// <summary>Apply every enabled modifier, in list order, to the segments, filling the moved columns and courses, and answer the water.</summary>
    public static Dictionary<Column, WetColumn> Run(SketchImages sketch, List<ColumnSegment> segments,
                                                      IReadOnlySet<Column> lofted,
                                                      List<int>? changed = null,
                                                      List<(int At, string Id, List<(Column Cell, CourseSet Before, CourseSet After)> Columns)>? moves = null) =>
        RunStack(sketch, segments, lofted, changed, moves);

    /// <summary>The floors of halls as the modifiers that name them leave them, in list order.</summary>
    /// <param name="sketch">The layout.</param>
    /// <param name="floors">Per hall shape, its id, tops as y and starting y.</param>
    /// <param name="held">The columns that keep their stated top.</param>
    /// <param name="changed">Takes each modifier's changed columns, in list order.</param>
    /// <param name="moved">Takes each column a modifier moves: its id, the column and the top before and after.</param>
    public static Dictionary<Column, int> ShapeFloors(SketchImages sketch,
        IReadOnlyList<(string Id, IReadOnlyDictionary<Column, int> Tops, int Bottom)> floors,
        IReadOnlySet<Column> held, List<int>? changed = null, Action<string, Column, int, int>? moved = null)
    {
        var tops = new Dictionary<Column, int>();
        var bottom = new Dictionary<Column, int>();
        foreach (var (_, cells, from) in floors)
            foreach (var (cell, top) in cells) (tops[cell], bottom[cell]) = (top, from);
        var steps = sketch.Modifiers.Select((modifier, at) => (At: at, Modifier: modifier, Grounds: ModifierGrounds.Of(modifier)))
            .Where(step => step.Grounds.OnFloors && step.Grounds.Floors.All(id => floors.Any(floor => floor.Id == id))).ToList();
        if (steps.Count == 0) return tops;

        var cellsOf = SketchRasterizer.ShapeCells(sketch, steps.SelectMany(step => step.Grounds.Named).ToHashSet(StringComparer.Ordinal));
        var columns = tops.Keys.ToArray();
        var xs = columns.Select(cell => cell.Centre[0]).ToArray();
        var zs = columns.Select(cell => cell.Centre[1]).ToArray();
        var heights = columns.Select(cell => (double)tops[cell]).ToArray();
        var surfaces = new double[columns.Length];
        Array.Fill(surfaces, double.NaN);
        var owners = new int[columns.Length];
        foreach (var step in steps)
        {
            if (sketch.Run(step.Modifier) is not { } spec) continue;
            var left = columns.Select(cell => held.Contains(cell) || !step.Grounds.Passes(cell, cellsOf)
                || !step.Grounds.Floors.All(id => floors.Any(floor => floor.Id == id && floor.Tops.ContainsKey(cell)))).ToArray();
            var previous = (double[])heights.Clone();
            Apply(spec, heights, xs, zs, surfaces, owners, step.At, left);
            for (var at = 0; at < heights.Length; at++)
                heights[at] = double.IsFinite(heights[at]) ? Math.Max(bottom[columns[at]] + 1, heights[at]) : previous[at];
            if (changed is not null) changed[step.At] += Moved(previous, heights);
            if (moved is null) continue;
            for (var at = 0; at < heights.Length; at++)
            {
                var (before, after) = (Column.CourseNearest(previous[at]), Column.CourseNearest(heights[at]));
                if (before != after) moved(step.Modifier.Id, columns[at], before, after);
            }
        }
        for (var at = 0; at < columns.Length; at++) tops[columns[at]] = Column.CourseNearest(heights[at]);
        return tops;
    }

    /// <summary>The index of each column's ground: its highest segment among the layers that are terrain.</summary>
    internal static Dictionary<Column, int> TopsOf(SketchImages sketch, List<ColumnSegment> segments)
    {
        var terrain = sketch.Layers.Where(layer => !layer.OfPiece && !layer.SeatsOnGround)
                                   .Select(layer => layer.Id!).ToHashSet(StringComparer.Ordinal);
        var topOf = new Dictionary<Column, int>();
        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            if (!terrain.Contains(segment.Layer)) continue;
            if (!topOf.TryGetValue(segment.Cell, out var held) || Higher(segment, segments[held])) topOf[segment.Cell] = index;
        }
        return topOf;
    }

    private static Dictionary<Column, WetColumn> RunStack(SketchImages sketch, List<ColumnSegment> segments,
                                                                  IReadOnlySet<Column> lofted,
                                                                  List<int>? changed,
                                                                  List<(int At, string Id, List<(Column Cell, CourseSet Before, CourseSet After)> Columns)>? moves)
    {
        var wet = new Dictionary<Column, WetColumn>();
        moves?.Clear();
        changed?.Clear();
        var modifiers = sketch.Modifiers;
        changed?.AddRange(new int[modifiers.Count]);
        var steps = modifiers.Select((modifier, at) => (At: at, Modifier: modifier, Spec: sketch.Run(modifier)))
                             .Where(step => step.Spec is not null && !ModifierGrounds.Of(step.Modifier).OnFloors).ToList();
        if (steps.Count == 0) return wet;

        var topOf = TopsOf(sketch, segments);
        var (holding, riders) = SketchRasterizer.StackRelations(sketch);
        holding.UnionWith(lofted);
        var moving = topOf.Where(entry => !holding.Contains(entry.Key)).ToArray();
        if (moving.Length == 0) return wet;
        var beside = moves is null ? [] : SketchRasterizer.Beside(segments, moving);
        var floors = moving.Select(entry => segments[entry.Value].YFloor).ToArray();

        var centres = moving.Select(entry => entry.Key.Centre).ToArray();
        var xs = centres.Select(centre => centre[0]).ToArray();
        var zs = centres.Select(centre => centre[1]).ToArray();
        var heights = moving.Select(entry => (double)segments[entry.Value].YTop).ToArray();
        var before = (double[])heights.Clone();
        var surfaces = new double[moving.Length];
        Array.Fill(surfaces, double.NaN);
        var owners = new int[moving.Length];
        var weights = FadeIn(moving, holding, SketchRasterizer.MeshCells(sketch));
        var previous = changed is null && moves is null && weights is null ? null : (double[])heights.Clone();
        var cellsOf = SketchRasterizer.ShapeCells(sketch, steps.SelectMany(step => ModifierGrounds.Of(step.Modifier).Named)
                                                                .ToHashSet(StringComparer.Ordinal));
        var beforeLast = moves is null ? null : new double[heights.Length];
        foreach (var step in steps)
        {
            if (beforeLast is not null) Array.Copy(previous!, beforeLast, heights.Length);
            Apply(step.Spec!, heights, xs, zs, surfaces, owners, step.At, LeftOut(ModifierGrounds.Of(step.Modifier), cellsOf, moving));
            if (previous is null) continue;
            if (weights is not null)
                for (var at = 0; at < heights.Length; at++)
                    if (weights[at] < 1 && double.IsFinite(heights[at]) && double.IsFinite(previous[at]))
                        heights[at] = previous[at] + (heights[at] - previous[at]) * weights[at];
            if (changed is not null) changed[step.At] = Moved(previous, heights);
            moves?.Add((step.At, step.Modifier.Id ?? $"modifier {step.At}", MovedCourses(previous, heights, moving, floors, beside)));
            Array.Copy(heights, previous, heights.Length);
        }

        HoldWater(moving, heights, surfaces, owners, owner => modifiers[owner].Op == ModifierOps.River);

        var changeAt = new Dictionary<Column, double>(moving.Length);
        for (var at = 0; at < moving.Length; at++)
            if (double.IsFinite(heights[at])) changeAt[moving[at].Key] = heights[at] - before[at];

        // A rider's columns take the ground's change rather than their own run through the stack.
        var shifted = new Dictionary<Column, double>();
        foreach (var (mode, cells) in riders)
        {
            var under = cells.Where(changeAt.ContainsKey).ToList();
            if (under.Count == 0) continue;
            var median = under.Select(cell => changeAt[cell]).Order().ElementAt(under.Count / 2);
            foreach (var cell in under) shifted[cell] = mode == HeightModes.Drape ? changeAt[cell] : median;
        }

        for (var at = 0; at < moving.Length; at++)
        {
            var (cell, index) = moving[at];
            var change = shifted.TryGetValue(cell, out var ride) ? ride : changeAt.GetValueOrDefault(cell);
            if (change != 0)
            {
                var segment = segments[index];
                segments[index] = segment with
                {
                    YTop = Math.Max(segment.YFloor, Column.CourseNearest(segment.YTop + change)),
                };
            }
            if (double.IsFinite(surfaces[at]) && segments[index].YTop < surfaces[at])
                wet[cell] = new WetColumn((int)Math.Floor(surfaces[at]), modifiers[owners[at]].Id);
        }

        // The stack settles once, after its last modifier: banks are raised to their water and riders moved. The
        // last modifier's entry holds the courses from the ground it found to the ground the stack left.
        if (moves is { Count: > 0 })
        {
            var left = moving.Select(entry => (double)segments[entry.Value].YTop).ToArray();
            for (var at = 0; at < left.Length; at++)
                if (!double.IsFinite(heights[at])) left[at] = double.NaN;
            moves[^1] = moves[^1] with { Columns = MovedCourses(beforeLast!, left, moving, floors, beside) };
        }
        return wet;
    }

    /// <summary>The distance from held ground within which a mesh's column takes none of a modifier's change, in
    /// blocks.</summary>
    internal const double FadeFrom = 3;

    /// <summary>The distance from held ground from which a mesh's column takes all of a modifier's change, in
    /// blocks.</summary>
    internal const double FadeTo = 10;

    private static double[]? FadeIn(KeyValuePair<Column, int>[] moving, HashSet<Column> holding,
                                    HashSet<Column> mesh)
    {
        if (mesh.Count == 0 || holding.Count == 0) return null;
        var fading = moving.Select(entry => entry.Key).Where(mesh.Contains).ToList();
        if (fading.Count == 0) return null;
        var grid = ColumnRect.Around(fading).Grown((int)Math.Ceiling(FadeTo));
        var toHeld = DistanceTransform.ToNearest(grid, holding.Contains);
        var weights = new double[moving.Length];
        var faded = false;
        for (var at = 0; at < moving.Length; at++)
        {
            weights[at] = 1;
            if (!mesh.Contains(moving[at].Key)) continue;
            weights[at] = Math.Clamp((toHeld[grid.IndexOf(moving[at].Key)] - FadeFrom) / (FadeTo - FadeFrom), 0, 1);
            faded |= weights[at] < 1;
        }
        return faded ? weights : null;
    }

    private static void HoldWater(KeyValuePair<Column, int>[] moving, double[] heights, double[] surfaces,
                                  int[] owners, Func<int, bool> flowing)
    {
        var indexOf = new Dictionary<Column, int>(moving.Length);
        for (var at = 0; at < moving.Length; at++) indexOf[moving[at].Key] = at;
        bool Wet(int at) => double.IsFinite(surfaces[at]) && heights[at] < surfaces[at];

        var reach = (double[])surfaces.Clone();
        var body = (int[])owners.Clone();
        var lowest = new Dictionary<int, double>();
        for (var at = 0; at < moving.Length; at++)
            if (Wet(at) && flowing(body[at]))
                lowest[body[at]] = Math.Min(lowest.GetValueOrDefault(body[at], double.PositiveInfinity), reach[at]);
        bool Falls(int from, int to) => body[from] == body[to]
            ? reach[from] != reach[to]
            : lowest.TryGetValue(owners[from], out var floor) && surfaces[from] > floor;

        var queue = new PriorityQueue<int, double>();
        for (var at = 0; at < moving.Length; at++)
            if (Wet(at)) queue.Enqueue(at, -surfaces[at]);
        if (queue.Count == 0) return;
        while (queue.TryDequeue(out var at, out var priority))
        {
            if (-priority < surfaces[at]) continue;
            foreach (var next in moving[at].Key.Beside())
                if (indexOf.TryGetValue(next, out var beside) && Wet(beside) && surfaces[beside] < surfaces[at]
                    && !Falls(at, beside))
                {
                    surfaces[beside] = surfaces[at];
                    owners[beside] = owners[at];
                    queue.Enqueue(beside, -surfaces[beside]);
                }
        }

        var raised = new double[moving.Length];
        for (var at = 0; at < moving.Length; at++)
        {
            raised[at] = heights[at];
            if (Wet(at)) continue;
            foreach (var next in moving[at].Key.Beside(Neighbours.Eight))
                if (indexOf.TryGetValue(next, out var beside) && Wet(beside))
                    raised[at] = Math.Max(raised[at], surfaces[beside]);
        }
        Array.Copy(raised, heights, heights.Length);
    }

    private static bool[]? LeftOut(ModifierGrounds grounds, Dictionary<string, HashSet<Column>> cellsOf,
                                   KeyValuePair<Column, int>[] moving)
    {
        if (grounds is { Within.Count: 0, Without.Count: 0 }) return null;
        var left = moving.Select(entry => !grounds.Passes(entry.Key, cellsOf)).ToArray();
        return left.Any(flag => flag) ? left : null;
    }

    /// <summary>Runs one step over the heights, with the columns flagged in <paramref name="left"/> taken out of
    /// the run altogether: the operation neither moves them nor reads them. A column the step wets takes the
    /// step's surface in place of what an earlier step wrote and is owned by <paramref name="owner"/>, the
    /// step's position in the stack.</summary>
    private static void Apply(ModifierSpec spec, double[] heights, double[] xs, double[] zs, double[] surfaces,
                              int[] owners, int owner, bool[]? left)
    {
        var kept = left is null ? Enumerable.Range(0, heights.Length).ToArray()
                                : Enumerable.Range(0, heights.Length).Where(at => !left[at]).ToArray();
        var keptHeights = kept.Select(at => heights[at]).ToArray();
        var keptSurfaces = new double[kept.Length];
        Array.Fill(keptSurfaces, double.NaN);
        Modifiers.Apply(spec, keptHeights, kept.Select(at => xs[at]).ToArray(), kept.Select(at => zs[at]).ToArray(),
                        keptSurfaces, kept.Select(at => surfaces[at]).ToArray());
        for (var at = 0; at < kept.Length; at++)
        {
            heights[kept[at]] = keptHeights[at];
            if (double.IsNaN(keptSurfaces[at])) continue;
            surfaces[kept[at]] = keptSurfaces[at];
            owners[kept[at]] = owner;
        }
    }

    /// <summary>How many columns a step changed by a whole block once rounded.</summary>
    private static int Moved(double[] before, double[] after)
    {
        var moved = 0;
        for (var at = 0; at < before.Length; at++)
            if (double.IsFinite(before[at]) && double.IsFinite(after[at])
                && Column.CourseNearest(before[at]) != Column.CourseNearest(after[at])) moved++;
        return moved;
    }

    private static List<(Column Cell, CourseSet Before, CourseSet After)> MovedCourses(
        double[] before, double[] after, KeyValuePair<Column, int>[] cells, int[] floors,
        IReadOnlyDictionary<Column, CourseSet> beside)
    {
        var columns = new List<(Column Cell, CourseSet Before, CourseSet After)>();
        for (var at = 0; at < before.Length; at++)
        {
            if (!double.IsFinite(before[at]) || !double.IsFinite(after[at])) continue;
            var (found, left) = (Column.CourseNearest(before[at]), Column.CourseNearest(after[at]));
            if (found == left) continue;
            columns.Add(SketchRasterizer.Moved(cells[at].Key, CourseSet.Span(floors[at], found - 1),
                        CourseSet.Span(floors[at], Math.Max(floors[at], left) - 1), beside.GetValueOrDefault(cells[at].Key)));
        }
        return columns;
    }

    private static bool Higher(ColumnSegment segment, ColumnSegment other) =>
        segment.YTop > other.YTop || (segment.YTop == other.YTop && segment.YFloor < other.YFloor);

    /// <summary>The <paramref name="cells"/> inside or within <paramref name="width"/> blocks of any of <paramref name="areas"/>.</summary>
    internal static HashSet<Column> Near(IReadOnlyList<MaskArea> areas, IEnumerable<Column> cells,
                                                 double width)
    {
        var near = new HashSet<Column>();
        if (areas.Count == 0) return near;
        foreach (var cell in cells)
        {
            var centre = cell.Centre;
            if (areas.Any(area => (area.E(centre[0], centre[1]) - 1) * area.Scale <= width)) near.Add(cell);
        }
        return near;
    }
}
