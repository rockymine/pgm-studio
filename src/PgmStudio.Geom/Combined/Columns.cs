using System.Collections;
using System.Numerics;

namespace PgmStudio.Geom;

/// <summary>
/// A set of block columns, and every question a footprint answers about itself: its parts, its holes, its rim,
/// how far a column lies from it, what it becomes grown, shrunk, shifted or taken through a symmetry. It is
/// immutable; every operation answers a new set.
///
/// <para>The columns are a bit mask over <see cref="Bounds"/>, so a test is an index and a whole-set operation
/// is a pass over words. Enumeration runs row by row, z outer and x inner, so anything derived from the order
/// (component ids, a first column) is the same however the set was built.</para>
/// </summary>
public sealed class Columns : IReadOnlyCollection<Column>, IEquatable<Columns>
{
    private readonly ColumnRect _frame;
    private readonly ulong[] _bits;

    /// <summary>The set with no column.</summary>
    public static readonly Columns Empty = new(new ColumnRect(0, 0, 0, 0), [], 0);

    private Columns(ColumnRect frame, ulong[] bits, int count)
    {
        _frame = frame;
        _bits = bits;
        Count = count;
    }

    /// <summary>How many columns the set holds.</summary>
    public int Count { get; }

    /// <summary>Whether it holds no column.</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>The smallest rectangle holding every column; an empty rectangle at the origin when the set is
    /// empty.</summary>
    public ColumnRect Bounds => _frame;

    /// <summary>The set of <paramref name="columns"/>; a column named twice is held once.</summary>
    public static Columns Of(IEnumerable<Column> columns)
    {
        var list = columns as IReadOnlyCollection<Column> ?? columns.ToList();
        if (list.Count == 0) return Empty;
        var frame = ColumnRect.Around(list);
        var bits = new ulong[Words(frame)];
        foreach (var column in list) Set(bits, Index(frame, column.X, column.Z));
        return Trimmed(frame, bits);
    }

    /// <summary>Every column of <paramref name="rect"/>.</summary>
    public static Columns Of(ColumnRect rect) => Where(rect, _ => true);

    /// <summary>Every column of any of <paramref name="rects"/>.</summary>
    public static Columns Of(IReadOnlyCollection<ColumnRect> rects)
    {
        var filled = rects.Where(rect => !rect.IsEmpty).ToList();
        if (filled.Count == 0) return Empty;
        var frame = filled.Aggregate((all, rect) => all.Around(rect));
        var bits = new ulong[Words(frame)];
        foreach (var rect in filled)
            for (var z = rect.MinZ; z < rect.MaxZ; z++)
                for (var x = rect.MinX; x < rect.MaxX; x++)
                    Set(bits, Index(frame, x, z));
        return Trimmed(frame, bits);
    }

    /// <summary>The columns of <paramref name="frame"/> for which <paramref name="holds"/> answers true.</summary>
    public static Columns Where(ColumnRect frame, Func<Column, bool> holds)
    {
        if (frame.Width <= 0 || frame.Depth <= 0) return Empty;
        var bits = new ulong[Words(frame)];
        for (var z = frame.MinZ; z < frame.MaxZ; z++)
            for (var x = frame.MinX; x < frame.MaxX; x++)
                if (holds(new Column(x, z))) Set(bits, Index(frame, x, z));
        return Trimmed(frame, bits);
    }

    /// <summary>Whether the set holds the column.</summary>
    public bool Contains(Column column) => Contains(column.X, column.Z);

    /// <summary>Whether the set holds the column at <paramref name="x"/>, <paramref name="z"/>.</summary>
    public bool Contains(int x, int z) => _frame.Contains(x, z) && Get(_bits, Index(_frame, x, z));

    /// <summary>The columns either set holds.</summary>
    public Columns Union(Columns other)
    {
        if (IsEmpty) return other;
        if (other.IsEmpty) return this;
        var frame = _frame.Around(other._frame);
        return Where(frame, column => Contains(column) || other.Contains(column));
    }

    /// <summary>The columns both sets hold.</summary>
    public Columns Intersect(Columns other)
    {
        var frame = _frame.Intersect(other._frame);
        return frame is { } shared ? Where(shared, column => Contains(column) && other.Contains(column)) : Empty;
    }

    /// <summary>The columns this set holds and <paramref name="other"/> does not.</summary>
    public Columns Except(Columns other) =>
        other.IsEmpty ? this : Where(_frame, column => Contains(column) && !other.Contains(column));

