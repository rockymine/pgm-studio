using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>A strip of void between a coast and a build zone that nobody may build in.</summary>
/// <param name="Patch">Its columns.</param>
/// <param name="Width">Its widest run across, in blocks.</param>
public sealed record ZoneGap(Columns Patch, int Width)
{
    /// <summary>How far out from a coast a zone still counts as meant to reach it, in columns.</summary>
    public const int Reach = 10;

    private const int BayRectangleSide = 5;

    private const double BayRectangleFill = 0.9;

    private const int BaySide = 8;

    /// <summary>Every gap between a coast of <paramref name="land"/> and <paramref name="zone"/>, largest first.</summary>
    public static IReadOnlyList<ZoneGap> Of(Columns land, Columns zone)
    {
        var runs = Runs(land, zone).ToLookup(run => run.At);
        if (runs.Count == 0) return [];
        var bays = land.Union(zone).Holes().Where(hole => IsBay(hole.Bounds, hole.Count)).ToList();
        return
        [
            .. Columns.Of(runs.Select(crossed => crossed.Key)).Components().Where(patch => !bays.Any(patch.Overlaps))
                .OrderByDescending(patch => patch.Count)
                .Select(patch => new ZoneGap(patch, patch.Max(column => runs[column].Min(run => Math.Min(run.Length, patch.RunAlong(column, run.Toward)))))),
        ];
    }

    private static IEnumerable<(Column At, Side Toward, int Length)> Runs(Columns land, Columns zone) =>
        from coast in land
        from side in Sides.All
        let steps = Enumerable.Range(1, Reach).TakeWhile(step => !land.Contains(coast.Toward(side, step))).FirstOrDefault(step => zone.Contains(coast.Toward(side, step)))
        from step in Enumerable.Range(1, Math.Max(0, steps - 1))
        select (coast.Toward(side, step), side, steps - 1);

    private static bool IsBay(ColumnRect box, int held) =>
        box.ShortSide >= BaySide || (box.ShortSide >= BayRectangleSide && (double)held / box.Area >= BayRectangleFill);
}
