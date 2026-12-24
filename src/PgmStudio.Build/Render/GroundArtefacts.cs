using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Build.Render;

/// <summary>The small-scale shapes a built ground is read for: things a single block wide or a single block
/// deep, and things too long and too regular to read as grown.</summary>
public enum GroundArtefactKind
{
    /// <summary>A column lower than all four of its neighbours: a player running over it is stuck.</summary>
    Hole,

    /// <summary>A column higher than all eight of its neighbours.</summary>
    LoneBlock,

    /// <summary>A column higher than three of its four neighbours: the tip of a spur.</summary>
    SpurTip,

    /// <summary>A column lower than three of its four neighbours: a notch cut one block into an edge.</summary>
    Indent,

    /// <summary>A column higher than both neighbours on one axis: a line one block wide standing up.</summary>
    Ridge,

    /// <summary>A column lower than both neighbours on one axis: a groove one block wide.</summary>
    Trench,

    /// <summary>The top of a raised arm one or two blocks wide.</summary>
    Finger,

    /// <summary>The floor of a sunk arm one or two blocks wide.</summary>
    Gully,

    /// <summary>A terrace edge that keeps one line, along an axis or a diagonal, for
    /// <see cref="GroundArtefacts.StraightRun"/> blocks or more.</summary>
    StraightEdge,

    /// <summary>A staircase of <see cref="GroundArtefacts.StairTreads"/> or more treads of one length, each
    /// <see cref="GroundArtefacts.StairShortestTread"/> long or more, rising one block at a time.</summary>
    EvenStairs,

    /// <summary>The upper columns along a step no walk takes (<see cref="Step"/>) between ground two build steps
    /// laid: one artefact a run of equal step between the same two.</summary>
    Seam,

    /// <summary>The upper columns of a drop the ground on both sides does not lead into.</summary>
    Lip,

    /// <summary>The rim of a large flat where the ground close by stands far above or below it.</summary>
    FlatFace,
}

/// <summary>One artefact: the cells it covers, the middle one, the surface's value there, the box they lie in and
/// the one number that sizes it — the depth of a hole, the height of a lone block, the length of a straight edge,
/// the tread of a staircase, the most cells a finger or gully stands out by, the step of a seam and 1 for the others.
/// <paramref name="Beside"/> is, for a seam, the build step that laid the lower side; null for every other kind.</summary>
public sealed record GroundArtefact(
    GroundArtefactKind Kind, IReadOnlyList<Column> Cells, Column At, int Top,
    int MinX, int MinZ, int MaxX, int MaxZ, int Measure, string? Beside = null);

/// <summary>
/// The small-scale artefacts of a ground surface, found by local predicates over the columns' top courses. A
/// column a caller does not count as ground is treated as missing, so nothing is found against a house. A column
/// on the board's outline, with three neighbours and the fourth off the surface, is a spur tip where it stands above
/// all three and an indent where it stands below them; every other kind needs all four neighbours.
/// Cells of one kind that touch, corners included, are one artefact.
/// </summary>
public static class GroundArtefacts
{
    /// <summary>The shortest run a terrace edge keeps one line for to be a straight edge, in blocks, along an
    /// axis.</summary>
    public const int StraightRun = 8;

    /// <summary>The same along a diagonal, in cells: six diagonal cells span eight and a half blocks.</summary>
    public const int DiagonalRun = 6;

    /// <summary>The fewest equal treads a staircase is even over.</summary>
    public const int StairTreads = 3;

    /// <summary>The shortest tread an even staircase is counted over. A run of one-block treads is a 1:1 ramp,
    /// which is a shape an author asks for, so it is not one.</summary>
    public const int StairShortestTread = 2;

