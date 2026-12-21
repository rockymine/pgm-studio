namespace PgmStudio.Migrations.Migrations.M0110;

/// <summary>Where a board's capture points stand, given their number and one team's spawn.</summary>
public static class ControlPointLayout
{
    /// <summary>A side point's share of the distance from centre to spawn on a board of two teams.</summary>
    public const double SideShare = 0.66;

    /// <summary>A side point's share of the distance from centre to spawn on a board of four teams or more.</summary>
    public const double WideSideShare = 0.90;

    /// <summary>Whether an orbit builds the count from a centre alone, a ring, or both.</summary>
    public static bool Fans(int count, int order) =>
        order >= 2 && count >= 1 && (count == 1 || count == order || count == order + 1);

    /// <summary>The points the orbit turns into the whole set, about the origin; empty where the count does not fan.</summary>
    public static IReadOnlyList<(double X, double Z)> Primaries(int count, int order, double spawnX, double spawnZ)
    {
        if (!Fans(count, order)) return [];

        var anchors = new List<(double X, double Z)>();
        if (count % order == 1 || count == 1) anchors.Add((0, 0));
        if (count == 1) return anchors;

        var reach = Math.Sqrt(spawnX * spawnX + spawnZ * spawnZ);
        if (reach <= 0) return anchors;

        var bearing = Math.Atan2(spawnZ, spawnX) + Math.PI / order;
        var reachOut = reach * (order >= 4 ? WideSideShare : SideShare);
        anchors.Add((Math.Round(reachOut * Math.Cos(bearing)), Math.Round(reachOut * Math.Sin(bearing))));
        return anchors;
    }
}
