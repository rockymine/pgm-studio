using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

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

    private static readonly Column[] Window = [.. new Column(0, 0).Within(Width / 2).Cells()];

    /// <summary>The columns that contour smoothing moves, each with its smoothed top.</summary>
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
        var result = new Dictionary<Column, int>(tops.Count);
        foreach (var (cell, top) in tops)
        {
            var value = top;
            foreach (var step in Window)
                if (tops.TryGetValue(cell.Shifted(step.X, step.Z), out var next)) value = pick(value, next);
            result[cell] = value;
        }
        return result;
    }
}
