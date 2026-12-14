namespace PgmStudio.Geom;

/// <summary>
/// How the two ends of one block shape stand against another's on one axis, in blocks. Spans are half-open, as
/// every block shape is: <c>Min</c> the first block, <c>Max</c> one past the last. <see cref="Low"/> is the low
/// end's offset and <see cref="High"/> the high end's, each positive where the inner shape stops inside the outer
/// one (inset), negative where it runs past (overhang) and zero where the two are flush.
/// </summary>
public readonly record struct EdgeAlignment(int Low, int High)
{
    /// <summary>How <paramref name="inner"/>'s ends stand inside <paramref name="outer"/>'s.</summary>
    public static EdgeAlignment Of((int Min, int Max) outer, (int Min, int Max) inner) =>
        new(inner.Min - outer.Min, outer.Max - inner.Max);

    /// <summary>How far <paramref name="inner"/>'s edge on <paramref name="side"/> stands inside
    /// <paramref name="outer"/>'s: positive inset, negative overhang.</summary>
    public static int Of(ColumnRect outer, ColumnRect inner, Side side) => side switch
    {
        Side.North => inner.MinZ - outer.MinZ,
        Side.South => outer.MaxZ - inner.MaxZ,
        Side.West => inner.MinX - outer.MinX,
        _ => outer.MaxX - inner.MaxX,
    };

    /// <summary>How far <paramref name="moved"/>'s ends lie up the axis from <paramref name="reference"/>'s: a
    /// span moved whole by a number of blocks answers that number at both ends.</summary>
    public static EdgeAlignment Shifted((int Min, int Max) reference, (int Min, int Max) moved) =>
        new(moved.Min - reference.Min, moved.Max - reference.Max);

    /// <summary>Whether both ends lie within <paramref name="slack"/> blocks of each other.</summary>
    public bool Within(int slack) => Math.Abs(Low) <= slack && Math.Abs(High) <= slack;
}
