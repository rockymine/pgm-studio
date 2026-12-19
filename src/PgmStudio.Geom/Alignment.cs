namespace PgmStudio.Geom;

/// <summary>How one run's ends stand inside another's: positive inset, negative overhang, zero flush, low end then high.</summary>
public readonly record struct Alignment(int Low, int High)
{
    /// <summary>How <paramref name="inner"/>'s ends stand inside <paramref name="outer"/>'s.</summary>
    public static Alignment Of(Span outer, Span inner) => new(inner.Min - outer.Min, outer.Max - inner.Max);

    /// <summary>How far <paramref name="inner"/>'s edge on <paramref name="side"/> stands inside
    /// <paramref name="outer"/>'s: positive inset, negative overhang.</summary>
    public static int Of(ColumnRect outer, ColumnRect inner, Side side)
    {
        var ends = Of(outer.Across(side), inner.Across(side));
        return side.Positive() ? ends.High : ends.Low;
    }

    /// <summary>How far <paramref name="moved"/>'s ends lie up the axis from <paramref name="reference"/>'s.</summary>
    public static Alignment Shifted(Span reference, Span moved) => new(moved.Min - reference.Min, moved.Max - reference.Max);

    /// <summary>Whether both ends lie within <paramref name="slack"/> blocks of flush.</summary>
    public bool Within(int slack) => Math.Abs(Low) <= slack && Math.Abs(High) <= slack;

    /// <summary>The inner middle's offset up the axis in half blocks: zero centred, odd where none centres it.</summary>
    public int OffCentre => Low - High;
}