    /// <summary>Every artefact of <paramref name="surface"/>, in <see cref="GroundArtefactKind"/> order and
    /// largest first within a kind.</summary>
    /// <param name="surface">The course each column's ground tops at.</param>
    /// <param name="isGround">Whether a column counts as ground; null counts every column of the surface.</param>
    /// <param name="laidBy">The build step that laid each column, null where none is known; null finds no seam.</param>
    public static List<GroundArtefact> Find(
        IReadOnlyDictionary<Column, int> surface, Func<int, int, bool>? isGround = null,
        Func<int, int, string?>? laidBy = null)
    {
        var found = new List<GroundArtefact>();
        if (surface.Count == 0) return found;
        var grid = Grid.Of(surface, isGround);
        var marks = new Dictionary<GroundArtefactKind, Dictionary<Column, int>>();
        void Mark(GroundArtefactKind kind, Column cell, int measure)
        {
            if (!marks.TryGetValue(kind, out var cells)) marks[kind] = cells = [];
            cells[cell] = Math.Max(measure, cells.GetValueOrDefault(cell));
        }

        var single = new HashSet<Column>();
        foreach (var cell in grid.Bounds.Cells())
        {
            if (grid.At(cell) is not { } here) continue;
            if (Orthogonal(grid, cell) is not { } around)
            {
                if (Outline(grid, cell) is not { } edge) continue;
                var edgeKind = edge.All(next => here > next) ? GroundArtefactKind.SpurTip
                    : edge.All(next => here < next) ? GroundArtefactKind.Indent : (GroundArtefactKind?)null;
                if (edgeKind is not { } onEdge) continue;
                Mark(onEdge, cell, 1);
                single.Add(cell);
                continue;
            }
            int higher = 0, lower = 0;
            foreach (var next in around) { if (here > next) higher++; else if (here < next) lower++; }
            var kind = (GroundArtefactKind?)null;
            var measure = 1;
            if (lower == 4) (kind, measure) = (GroundArtefactKind.Hole, around.Min() - here);
            else if (higher == 4 && cell.Beside(Neighbours.Eight).All(next => grid.At(next) is not { } top || top < here))
                (kind, measure) = (GroundArtefactKind.LoneBlock, here - around.Max());
            else if (higher >= 3) kind = GroundArtefactKind.SpurTip;
            else if (lower == 3) kind = GroundArtefactKind.Indent;
            else if (here > around[0] && here > around[1] || here > around[2] && here > around[3])
                kind = GroundArtefactKind.Ridge;
            else if (here < around[0] && here < around[1] || here < around[2] && here < around[3])
                kind = GroundArtefactKind.Trench;
            if (kind is not { } named) continue;
            Mark(named, cell, measure);
            single.Add(cell);
        }

        Arms(grid, single, raised: true, (cell, width) => Mark(GroundArtefactKind.Finger, cell, width));
        Arms(grid, single, raised: false, (cell, width) => Mark(GroundArtefactKind.Gully, cell, width));
        StraightEdges(grid, (cell, length) => Mark(GroundArtefactKind.StraightEdge, cell, length));
        EvenStairs(grid, (cell, tread) => Mark(GroundArtefactKind.EvenStairs, cell, tread));
        var ground = isGround is null ? surface
            : surface.Where(column => isGround(column.Key.X, column.Key.Z)).ToDictionary(column => column.Key, column => column.Value);
        marks[GroundArtefactKind.Lip] = new(GroundJoins.Lips(ground));
        marks[GroundArtefactKind.FlatFace] = new(GroundJoins.FlatFaces(ground));

        foreach (var kind in Enum.GetValues<GroundArtefactKind>())
        {
            if (kind == GroundArtefactKind.Seam)
            {
                if (laidBy is not null) found.AddRange(Seams(grid, laidBy, surface));
                continue;
            }
            if (!marks.TryGetValue(kind, out var cells)) continue;
            var pieces = Columns.Of(cells.Keys).Components(Neighbours.Eight)
                .Select(piece => Artefact(kind, piece, cells, surface))
                .OrderByDescending(artefact => artefact.Cells.Count).ThenByDescending(artefact => artefact.Measure)
                .ThenBy(artefact => artefact.At.X).ThenBy(artefact => artefact.At.Z);
            found.AddRange(pieces);
        }
        return found;
    }

