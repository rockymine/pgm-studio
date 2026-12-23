using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Geom;

namespace PgmStudio.Build.Overlay;

/// <summary>How deep snow lies on each column of a map.</summary>
public static class SnowDepths
{
    /// <summary>The eighths of snow each snowed column takes, at most one eighth over each neighbour whose ground is as high.</summary>
    /// <param name="ground">The first air course over each column.</param>
    /// <param name="fallOn">The snow that falls on a column, or null for none.</param>
    public static IReadOnlyDictionary<Column, int> Of(IReadOnlyDictionary<Column, int> ground, Func<Column, SnowFall?> fallOn)
    {
        var smoothed = new SmoothedGround(ground);
        var depths = new Dictionary<Column, int>();
        foreach (var (cell, top) in ground)
        {
            if (fallOn(cell) is not { } fall || !Mask.AllHold(fall.Masks(), new MaskPosition(cell, cell, top - 1))) continue;
            var level = smoothed.Level(cell.X, cell.Z, fall.Reach) ?? top;
            var drift = (int)Math.Round((level - top) * 8, MidpointRounding.AwayFromZero);
            depths[cell] = Math.Clamp(drift + Math.Clamp(fall.Depth, 1, SnowFall.Deepest), 1, SnowFall.Deepest);
        }
        Settle(ground, depths);
        return depths;
    }

    private static void Settle(IReadOnlyDictionary<Column, int> ground, Dictionary<Column, int> depths)
    {
        long Surface(Column cell) => 8L * ground[cell] + depths[cell];
        var queue = new PriorityQueue<Column, long>();
        foreach (var cell in depths.Keys.ToList())
        {
            if (cell.Beside().Any(next => !depths.ContainsKey(next))) depths[cell] = 1;
            queue.Enqueue(cell, Surface(cell));
        }
        while (queue.TryDequeue(out var cell, out var surface))
        {
            if (surface != Surface(cell)) continue;
            foreach (var next in cell.Beside())
            {
                if (!depths.TryGetValue(next, out var depth)) continue;
                var most = Math.Max(surface + 1 - 8L * ground[next], 1);
                if (depth <= most) continue;
                depths[next] = (int)most;
                queue.Enqueue(next, Surface(next));
            }
        }
    }
}
