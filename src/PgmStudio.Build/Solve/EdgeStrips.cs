using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>A riser two columns wide across the board's edge: the outermost column and the one inside it stand level under it and over it.</summary>
/// <param name="First">The outermost column of the upper step's first row.</param>
/// <param name="Inward">The side the board lies on.</param>
/// <param name="Along">The side the edge climbs to.</param>
/// <param name="Rows">The rows the upper step runs for along the edge.</param>
public readonly record struct EdgeStrip(Column First, Side Inward, Side Along, int Rows)
{
    /// <summary>The outermost column of a row of the upper step, the first being 0.</summary>
    public Column Outer(int row) => First.Toward(Along, row);

    /// <summary>The column inside it.</summary>
    public Column Inner(int row) => Outer(row).Toward(Inward);
}

/// <summary>The staircases along a board's edge, whose risers run straight across the two outermost columns.</summary>
public static class EdgeStrips
{
    private static readonly Side[] Outward = [Side.East, Side.West, Side.South, Side.North];

    /// <summary>Every such riser but one of a single block under a step of one row, which is a slope.</summary>
    /// <param name="tops">The course each column tops at; the board ends with it.</param>
    public static IEnumerable<EdgeStrip> Of(IReadOnlyDictionary<Column, int> tops)
    {
        foreach (var outward in Outward)
        {
            var along = outward.Turned(Turn.Transpose);
            foreach (var step in new[] { along, along.Opposite() })
                foreach (var below in tops.Keys)
                {
                    if (LevelPair(below, outward) is not { } low) continue;
                    var above = below.Toward(step);
                    if (LevelPair(above, outward) is not { } high || high <= low) continue;
                    var rows = 1;
                    while (LevelPair(above.Toward(step, rows), outward) == high) rows++;
                    if (rows > 1 || high - low > 1) yield return new EdgeStrip(above, outward.Opposite(), step, rows);
                }
        }

        int? LevelPair(Column cell, Side outward) =>
            tops.TryGetValue(cell, out var top) && !tops.ContainsKey(cell.Toward(outward))
            && tops.TryGetValue(cell.Toward(outward.Opposite()), out var inner) && inner == top ? top : null;
    }
}
