namespace PgmStudio.Geom;

/// <summary>A half-open run of whole blocks on one axis: <see cref="Min"/> the first block, <see cref="Max"/> one past the last.</summary>
public readonly record struct Span(int Min, int Max)
{
    /// <summary>The run from <paramref name="first"/> to <paramref name="last"/>, both blocks inside it.</summary>
    public static Span FromLast(int first, int last) => new(first, last + 1);

    /// <summary>The blocks a drawn outline holds between two lines, a centre on the higher line left out.</summary>
    public static Span Between(double line, double other) => new((int)Math.Ceiling(Math.Min(line, other) - 0.5), (int)Math.Ceiling(Math.Max(line, other) - 0.5));

    /// <summary>The blocks it holds, none where it is empty.</summary>
    public int Length => Math.Max(0, Max - Min);

    /// <summary>Whether it holds no block.</summary>
    public bool IsEmpty => Max <= Min;

    /// <summary>The last block it holds.</summary>
    public int Last => Max - 1;

    /// <summary>Whether block <paramref name="at"/> lies in it.</summary>
    public bool Contains(int at) => Min <= at && at < Max;

    /// <summary>The blocks the two runs share, negative by the gap between them where they share none.</summary>
    public int Shared(Span other) => Math.Min(Max, other.Max) - Math.Max(Min, other.Min);

    /// <summary>How many blocks <paramref name="at"/> lies past the first.</summary>
    public int Offset(int at) => at - Min;

    /// <summary>Every block it holds that is a multiple of <paramref name="step"/>, lowest first.</summary>
    public IEnumerable<int> Multiples(int step)
    {
        for (var at = (int)Math.Ceiling(Min / (double)step) * step; at < Max; at += step) yield return at;
    }

    /// <summary>The span moved by <paramref name="by"/>.</summary>
    public Span Shifted(int by) => new(Min + by, Max + by);

    /// <summary>The start nearest <paramref name="from"/> at which a stretch of <paramref name="length"/> lies inside; a longer one ends where the span ends.</summary>
    public int Nearest(int from, int length) => Math.Min(Math.Max(from, Min), Max - length);

    /// <summary>The unbroken runs a set of blocks stands in, lowest first.</summary>
    public static IReadOnlyList<Span> Runs(IEnumerable<int> blocks) => Merged(blocks.Select(block => new Span(block, block + 1)));

    /// <summary>The runs from the lowest up, those that abut or share a block as one.</summary>
    public static IReadOnlyList<Span> Merged(IEnumerable<Span> runs)
    {
        var merged = new List<Span>();
        foreach (var run in runs.OrderBy(run => run.Min))
            if (merged.Count > 0 && run.Min <= merged[^1].Max) merged[^1] = merged[^1].Around(run);
            else merged.Add(run);
        return merged;
    }

    /// <summary>The shortest run holding both.</summary>
    public Span Around(Span other) => new(Math.Min(Min, other.Min), Math.Max(Max, other.Max));
}