    private static IEnumerable<GroundArtefact> Seams(Grid grid, Func<int, int, string?> laidBy,
        IReadOnlyDictionary<Column, int> surface)
    {
        var runs = new Dictionary<(string Upper, string Lower, int Step), Dictionary<Column, int>>();
        foreach (var cell in grid.Bounds.Cells())
        {
            if (grid.At(cell) is not { } here || laidBy(cell.X, cell.Z) is not { } upper) continue;
            foreach (var beside in cell.Beside())
            {
                if (grid.At(beside) is not { } next || next >= here) continue;
                var step = Step.Of(here, [next]);
                if (Step.IsWalked(step) || laidBy(beside.X, beside.Z) is not { } lower || lower == upper) continue;
                var key = (upper, lower, step);
                if (!runs.TryGetValue(key, out var cells)) runs[key] = cells = [];
                cells[cell] = step;
            }
        }
        return runs
            .SelectMany(run => Columns.Of(run.Value.Keys).Components(Neighbours.Eight)
                .Select(piece => Artefact(GroundArtefactKind.Seam, piece, run.Value, surface) with { Beside = run.Key.Lower }))
            .OrderByDescending(artefact => artefact.Cells.Count).ThenByDescending(artefact => artefact.Measure)
            .ThenBy(artefact => artefact.At.X).ThenBy(artefact => artefact.At.Z);
    }

    private static GroundArtefact Artefact(GroundArtefactKind kind, Columns part,
        Dictionary<Column, int> measures, IReadOnlyDictionary<Column, int> surface)
    {
        List<Column> piece = [.. part.Select(cell => (cell.X, cell.Z)).Order()];
        var mean = new Vec3(piece.Average(cell => cell.X), 0, piece.Average(cell => cell.Z));
        var at = piece.MinBy(cell =>
        {
            var off = new Vec3(cell.X, 0, cell.Z) - mean;
            return off.Dot(off);
        });
        var bounds = part.Bounds;
        return new GroundArtefact(kind, piece, at, surface[at], bounds.MinX, bounds.MinZ, bounds.LastX, bounds.LastZ,
            piece.Max(cell => measures[cell]));
    }

    private static int[]? Orthogonal(Grid grid, Column cell) => Tops(grid, cell.Beside());

    private static int[]? Outline(Grid grid, Column cell)
        => cell.Beside().Where(grid.Holds).ToList() is { Count: 3 } held ? Tops(grid, held) : null;

    private static int[]? Tops(Grid grid, IEnumerable<Column> cells)
    {
        var tops = new List<int>(4);
        foreach (var cell in cells)
        {
            if (grid.At(cell) is not { } top) return null;
            tops.Add(top);
        }
        return [.. tops];
    }

    private static void Arms(Grid grid, HashSet<Column> single, bool raised, Action<Column, int> mark)
    {
        int LevelUpward(Column cell) => grid.At(cell) is { } top ? raised ? top : -top : int.MinValue;
        var bounds = grid.Bounds;
        var lowest = new int[bounds.Area];
        foreach (var middle in bounds.Cells())
        {
            var least = LevelUpward(middle);
            if (least != int.MinValue)
                foreach (var cell in middle.Within(1).Cells()) least = Math.Min(least, LevelUpward(cell));
            lowest[bounds.IndexOf(middle)] = least;
        }
        foreach (var cell in bounds.Cells())
        {
            if (grid.At(cell) is not { } top || lowest[bounds.IndexOf(cell)] == LevelUpward(cell) || single.Contains(cell)) continue;
            if (cell.Within(1).Cells().Any(middle => bounds.Contains(middle) && lowest[bounds.IndexOf(middle)] >= LevelUpward(cell))) continue;
            if (Orthogonal(grid, cell) is not { } around) continue;
            var standsOut = raised ? top - around.Min() : around.Max() - top;
            if (standsOut > 0) mark(cell, standsOut);
        }
    }

    private static void StraightEdges(Grid grid, Action<Column, int> mark)
    {
        foreach (var (along, across) in new[] { (Side.East, Side.South), (Side.East, Side.North), (Side.South, Side.East), (Side.South, Side.West) })
            Runs(Lines(grid.Bounds, along.Outward()), StraightRun,
                cell => grid.At(cell) is { } upper && grid.At(cell.Toward(across)) is { } lower && upper > lower
                    ? (upper, lower) : null, mark);
        foreach (var (toX, toZ) in new[] { (Side.East, Side.South), (Side.East, Side.North) })
            foreach (var (sideX, sideZ) in new[] { (toX, toZ.Opposite()), (toX.Opposite(), toZ) })
                Runs(Lines(grid.Bounds, default(Column).Toward(toX).Toward(toZ)), DiagonalRun,
                    cell => grid.At(cell) is { } upper && grid.At(cell.Toward(sideX)) is { } one && grid.At(cell.Toward(sideZ)) is { } other
                        && one < upper && other < upper ? (upper, 0) : null, mark);
    }

