using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>The edge of a step that keeps one line along an axis.</summary>
/// <param name="Heads">The columns over the edge, side by side at one height.</param>
/// <param name="Down">The side the ground falls to.</param>
public sealed record StraightEdge(IReadOnlyList<Column> Heads, Side Down);

/// <summary>The straight edges of a ground.</summary>
public static class StraightEdges
{
    /// <summary>The fewest blocks an edge runs for to stand out as straight.</summary>
    public const int Long = 8;

    private static readonly Side[] Downhill = [Side.East, Side.West, Side.South, Side.North];

    /// <summary>Every straight edge at its full length, one side after the other, then in the order of the columns.</summary>
    /// <param name="tops">The course each column tops at.</param>
    /// <param name="shortest">The fewest blocks an edge runs for.</param>
    /// <param name="rise">The blocks the ground falls, or null for any.</param>
    public static IEnumerable<StraightEdge> InOrder(IReadOnlyDictionary<Column, int> tops, int shortest = Long, int? rise = null)
    {
        foreach (var down in Downhill)
        {
            var along = down.Turned(Turn.Transpose);
            foreach (var start in tops.Keys)
            {
                if (!IsHead(start, down) || Continues(start, start.Toward(along.Opposite()), down)) continue;
                var heads = new List<Column> { start };
                while (heads[^1].Toward(along) is var next && Continues(start, next, down)) heads.Add(next);
                if (heads.Count >= shortest) yield return new StraightEdge(heads, down);
            }
        }

        bool IsHead(Column cell, Side down) =>
            tops.TryGetValue(cell, out var top) && tops.TryGetValue(cell.Toward(down), out var foot)
            && (rise is { } fall ? top - foot == fall : top > foot);

        bool Continues(Column start, Column cell, Side down) => IsHead(cell, down) && tops[cell] == tops[start];
    }
}