    /// <summary>Whether the two sets share at least one column.</summary>
    public bool Overlaps(Columns other) => !Intersect(other).IsEmpty;

    /// <summary>Every column moved by <paramref name="dx"/> and <paramref name="dz"/>.</summary>
    public Columns Shifted(int dx, int dz) =>
        IsEmpty ? this : new Columns(_frame.Shifted(dx, dz), _bits, Count);

    /// <summary>Every column moved <paramref name="steps"/> blocks toward <paramref name="side"/>.</summary>
    public Columns Shifted(Side side, int steps)
    {
        var by = new Column(0, 0).Toward(side, steps);
        return Shifted(by.X, by.Z);
    }

    /// <summary>The area the set and its image both cover, as a share of what either covers, 0 when empty.</summary>
    /// <param name="turn">The turn that gives the image.</param>
    /// <param name="cx">The centre's x, on whole or half blocks.</param>
    /// <param name="cz">The centre's z, on whole or half blocks.</param>
    public double SharedWith(Turn turn, double cx, double cz)
    {
        if (IsEmpty) return 0;
        ReadOnlySpan<double> halves = [0.25, 0.75];
        var shared = 0;
        foreach (var (x, z) in this)
            foreach (var alongX in halves)
                foreach (var alongZ in halves)
                {
                    var (imageX, imageZ) = turn.About(x + alongX, z + alongZ, cx, cz);
                    if (Contains(Column.Holding(imageX, imageZ))) shared++;
                }
        return (double)shared / (2 * 4 * Count - shared);
    }

    /// <summary>The set's connected parts by <paramref name="neighbours"/> steps that <paramref name="joins"/> allows, by first column.</summary>
    public IReadOnlyList<Columns> Components(Neighbours neighbours = Neighbours.Four, Func<Column, Column, bool>? joins = null) =>
        Components(column => column.Beside(neighbours), joins);

    /// <summary>The set's parts, each growing over gaps to held columns at most <paramref name="steps"/> steps away, diagonals allowed.</summary>
    public IReadOnlyList<Columns> Components(int steps) => Components(column => column.Within(steps).CellsAlongZ(), null);

    private List<Columns> Components(Func<Column, IEnumerable<Column>> near, Func<Column, Column, bool>? joins)
    {
        var parts = new List<Columns>();
        var seen = new ulong[_bits.Length];
        foreach (var start in this)
        {
            if (Get(seen, Index(_frame, start.X, start.Z))) continue;
            parts.Add(Of(Flood([start], seen, near, joins)));
        }
        return parts;
    }

    /// <summary>The indices of the sets that touch one through another, a group each, the groups by their first.</summary>
    public static IReadOnlyList<IReadOnlyList<int>> Groups(IReadOnlyList<Columns> sets, Neighbours neighbours = Neighbours.Four) =>
        Grouping.Of(sets.Count, sets.Index().SelectMany(first => sets.Index().Skip(first.Index + 1)
            .Where(second => first.Item.Grown(1, neighbours).Overlaps(second.Item)).Select(second => (first.Index, second.Index))));

    /// <summary>The set's connected parts of at least <paramref name="floor"/> columns, largest first and then by middle, and how many were smaller.</summary>
    public (IReadOnlyList<Columns> Named, int Unnamed) Stretches(int floor)
    {
        var parts = Components();
        var named = parts.Where(part => part.Count >= floor).OrderByDescending(part => part.Count)
            .ThenBy(part => part.Middle.X).ThenBy(part => part.Middle.Z).ToList();
        return (named, parts.Count - named.Count);
    }

    /// <summary>The column holding the mean of the held columns' centres, itself held or not.</summary>
    public Column Middle => Column.Holding(this.Average(column => column.X + 0.5), this.Average(column => column.Z + 0.5));

    /// <summary>The held columns that steps allowed by <paramref name="joins"/> join to one of <paramref name="seeds"/>.</summary>
    public Columns Reached(IEnumerable<Column> seeds, Neighbours neighbours = Neighbours.Four, Func<Column, Column, bool>? joins = null) =>
        Of(Flood(seeds.Where(Contains), new ulong[_bits.Length], column => column.Beside(neighbours), joins));

