using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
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
    GroundArtefactKind Kind, IReadOnlyList<(int X, int Z)> Cells, (int X, int Z) At, int Top,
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

    /// <summary>The least drop a lip is measured over: one more than a climb.</summary>
    public const int LipDrop = Step.MaxClimb + 1;

    /// <summary>How far past the inclines on both sides a drop reaches to be a lip.</summary>
    public const int LipExcess = 3;

    /// <summary>The blocks on each side of a drop its inclines are averaged over.</summary>
    public const int LipReach = 2;

    /// <summary>The fewest columns at one height, each with all eight neighbours at it, that make a flat.</summary>
    public const int FlatLeast = 40;

    /// <summary>How far out from a flat's rim the ground beside it is read.</summary>
    public const int FaceReach = 3;

    /// <summary>The least height the ground beside a flat stands above or below it for the rim to be a face.</summary>
    public const int FaceRise = 5;

    /// <summary>Every artefact of <paramref name="surface"/>, in <see cref="GroundArtefactKind"/> order and
    /// largest first within a kind.</summary>
    /// <param name="surface">The course each column's ground tops at.</param>
    /// <param name="isGround">Whether a column counts as ground; null counts every column of the surface.</param>
    /// <param name="laidBy">The build step that laid each column, null where none is known; null finds no seam.</param>
    public static List<GroundArtefact> Find(
        IReadOnlyDictionary<(int X, int Z), int> surface, Func<int, int, bool>? isGround = null,
        Func<int, int, string?>? laidBy = null)
    {
        var found = new List<GroundArtefact>();
        if (surface.Count == 0) return found;
        var grid = Grid.Of(surface, isGround);
        var marks = new Dictionary<GroundArtefactKind, Dictionary<(int X, int Z), int>>();
        void Mark(GroundArtefactKind kind, int x, int z, int measure)
        {
            if (!marks.TryGetValue(kind, out var cells)) marks[kind] = cells = [];
            var cell = (grid.MinX + x, grid.MinZ + z);
            cells[cell] = Math.Max(measure, cells.GetValueOrDefault(cell));
        }

        var single = new bool[grid.Width * grid.Depth];
        for (var z = 0; z < grid.Depth; z++)
            for (var x = 0; x < grid.Width; x++)
            {
                if (grid.At(x, z) is not { } here) continue;
                if (Orthogonal(grid, x, z) is not { } around)
                {
                    if (Outline(grid, x, z) is not { } edge) continue;
                    var edgeKind = edge.All(next => here > next) ? GroundArtefactKind.SpurTip
                        : edge.All(next => here < next) ? GroundArtefactKind.Indent : (GroundArtefactKind?)null;
                    if (edgeKind is not { } onEdge) continue;
                    Mark(onEdge, x, z, 1);
                    single[z * grid.Width + x] = true;
                    continue;
                }
                int higher = 0, lower = 0;
                foreach (var next in around) { if (here > next) higher++; else if (here < next) lower++; }
                var kind = (GroundArtefactKind?)null;
                var measure = 1;
                if (lower == 4) (kind, measure) = (GroundArtefactKind.Hole, around.Min() - here);
                else if (higher == 4 && Diagonal(grid, x, z).All(next => next is not { } corner || corner < here))
                    (kind, measure) = (GroundArtefactKind.LoneBlock, here - around.Max());
                else if (higher >= 3) kind = GroundArtefactKind.SpurTip;
                else if (lower == 3) kind = GroundArtefactKind.Indent;
                else if (here > around[0] && here > around[1] || here > around[2] && here > around[3])
                    kind = GroundArtefactKind.Ridge;
                else if (here < around[0] && here < around[1] || here < around[2] && here < around[3])
                    kind = GroundArtefactKind.Trench;
                if (kind is not { } named) continue;
                Mark(named, x, z, measure);
                single[z * grid.Width + x] = true;
            }

        Arms(grid, single, raised: true, (x, z, width) => Mark(GroundArtefactKind.Finger, x, z, width));
        Arms(grid, single, raised: false, (x, z, width) => Mark(GroundArtefactKind.Gully, x, z, width));
        StraightEdges(grid, (x, z, length) => Mark(GroundArtefactKind.StraightEdge, x, z, length));
        EvenStairs(grid, (x, z, tread) => Mark(GroundArtefactKind.EvenStairs, x, z, tread));
        Lips(grid, (x, z, drop) => Mark(GroundArtefactKind.Lip, x, z, drop));
        FlatFaces(grid, (x, z, rise) => Mark(GroundArtefactKind.FlatFace, x, z, rise));

        foreach (var kind in Enum.GetValues<GroundArtefactKind>())
        {
            if (kind == GroundArtefactKind.Seam)
            {
                if (laidBy is not null) found.AddRange(Seams(grid, laidBy, surface));
                continue;
            }
            if (!marks.TryGetValue(kind, out var cells)) continue;
            var pieces = Columns.Of(cells.Keys.Select(cell => (Column)cell)).Components(Neighbours.Eight)
                .Select(piece => Artefact(kind, piece, cells, surface))
                .OrderByDescending(artefact => artefact.Cells.Count).ThenByDescending(artefact => artefact.Measure)
                .ThenBy(artefact => artefact.At.X).ThenBy(artefact => artefact.At.Z);
            found.AddRange(pieces);
        }
        return found;
    }

    /// <summary>Every seam: the upper column of each block edge between ground two different build steps laid
    /// whose tops differ by a step no walk takes, grouped by the two steps and the step's height.</summary>
    private static IEnumerable<GroundArtefact> Seams(Grid grid, Func<int, int, string?> laidBy,
        IReadOnlyDictionary<(int X, int Z), int> surface)
    {
        var runs = new Dictionary<(string Upper, string Lower, int Step), Dictionary<(int X, int Z), int>>();
        IReadOnlyList<(int X, int Z)> beside = Column.Steps(Neighbours.Four);
        for (var z = 0; z < grid.Depth; z++)
            for (var x = 0; x < grid.Width; x++)
            {
                if (grid.At(x, z) is not { } here) continue;
                var (cellX, cellZ) = (grid.MinX + x, grid.MinZ + z);
                if (laidBy(cellX, cellZ) is not { } upper) continue;
                foreach (var (stepX, stepZ) in beside)
                {
                    if (grid.At(x + stepX, z + stepZ) is not { } next || next >= here) continue;
                    var step = Step.Of(here, [next]);
                    if (Step.IsWalked(step) || laidBy(cellX + stepX, cellZ + stepZ) is not { } lower || lower == upper) continue;
                    var key = (upper, lower, step);
                    if (!runs.TryGetValue(key, out var cells)) runs[key] = cells = [];
                    cells[(cellX, cellZ)] = step;
                }
            }
        return runs
            .SelectMany(run => Columns.Of(run.Value.Keys.Select(cell => (Column)cell)).Components(Neighbours.Eight)
                .Select(piece => Artefact(GroundArtefactKind.Seam, piece, run.Value, surface) with { Beside = run.Key.Lower }))
            .OrderByDescending(artefact => artefact.Cells.Count).ThenByDescending(artefact => artefact.Measure)
            .ThenBy(artefact => artefact.At.X).ThenBy(artefact => artefact.At.Z);
    }

    private static GroundArtefact Artefact(GroundArtefactKind kind, Columns part,
        Dictionary<(int X, int Z), int> measures, IReadOnlyDictionary<(int X, int Z), int> surface)
    {
        List<(int X, int Z)> piece = [.. part.Select(cell => (cell.X, cell.Z)).Order()];
        double meanX = piece.Average(cell => cell.X), meanZ = piece.Average(cell => cell.Z);
        var at = piece.MinBy(cell => (cell.X - meanX) * (cell.X - meanX) + (cell.Z - meanZ) * (cell.Z - meanZ));
        var bounds = part.Bounds;
        return new GroundArtefact(kind, piece, at, surface[at], bounds.MinX, bounds.MinZ, bounds.LastX, bounds.LastZ,
            piece.Max(cell => measures[cell]));
    }

    /// <summary>The four orthogonal neighbours' tops in the order +x, −x, +z, −z, or null where one is not
    /// ground.</summary>
    private static int[]? Orthogonal(Grid grid, int x, int z)
        => grid.At(x + 1, z) is { } east && grid.At(x - 1, z) is { } west
           && grid.At(x, z + 1) is { } south && grid.At(x, z - 1) is { } north
            ? [east, west, south, north] : null;

    /// <summary>The tops of an outline column's three neighbours: those of a column whose fourth neighbour is off
    /// the surface altogether, not a column the caller does not count as ground; null for any other column.</summary>
    private static int[]? Outline(Grid grid, int x, int z)
    {
        (int X, int Z)[] around = [(x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1)];
        if (around.Count(cell => !grid.Holds(cell.X, cell.Z)) != 1) return null;
        var tops = around.Where(cell => grid.Holds(cell.X, cell.Z)).Select(cell => grid.At(cell.X, cell.Z)).ToArray();
        return tops.All(top => top is not null) ? [.. tops.Select(top => top!.Value)] : null;
    }

    private static IEnumerable<int?> Diagonal(Grid grid, int x, int z)
    {
        yield return grid.At(x + 1, z + 1);
        yield return grid.At(x + 1, z - 1);
        yield return grid.At(x - 1, z + 1);
        yield return grid.At(x - 1, z - 1);
    }

    /// <summary>The arms one or two blocks wide at each height: the cells of a level set that a 3×3 opening
    /// removes, standing at that level (raised) or at the level of a sunk set (not raised). A cell already
    /// marked as a one-cell artefact is left to that mark. The measure is how far the arm stands out.</summary>
    private static void Arms(Grid grid, bool[] single, bool raised, Action<int, int, int> mark)
    {
        var levels = new SortedSet<int>();
        for (var index = 0; index < grid.Tops.Length; index++)
            if (grid.Tops[index] is { } top) levels.Add(top);
        foreach (var level in levels)
        {
            var set = new bool[grid.Tops.Length];
            for (var index = 0; index < set.Length; index++)
                set[index] = grid.Tops[index] is { } top && (raised ? top >= level : top <= level);
            var opened = Square(Square(set, grid.Width, grid.Depth, grow: false), grid.Width, grid.Depth, grow: true);
            for (var z = 0; z < grid.Depth; z++)
                for (var x = 0; x < grid.Width; x++)
                {
                    var index = z * grid.Width + x;
                    if (!set[index] || opened[index] || single[index] || grid.Tops[index] != level
                        || Orthogonal(grid, x, z) is not { } around) continue;
                    var standsOut = raised ? level - around.Min() : around.Max() - level;
                    if (standsOut > 0) mark(x, z, standsOut);
                }
        }
    }

    /// <summary>A 3×3 erosion or dilation, a cell past the grid counted as unset.</summary>
    private static bool[] Square(bool[] mask, int width, int depth, bool grow)
    {
        var result = new bool[mask.Length];
        for (var z = 0; z < depth; z++)
            for (var x = 0; x < width; x++)
            {
                var hit = !grow;
                for (var dz = -1; dz <= 1 && hit != grow; dz++)
                    for (var dx = -1; dx <= 1 && hit != grow; dx++)
                    {
                        int nx = x + dx, nz = z + dz;
                        var on = nx >= 0 && nz >= 0 && nx < width && nz < depth && mask[nz * width + nx];
                        if (grow ? on : !on) hit = grow;
                    }
                result[z * width + x] = hit;
            }
        return result;
    }

    /// <summary>The upper cells of terrace edges that keep one line: along an axis, the pair of heights across
    /// the edge unchanged for <see cref="StraightRun"/> blocks; along a diagonal, a cell at one height whose two
    /// neighbours on the same side are both lower, for <see cref="DiagonalRun"/> cells in a row.</summary>
    private static void StraightEdges(Grid grid, Action<int, int, int> mark)
    {
        foreach (var (alongX, alongZ, acrossX, acrossZ) in new[] { (1, 0, 0, 1), (1, 0, 0, -1), (0, 1, 1, 0), (0, 1, -1, 0) })
            Runs(grid, alongX, alongZ, StraightRun,
                (x, z) => grid.At(x, z) is { } upper && grid.At(x + acrossX, z + acrossZ) is { } lower && upper > lower
                    ? (upper, lower) : null, mark);
        foreach (var (alongX, alongZ, sideX, sideZ) in new[] { (1, 1, 1, -1), (1, 1, -1, 1), (1, -1, 1, 1), (1, -1, -1, -1) })
            Runs(grid, alongX, alongZ, DiagonalRun,
                (x, z) => grid.At(x, z) is { } upper && grid.At(x + sideX, z) is { } one && grid.At(x, z + sideZ) is { } other
                    && one < upper && other < upper ? (upper, 0) : null, mark);
    }

    /// <summary>Walk every line of the grid in one direction and mark each run of cells whose key is the same
    /// and not null, <paramref name="least"/> cells long or more, with the run's length.</summary>
    private static void Runs(Grid grid, int alongX, int alongZ, int least,
        Func<int, int, (int, int)?> key, Action<int, int, int> mark)
    {
        foreach (var (startX, startZ) in Starts(grid, alongX, alongZ))
        {
            var run = new List<(int X, int Z)>();
            (int, int)? held = null;
            void Close()
            {
                if (run.Count >= least) foreach (var (x, z) in run) mark(x, z, run.Count);
                run.Clear();
            }
            for (int x = startX, z = startZ; x >= 0 && z >= 0 && x < grid.Width && z < grid.Depth; x += alongX, z += alongZ)
            {
                var here = key(x, z);
                if (here is null || here != held) Close();
                held = here;
                if (here is not null) run.Add((x, z));
            }
            Close();
        }
    }

    /// <summary>The first cell of every line of the grid running in the given direction.</summary>
    private static IEnumerable<(int X, int Z)> Starts(Grid grid, int alongX, int alongZ)
    {
        if (alongZ == 0) { for (var z = 0; z < grid.Depth; z++) yield return (0, z); yield break; }
        if (alongX == 0) { for (var x = 0; x < grid.Width; x++) yield return (x, 0); yield break; }
        var startZ = alongZ > 0 ? 0 : grid.Depth - 1;
        for (var x = 0; x < grid.Width; x++) yield return (x, startZ);
        for (var z = 0; z < grid.Depth; z++)
            if (z != startZ) yield return (0, z);
    }

    /// <summary>The treads of even staircases along x and along z: runs of one height bounded on both sides by
    /// a rise or fall of one block in the same direction, <see cref="StairTreads"/> or more of one length in a
    /// row, each <see cref="StairShortestTread"/> or longer.</summary>
    private static void EvenStairs(Grid grid, Action<int, int, int> mark)
    {
        foreach (var alongX in new[] { true, false })
        {
            var lines = alongX ? grid.Depth : grid.Width;
            var length = alongX ? grid.Width : grid.Depth;
            for (var line = 0; line < lines; line++)
            {
                (int X, int Z) Cell(int at) => alongX ? (at, line) : (line, at);
                var flats = new List<(int From, int To, int? Top)>();
                var from = 0;
                for (var at = 1; at <= length; at++)
                    if (at == length || grid.At(Cell(at).X, Cell(at).Z) != grid.At(Cell(from).X, Cell(from).Z))
                    {
                        flats.Add((from, at - 1, grid.At(Cell(from).X, Cell(from).Z)));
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
                                    mark(Cell(at).X, Cell(at).Z, tread);
                        lead = end + 1;
                    }
                    first = last;
                }
            }
        }
    }

    private static void Lips(Grid grid, Action<int, int, int> mark)
    {
        foreach (var (stepX, stepZ) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            for (var z = 0; z < grid.Depth; z++)
                for (var x = 0; x < grid.Width; x++)
                {
                    if (grid.At(x, z) is not { } here || grid.At(x + stepX, z + stepZ) is not { } next) continue;
                    var drop = here - next;
                    if (drop < LipDrop) continue;
                    var above = Incline(grid, x, z, -stepX, -stepZ);
                    var below = -Incline(grid, x + stepX, z + stepZ, stepX, stepZ);
                    if (drop - Math.Max(0, Math.Max(above ?? 0, below ?? 0)) >= LipExcess) mark(x, z, drop);
                }
    }

    private static double? Incline(Grid grid, int x, int z, int awayX, int awayZ)
    {
        var falls = new List<int>();
        for (var reach = 1; reach <= LipReach; reach++)
            if (grid.At(x + awayX * reach, z + awayZ * reach) is { } far
                && grid.At(x + awayX * (reach - 1), z + awayZ * (reach - 1)) is { } near)
                falls.Add(far - near);
        return falls.Count == 0 ? null : falls.Average();
    }

    private static void FlatFaces(Grid grid, Action<int, int, int> mark)
    {
        var level = new HashSet<(int X, int Z)>();
        for (var z = 0; z < grid.Depth; z++)
            for (var x = 0; x < grid.Width; x++)
                if (grid.At(x, z) is { } here && Orthogonal(grid, x, z) is { } around && around.All(next => next == here)
                    && Diagonal(grid, x, z).All(next => next == here))
                    level.Add((x, z));
        var flatOf = new Dictionary<(int X, int Z), int>();
        var flats = Columns.Of(level.Select(cell => (Column)cell)).Components().Where(piece => piece.Count >= FlatLeast).ToList();
        for (var index = 0; index < flats.Count; index++)
            foreach (var cell in flats[index]) flatOf[cell] = index;
        foreach (var ((x, z), flat) in flatOf)
        {
            var top = grid.At(x, z)!.Value;
            var rise = 0;
            foreach (var (stepX, stepZ) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                if (flatOf.TryGetValue((x + stepX, z + stepZ), out var beside) && beside == flat) continue;
                if (grid.At(x + stepX * FaceReach, z + stepZ * FaceReach) is { } outside && Math.Abs(outside - top) >= FaceRise)
                    rise = Math.Max(rise, Math.Abs(outside - top));
            }
            if (rise > 0) mark(x, z, rise);
        }
    }

    /// <summary>The surface as a dense grid over its bounds, a column that is not ground left empty.</summary>
    private sealed class Grid
    {
        public required int MinX { get; init; }
        public required int MinZ { get; init; }
        public required int Width { get; init; }
        public required int Depth { get; init; }
        public required int?[] Tops { get; init; }

        /// <summary>Whether the surface holds a column at each cell, ground or not.</summary>
        public required bool[] Held { get; init; }

        public int? At(int x, int z) => x < 0 || z < 0 || x >= Width || z >= Depth ? null : Tops[z * Width + x];

        public bool Holds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth && Held[z * Width + x];

        public static Grid Of(IReadOnlyDictionary<(int X, int Z), int> surface, Func<int, int, bool>? isGround)
        {
            var bounds = ColumnRect.Around(surface.Keys);
            int minX = bounds.MinX, minZ = bounds.MinZ, width = bounds.Width, depth = bounds.Depth;
            var tops = new int?[width * depth];
            var held = new bool[width * depth];
            foreach (var ((x, z), top) in surface)
            {
                held[(z - minZ) * width + (x - minX)] = true;
                if (isGround is null || isGround(x, z)) tops[(z - minZ) * width + (x - minX)] = top;
            }
            return new Grid { MinX = minX, MinZ = minZ, Width = width, Depth = depth, Tops = tops, Held = held };
        }
    }
}