    private static void Runs(IEnumerable<IEnumerable<Column>> lines, int least,
        Func<Column, (int, int)?> key, Action<Column, int> mark)
    {
        foreach (var line in lines)
        {
            var run = new List<Column>();
            (int, int)? held = null;
            void Close()
            {
                if (run.Count >= least) foreach (var cell in run) mark(cell, run.Count);
                run.Clear();
            }
            foreach (var cell in line)
            {
                var here = key(cell);
                if (here is null || here != held) Close();
                held = here;
                if (here is not null) run.Add(cell);
            }
            Close();
        }
    }

    private static IEnumerable<IEnumerable<Column>> Lines(ColumnRect bounds, Column step)
    {
        return bounds.Cells().Where(cell => !bounds.Contains(cell.Shifted(-step.X, -step.Z))).Select(From);

        IEnumerable<Column> From(Column start)
        {
            for (var cell = start; bounds.Contains(cell); cell = cell.Shifted(step.X, step.Z)) yield return cell;
        }
    }

    private static void EvenStairs(Grid grid, Action<Column, int> mark)
    {
        foreach (var along in new[] { Side.East, Side.South })
            foreach (var line in Lines(grid.Bounds, along.Outward()).Select(cells => cells.ToList()))
            {
                var flats = new List<(int From, int To, int? Top)>();
                var from = 0;
                for (var at = 1; at <= line.Count; at++)
                    if (at == line.Count || grid.At(line[at]) != grid.At(line[from]))
                    {
                        flats.Add((from, at - 1, grid.At(line[from])));
                        from = at;
                    }
                for (var first = 0; first + 1 < flats.Count;)
                {
                    if (flats[first].Top is not { } start || flats[first + 1].Top is not { } next || Math.Abs(next - start) != 1)
                    {
                        first++;
                        continue;
                    }
                    var step = next - start;
                    var last = first + 1;
                    while (last + 1 < flats.Count && flats[last + 1].Top is { } after && after - flats[last].Top == step) last++;
                    var treads = flats.GetRange(first + 1, Math.Max(0, last - first - 1));
                    for (var lead = 0; lead < treads.Count;)
                    {
                        var tread = treads[lead].To - treads[lead].From + 1;
                        var end = lead;
                        while (end + 1 < treads.Count && treads[end + 1].To - treads[end + 1].From + 1 == tread) end++;
                        if (end - lead + 1 >= StairTreads && tread >= StairShortestTread)
                            for (var index = lead; index <= end; index++)
                                for (var at = treads[index].From; at <= treads[index].To; at++)
                                    mark(line[at], tread);
                        lead = end + 1;
                    }
                    first = last;
                }
            }
    }

    private sealed class Grid
    {
        private readonly int?[] _tops;
        private readonly bool[] _held;

        private Grid(ColumnRect bounds) => (Bounds, _tops, _held) = (bounds, new int?[bounds.Area], new bool[bounds.Area]);

        public ColumnRect Bounds { get; }

        /// <summary>The top of a column of ground, or null for any other.</summary>
        public int? At(Column cell) => Bounds.Contains(cell) ? _tops[Bounds.IndexOf(cell)] : null;

        /// <summary>Whether the surface holds the column, ground or not.</summary>
        public bool Holds(Column cell) => Bounds.Contains(cell) && _held[Bounds.IndexOf(cell)];

        public static Grid Of(IReadOnlyDictionary<Column, int> surface, Func<int, int, bool>? isGround)
        {
            var grid = new Grid(ColumnRect.Around(surface.Keys));
            foreach (var (cell, top) in surface)
            {
                var index = grid.Bounds.IndexOf(cell);
                grid._held[index] = true;
                if (isGround is null || isGround(cell.X, cell.Z)) grid._tops[index] = top;
            }
            return grid;
        }
    }
}