    /// <summary>The shortest walk through this set that joins two places and cuts no corner, or empty.</summary>
    public IReadOnlyList<Column> ShortestWay(Columns from, Columns to)
    {
        var length = new Dictionary<Column, double>();
        var before = new Dictionary<Column, Column>();
        var frontier = new PriorityQueue<Column, double>();
        foreach (var start in from.Intersect(this)) { length[start] = 0; frontier.Enqueue(start, 0); }
        while (frontier.TryDequeue(out var column, out var walked))
        {
            if (walked > length[column]) continue;
            if (to.Contains(column))
            {
                var way = new List<Column> { column };
                while (before.TryGetValue(way[^1], out var last)) way.Add(last);
                way.Reverse();
                return way;
            }
            foreach (var next in column.Beside(Neighbours.Eight))
            {
                if (!Contains(next) || !Contains(next.X, column.Z) || !Contains(column.X, next.Z)) continue;
                var reached = walked + column.DistanceTo(next);
                if (length.TryGetValue(next, out var held) && held <= reached) continue;
                (length[next], before[next]) = (reached, column);
                frontier.Enqueue(next, reached);
            }
        }
        return [];
    }

    /// <summary>Whether edge steps through the set, clear of <paramref name="without"/>, join <paramref name="from"/> to <paramref name="to"/>.</summary>
    public bool Joins(IEnumerable<Column> from, Columns to, Columns without)
    {
        var seen = new ulong[_bits.Length];
        var frontier = new Stack<Column>();
        foreach (var seed in from) Meet(seed);
        while (frontier.TryPop(out var column))
        {
            if (to.Contains(column)) return true;
            Meet(new Column(column.X + 1, column.Z));
            Meet(new Column(column.X - 1, column.Z));
            Meet(new Column(column.X, column.Z + 1));
            Meet(new Column(column.X, column.Z - 1));
        }
        return false;

        void Meet(Column column)
        {
            if (!Contains(column) || without.Contains(column)) return;
            var index = Index(_frame, column.X, column.Z);
            if (Get(seen, index)) return;
            Set(seen, index);
            frontier.Push(column);
        }
    }

    private List<Column> Flood(IEnumerable<Column> seeds, ulong[] seen, Func<Column, IEnumerable<Column>> near, Func<Column, Column, bool>? joins)
    {
        var part = new List<Column>();
        var frontier = new Stack<Column>();
        foreach (var seed in seeds)
        {
            var index = Index(_frame, seed.X, seed.Z);
            if (Get(seen, index)) continue;
            Set(seen, index);
            frontier.Push(seed);
        }
        while (frontier.Count > 0)
        {
            var column = frontier.Pop();
            part.Add(column);
            foreach (var next in near(column))
            {
                if (!Contains(next)) continue;
                var index = Index(_frame, next.X, next.Z);
                if (Get(seen, index) || (joins is not null && !joins(column, next))) continue;
                Set(seen, index);
                frontier.Push(next);
            }
        }
        return part;
    }

    /// <summary>How many edge steps each held column lies in from the rim, up to <paramref name="most"/>.</summary>
    public Dictionary<Column, int> StepsIn(Neighbours rim = Neighbours.Four, ColumnRect? within = null, int? most = null) =>
        StepsFrom(this.Where(column => column.Beside(rim).Any(next => !Contains(next) || (within is { } frame && !frame.Contains(next)))), most);

    /// <summary>How many edge steps through the set each held column lies from the nearest of <paramref name="seeds"/>.</summary>
    /// <param name="seeds">The columns that answer 0.</param>
    /// <param name="most">The count it stops at, or null.</param>
    public Dictionary<Column, int> StepsFrom(IEnumerable<Column> seeds, int? most = null)
    {
        var steps = new Dictionary<Column, int>(Count);
        var frontier = new Queue<Column>();
        foreach (var seed in seeds)
            if (Contains(seed) && steps.TryAdd(seed, 0)) frontier.Enqueue(seed);
        while (frontier.TryDequeue(out var column))
        {
            var next = steps[column] + 1;
            if (next > most) continue;
            foreach (var beside in column.Beside())
                if (Contains(beside) && steps.TryAdd(beside, next)) frontier.Enqueue(beside);
        }
        return steps;
    }

