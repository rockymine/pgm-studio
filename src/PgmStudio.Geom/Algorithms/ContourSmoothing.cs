namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Contours smoothed: every height line of a ground is cleared of the arms too narrow to stand on, all heights at
/// once. Read as a stack of slices, the ground at or above each height is shrunk by one block every way and grown
/// back, which takes any raised arm under <see cref="Width"/> blocks wide off that slice and leaves wider ground as
/// it was; the ground at or below each height is then grown and shrunk back, which fills any sunk arm as narrow.
/// Because every slice is smoothed by the same square, each still sits inside the one under it, so the result is
/// a ground again: grayscale opening, then closing, over a 3×3 square.
/// </summary>
public static class ContourSmoothing
{
    /// <summary>The narrowest arm a slice keeps, in blocks: one under it is smoothed away.</summary>
    public const int Width = 3;

    /// <summary>The columns that contour smoothing moves, each with its smoothed top.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be moved.</param>
    public static Dictionary<Column, int> Smooth(
        IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        var closed = Shrink(Grow(Grow(Shrink(tops))));
        var moved = new Dictionary<Column, int>();
        foreach (var (cell, top) in closed)
            if (top != tops[cell] && movable(cell)) moved[cell] = top;
        return moved;
    }

    private static Dictionary<Column, int> Shrink(IReadOnlyDictionary<Column, int> tops) => Each(tops, Math.Min);

    private static Dictionary<Column, int> Grow(IReadOnlyDictionary<Column, int> tops) => Each(tops, Math.Max);

    private static Dictionary<Column, int> Each(IReadOnlyDictionary<Column, int> tops, Func<int, int, int> pick)
    {
        var reach = Width / 2;
        var result = new Dictionary<Column, int>(tops.Count);
        foreach (var ((x, z), top) in tops)
        {
            var value = top;
            for (var dx = -reach; dx <= reach; dx++)
                for (var dz = -reach; dz <= reach; dz++)
                    if (tops.TryGetValue((x + dx, z + dz), out var next)) value = pick(value, next);
            result[(x, z)] = value;
        }
        return result;
    }
}
