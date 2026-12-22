namespace PgmStudio.Build.Dressing;

/// <summary>Whether a building cuts a road in two or stands at its end: a crossing leaves more runs of paving than before.</summary>
public static class RouteCrossing
{
    /// <summary>Whether <paramref name="footprint"/> breaks <paramref name="paving"/> into more runs than it
    /// already had. False where the two do not touch at all.</summary>
    public static bool Crosses(IReadOnlyCollection<(int X, int Z)> paving,
                               IReadOnlySet<(int X, int Z)> footprint)
    {
        var road = paving.ToHashSet();
        if (!road.Overlaps(footprint)) return false;

        var rest = road.Where(cell => !footprint.Contains(cell)).ToHashSet();
        if (rest.Count == 0) return false;              // the building took the whole road: an end, not a crossing
        return Runs(rest) > Runs(road);
    }

    private static int Runs(HashSet<(int X, int Z)> cells)
    {
        var gap = Math.Max(1, DressingLimits.RouteRunGap);
        var seen = new HashSet<(int X, int Z)>();
        var runs = 0;
        var frontier = new Queue<(int X, int Z)>();
        foreach (var start in cells)
        {
            if (!seen.Add(start)) continue;
            runs++;
            frontier.Enqueue(start);
            while (frontier.Count > 0)
            {
                var (x, z) = frontier.Dequeue();
                for (var dz = -gap; dz <= gap; dz++)
                for (var dx = -gap; dx <= gap; dx++)
                {
                    var side = (x + dx, z + dz);
                    if (cells.Contains(side) && seen.Add(side)) frontier.Enqueue(side);
                }
            }
        }
        return runs;
    }
}