    /// <summary>The set's holes: every part of the columns it does not hold that no path of
    /// <paramref name="neighbours"/> steps through unheld columns joins to the outside. Holes come in the order of
    /// their first column. Edge steps are the default, so two columns of ground touching at a corner close a
    /// hole.</summary>
    public IReadOnlyList<Columns> Holes(Neighbours neighbours = Neighbours.Four)
    {
        if (IsEmpty) return [];
        var around = _frame.Grown(1);
        var gaps = Where(around, column => !Contains(column));
        return gaps.Components(neighbours)
            .Where(gap => gap.Bounds.MinX > around.MinX && gap.Bounds.MinZ > around.MinZ
                          && gap.Bounds.MaxX < around.MaxX && gap.Bounds.MaxZ < around.MaxZ)
            .ToList();
    }

    /// <summary>The set with every hole filled.</summary>
    public Columns Filled(Neighbours neighbours = Neighbours.Four) =>
        Holes(neighbours).Aggregate(this, (filled, hole) => filled.Union(hole));

    /// <summary>The columns of the set that have a <paramref name="neighbours"/> step to a column outside it:
    /// its rim, round its outside and round every hole.</summary>
    public Columns Rim(Neighbours neighbours = Neighbours.Four) =>
        Where(_frame, column => Contains(column) && column.Beside(neighbours).Any(next => !Contains(next)));

    /// <summary>The set grown by <paramref name="steps"/> steps: a column joins when it is a
    /// <paramref name="neighbours"/> step from a held one. Edge steps grow a diamond, edge and corner steps a
    /// square.</summary>
    public Columns Grown(int steps, Neighbours neighbours = Neighbours.Four)
    {
        var grown = this;
        for (var step = 0; step < steps && !grown.IsEmpty; step++)
        {
            var current = grown;
            grown = Where(current._frame.Grown(1),
                column => current.Contains(column) || column.Beside(neighbours).Any(current.Contains));
        }
        return grown;
    }

    /// <summary>How many times the set's outline bends inward: the count of two by two windows holding exactly
    /// three of its columns. A strip and the same strip drawn wider bend the same number of times, so the count
    /// reads a shape whatever its width.</summary>
    public int Bends()
    {
        var bends = 0;
        for (var x = _frame.MinX; x <= _frame.MaxX; x++)
            for (var z = _frame.MinZ; z <= _frame.MaxZ; z++)
            {
                var held = (Contains(x, z) ? 1 : 0) + (Contains(x - 1, z) ? 1 : 0)
                         + (Contains(x, z - 1) ? 1 : 0) + (Contains(x - 1, z - 1) ? 1 : 0);
                if (held == 3) bends++;
            }
        return bends;
    }

    /// <summary>How many unbroken runs of held columns lie along <paramref name="line"/>, a rectangle one column
    /// wide or one column deep, read from its low end.</summary>
    public int RunsAlong(ColumnRect line)
    {
        if (line.Width != 1 && line.Depth != 1) throw new ArgumentException("a line is one column wide or deep.", nameof(line));
        int runs = 0;
        var inRun = false;
        for (var z = line.MinZ; z < line.MaxZ; z++)
            for (var x = line.MinX; x < line.MaxX; x++)
            {
                if (!Contains(x, z)) { inRun = false; continue; }
                if (!inRun) runs++;
                inRun = true;
            }
        return runs;
    }

    /// <summary>Whether the set doubles back on itself: some row or column of its bounds meets it in two runs or
    /// more. A fold round a bay puts two runs on the lines across that bay and a staircase never does, and the
    /// answer reads the columns alone, so a neighbour that only widens the bounds cannot change it.</summary>
    public bool HasFold()
    {
        for (var z = _frame.MinZ; z < _frame.MaxZ; z++)
            if (RunsAlong(new ColumnRect(_frame.MinX, z, _frame.MaxX, z + 1)) >= 2) return true;
        for (var x = _frame.MinX; x < _frame.MaxX; x++)
            if (RunsAlong(new ColumnRect(x, _frame.MinZ, x + 1, _frame.MaxZ)) >= 2) return true;
        return false;
    }

    /// <summary>How wide the set is across <paramref name="column"/>, the shorter of its runs along x and z.</summary>
    public int WidthAt(Column column) => Math.Min(RunAlong(column, Side.North), RunAlong(column, Side.West));

