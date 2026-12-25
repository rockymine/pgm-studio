using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>A corner where two straight edges of a height line meet square.</summary>
/// <param name="Level">The height whose line turns there.</param>
/// <param name="Inside">Whether the corner points out of the ground at that height.</param>
/// <param name="Cells">The corner column and the first column along each edge.</param>
public sealed record RightAngle(int Level, bool Inside, IReadOnlyList<Column> Cells);

/// <summary>The right angles of a ground's height lines.</summary>
public static class RightAngles
{
    /// <summary>The fewest blocks the shorter edge of a corner runs straight.</summary>
    public const int ShortEdge = 3;

    /// <summary>The fewest blocks the longer edge of a corner runs straight.</summary>
    public const int LongEdge = 4;

    private static readonly Side[] AlongX = [Side.East, Side.West];
    private static readonly Side[] AlongZ = [Side.South, Side.North];

    /// <summary>Every right angle in the order of the columns, a column's own height first.</summary>
    /// <param name="tops">The course each column tops at.</param>
    /// <param name="shortEdge">The fewest blocks the shorter edge runs straight.</param>
    /// <param name="longEdge">The fewest blocks the longer edge runs straight.</param>
    public static IEnumerable<RightAngle> InOrder(IReadOnlyDictionary<Column, int> tops, int shortEdge = ShortEdge, int longEdge = LongEdge)
    {
        foreach (var (corner, top) in tops)
            foreach (var level in new[] { top, top + 1 })
            {
                var inside = On(corner, level);
                foreach (var frontX in AlongX)
                    foreach (var frontZ in AlongZ)
                    {
                        var (backX, backZ) = (frontX.Opposite(), frontZ.Opposite());
                        if (!Across(corner.Toward(frontX), level, inside) || !Across(corner.Toward(frontZ), level, inside)) continue;
                        if (On(corner.Toward(backX), level) != inside || On(corner.Toward(backZ), level) != inside) continue;
                        var alongZ = StraightFrom(corner, backZ, frontX, level, inside);
                        var alongX = StraightFrom(corner, backX, frontZ, level, inside);
                        if (Math.Min(alongX, alongZ) < shortEdge || Math.Max(alongX, alongZ) < longEdge) continue;
                        yield return new RightAngle(level, inside, [corner, corner.Toward(backX), corner.Toward(backZ)]);
                    }
            }

        bool On(Column cell, int level) => tops.TryGetValue(cell, out var at) && at >= level;

        bool Across(Column cell, int level, bool inside) => tops.TryGetValue(cell, out var at) && at >= level != inside;

        int StraightFrom(Column cell, Side along, Side side, int level, bool inside)
        {
            var run = 0;
            while (cell.Toward(along, run) is var at && tops.ContainsKey(at) && On(at, level) == inside && Across(at.Toward(side), level, inside)) run++;
            return run;
        }
    }
}
