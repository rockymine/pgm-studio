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
        var frame = ColumnRect.Around(list.Select(column => (column.X, column.Z)));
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

    /// <summary>The <paramref name="image"/>-th image of the set under a map's symmetry <paramref name="mode"/>
    /// about the centre <paramref name="centreX"/>, <paramref name="centreZ"/>, each column taken through
    /// <see cref="Symmetry.Cell"/>.</summary>
    public Columns Image(string? mode, double centreX, double centreZ, int image) =>
        Of(this.Select(column => (Column)Symmetry.Cell(column.X, column.Z, mode, centreX, centreZ, image)));

    /// <summary>The image of the set under one symmetry <paramref name="axis"/>, each column taken through
    /// <see cref="Symmetry.ApplyCell"/>.</summary>
    public Columns ImageUnder(string axis, double centreX, double centreZ) =>
        Of(this.Select(column => (Column)Symmetry.ApplyCell(column.X, column.Z, axis, centreX, centreZ)));

    /// <summary>The set's connected parts, a part growing across <paramref name="neighbours"/> steps to held
    /// columns, and only across those <paramref name="joins"/> allows where it is given (equal height, a step a
    /// walker takes). Parts come in the order of their first column.</summary>
    public IReadOnlyList<Columns> Components(Neighbours neighbours = Neighbours.Four, Func<Column, Column, bool>? joins = null)
    {
        var parts = new List<Columns>();
        var seen = new ulong[_bits.Length];
        foreach (var start in this)
        {
            if (Get(seen, Index(_frame, start.X, start.Z))) continue;
            parts.Add(Of(Flood([start], seen, neighbours, joins)));
        }
        return parts;
    }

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

    /// <summary>The held columns a path of <paramref name="neighbours"/> steps through the set joins to one of
    /// <paramref name="seeds"/>; a seed the set does not hold starts nothing.</summary>
    public Columns Reached(IEnumerable<Column> seeds, Neighbours neighbours = Neighbours.Four) =>
        Of(Flood(seeds.Where(Contains), new ulong[_bits.Length], neighbours, joins: null));

    private List<Column> Flood(IEnumerable<Column> seeds, ulong[] seen, Neighbours neighbours, Func<Column, Column, bool>? joins)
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
            foreach (var next in column.Beside(neighbours))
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

    /// <summary>How many edge steps each held column lies in from the set's rim, the rim answering 0. A column is
    /// on the rim when one of its <paramref name="rim"/> neighbours is not held, or lies outside
    /// <paramref name="within"/> where that is given; the count then runs inward across edge steps through held
    /// columns. Where <paramref name="most"/> is given the count stops there, and a column further in is
    /// left out.</summary>
    public Dictionary<(int X, int Z), int> StepsIn(Neighbours rim = Neighbours.Four, ColumnRect? within = null, int? most = null)
    {
        var steps = new Dictionary<(int X, int Z), int>(Count);
        var frontier = new Queue<Column>();
        foreach (var column in this)
            if (column.Beside(rim).Any(next => !Contains(next) || (within is { } frame && !frame.Contains(next))))
            {
                steps[(column.X, column.Z)] = 0;
                frontier.Enqueue(column);
            }
        while (frontier.TryDequeue(out var column))
        {
            var next = steps[(column.X, column.Z)] + 1;
            if (next > most) continue;
            foreach (var beside in column.Beside())
                if (Contains(beside) && steps.TryAdd((beside.X, beside.Z), next)) frontier.Enqueue(beside);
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

    /// <summary>The set shrunk by <paramref name="steps"/> steps: a column stays while every
    /// <paramref name="neighbours"/> step from it is held.</summary>
    public Columns Shrunk(int steps, Neighbours neighbours = Neighbours.Four)
    {
        var shrunk = this;
        for (var step = 0; step < steps && !shrunk.IsEmpty; step++)
        {
            var current = shrunk;
            shrunk = Where(current._frame,
                column => current.Contains(column) && column.Beside(neighbours).All(current.Contains));
        }
        return shrunk;
    }

    /// <summary>The lanes of the set: straight strips that keep one width, between <paramref name="minWidth"/>
    /// and <paramref name="maxWidth"/>, along their whole length, at least twice as long as wide, and joined to
    /// other held columns. A strip runs while every cross-section along it is the same unbroken run, so it ends
    /// where the set widens, narrows or shifts, and where land meets its side. A strip that is a part of the set
    /// on its own is an island, not a lane. Longest first.</summary>
    public IReadOnlyList<ColumnRect> Lanes(int minWidth, int maxWidth)
    {
        if (IsEmpty) return [];
        var strips = new List<ColumnRect>();
        Strips(alongX: true, minWidth, maxWidth, strips);
        Strips(alongX: false, minWidth, maxWidth, strips);
        var parts = Components();
        return [.. strips
            .Where(strip => parts.First(part => part.Contains(strip.MinX, strip.MinZ)).Count > strip.Width * strip.Depth)
            .OrderByDescending(strip => Math.Max(strip.Width, strip.Depth)).ThenBy(strip => strip.MinZ).ThenBy(strip => strip.MinX)];
    }

    // Every strip along one axis: the cross-section runs at each line, each run carried forward while the next
    // line holds the identical run, closed where it does not.
    private void Strips(bool alongX, int minWidth, int maxWidth, List<ColumnRect> strips)
    {
        int lineMin = alongX ? _frame.MinX : _frame.MinZ, lineMax = alongX ? _frame.MaxX : _frame.MaxZ;
        int crossMin = alongX ? _frame.MinZ : _frame.MinX, crossMax = alongX ? _frame.MaxZ : _frame.MaxX;
        var open = new Dictionary<(int From, int To), int>();
        for (var line = lineMin; line <= lineMax; line++)
        {
            var runs = new HashSet<(int From, int To)>();
            if (line < lineMax)
                for (var cross = crossMin; cross < crossMax; cross++)
                {
                    if (!Held(line, cross)) continue;
                    var from = cross;
                    while (cross < crossMax && Held(line, cross)) cross++;
                    runs.Add((from, cross));
                }
            foreach (var (run, start) in open.Where(entry => !runs.Contains(entry.Key)).ToList())
            {
                open.Remove(run);
                int width = run.To - run.From, length = line - start;
                if (width < minWidth || width > maxWidth || length < 2 * width) continue;
                strips.Add(alongX ? new ColumnRect(start, run.From, line, run.To) : new ColumnRect(run.From, start, run.To, line));
            }
            foreach (var run in runs) open.TryAdd(run, line);
        }

        bool Held(int line, int cross) => alongX ? Contains(line, cross) : Contains(cross, line);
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

    /// <summary>How wide the set is across <paramref name="column"/>: the shorter of the unbroken runs of held
    /// columns through it along x and along z, the column itself counted, so a one-column corridor is 1 wide.</summary>
    public int WidthAt(Column column)
    {
        int Run(int stepX, int stepZ)
        {
            var run = 1;
            for (var next = column.Shifted(-stepX, -stepZ); Contains(next); next = next.Shifted(-stepX, -stepZ)) run++;
            for (var next = column.Shifted(stepX, stepZ); Contains(next); next = next.Shifted(stepX, stepZ)) run++;
            return run;
        }
        return Math.Min(Run(1, 0), Run(0, 1));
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

    private static int Index(ColumnRect frame, int x, int z) => (z - frame.MinZ) * frame.Width + (x - frame.MinX);

    private static bool Get(ulong[] bits, int index) => (bits[index >> 6] & (1UL << (index & 63))) != 0;

    private static void Set(ulong[] bits, int index) => bits[index >> 6] |= 1UL << (index & 63);

    /// <summary>The set held by <paramref name="bits"/> over <paramref name="frame"/>, re-framed to the
    /// smallest rectangle round its columns so that two equal sets carry equal frames.</summary>
    private static IEnumerable<(int X, int Z)> Set(ColumnRect frame, ulong[] bits)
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