    /// <summary>How many held columns stand in an unbroken row through a held column, itself counted.</summary>
    /// <param name="column">The held column.</param>
    /// <param name="side">The side whose wall the row runs along.</param>
    public int RunAlong(Column column, Side side)
    {
        var (stepX, stepZ) = side.AlongX() ? (1, 0) : (0, 1);
        var run = 1;
        for (var next = column.Shifted(-stepX, -stepZ); Contains(next); next = next.Shifted(-stepX, -stepZ)) run++;
        for (var next = column.Shifted(stepX, stepZ); Contains(next); next = next.Shifted(stepX, stepZ)) run++;
        return run;
    }

    /// <summary>The columns of the set that a <paramref name="size"/> by <paramref name="size"/> square lying
    /// wholly inside it covers: where the set is at least that wide both ways at once.</summary>
    public Columns Squares(int size)
    {
        if (size <= 0) return this;
        var origins = this.Where(origin =>
        {
            for (var dz = 0; dz < size; dz++)
                for (var dx = 0; dx < size; dx++)
                    if (!Contains(origin.X + dx, origin.Z + dz)) return false;
            return true;
        }).ToList();
        return Of(origins.Select(origin => new ColumnRect(origin.X, origin.Z, origin.X + size, origin.Z + size)).ToList());
    }

    /// <summary>The set and the rings round it, out to <paramref name="count"/> steps: entry <c>k</c> holds the
    /// columns whose fewest <paramref name="neighbours"/> steps to the set number exactly <c>k</c>, so entry 0 is
    /// the set itself. Corner steps are the default, so ring <c>k</c> is the square shell a column <c>k</c>
    /// blocks out in either axis stands on.</summary>
    public IReadOnlyList<Columns> Rings(int count, Neighbours neighbours = Neighbours.Eight)
    {
        var rings = new List<Columns> { this };
        var reached = this;
        for (var step = 1; step <= count && !reached.IsEmpty; step++)
        {
            var grown = reached.Grown(1, neighbours);
            rings.Add(grown.Except(reached));
            reached = grown;
        }
        return rings;
    }

    /// <summary>The straight-line distance from <paramref name="column"/> to the nearest held column, between
    /// centres; 0 for a held column and infinity for an empty set.</summary>
    public double DistanceTo(Column column)
    {
        if (Contains(column)) return 0;
        var nearest = double.PositiveInfinity;
        foreach (var held in Rim(Neighbours.Four)) nearest = Math.Min(nearest, held.DistanceTo(column));
        return nearest;
    }

    public IEnumerator<Column> GetEnumerator()
    {
        for (var z = _frame.MinZ; z < _frame.MaxZ; z++)
            for (var x = _frame.MinX; x < _frame.MaxX; x++)
                if (Get(_bits, Index(_frame, x, z))) yield return new Column(x, z);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether the two sets hold the same columns.</summary>
    public bool Equals(Columns? other) =>
        other is not null && Count == other.Count && _frame == other._frame && _bits.AsSpan().SequenceEqual(other._bits);

    public override bool Equals(object? obj) => Equals(obj as Columns);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_frame);
        foreach (var word in _bits) hash.Add(word);
        return hash.ToHashCode();
    }

    private static int Words(ColumnRect frame) => (frame.Width * frame.Depth + 63) / 64;

    private static int Index(ColumnRect frame, int x, int z) => frame.IndexOf(new Column(x, z));

    private static bool Get(ulong[] bits, int index) => (bits[index >> 6] & (1UL << (index & 63))) != 0;

    private static void Set(ulong[] bits, int index) => bits[index >> 6] |= 1UL << (index & 63);

    private static IEnumerable<Column> Set(ColumnRect frame, ulong[] bits)
    {
        for (var z = frame.MinZ; z < frame.MaxZ; z++)
            for (var x = frame.MinX; x < frame.MaxX; x++)
                if (Get(bits, Index(frame, x, z))) yield return (x, z);
    }

    private static Columns Trimmed(ColumnRect frame, ulong[] bits)
    {
        var count = 0;
        foreach (var word in bits) count += BitOperations.PopCount(word);
        if (count == 0) return Empty;
        var tight = ColumnRect.Around(Set(frame, bits));
        if (tight == frame) return new Columns(frame, bits, count);
        var tightBits = new ulong[Words(tight)];
        for (var z = tight.MinZ; z < tight.MaxZ; z++)
            for (var x = tight.MinX; x < tight.MaxX; x++)
                if (Get(bits, Index(frame, x, z))) Set(tightBits, Index(tight, x, z));
        return new Columns(tight, tightBits, count);
    }
}
