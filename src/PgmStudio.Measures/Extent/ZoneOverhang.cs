using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>How far each build zone of the board runs past the land it touches.</summary>
public static class ZoneOverhang
{
    /// <summary>The fewest columns of a row that counts, so the tip of a slanted zone does not.</summary>
    public const int RowLeast = 4;

    /// <summary>Each zone, its rows past the last one touching land and the most past one end, or null.</summary>
    public static IReadOnlyList<(Columns Zone, Columns Past, int Blocks)>? Of(Space space)
    {
        if (RegionCount.Of(space, BoardRegions.Island) is not { } islands) return null;
        var land = islands.Aggregate(Columns.Empty, (all, island) => all.Union(island.Columns));
        return [.. Columns.Of(space.Zones.Zone.Select(cell => (Column)cell)).Components().Select(zone => Past(zone, land))];
    }

    private static (Columns, Columns, int) Past(Columns zone, Columns land)
    {
        var (alongX, alongZ) = (Contacts(zone, land, Side.West, Side.East), Contacts(zone, land, Side.North, Side.South));
        int Row(Column column) => alongZ > alongX ? column.X : column.Z;
        var touching = zone.Where(column => land.Contains(column) || column.Beside().Any(land.Contains)).Select(Row).ToHashSet();
        var past = Columns.Of(zone.Where(column => touching.Count == 0 || Row(column) < touching.Min() || Row(column) > touching.Max())
            .GroupBy(Row).Where(row => row.Count() >= RowLeast).SelectMany(row => row));
        return (zone, past, touching.Count == 0 ? past.Select(Row).Distinct().Count()
            : new[] { past.Where(column => Row(column) < touching.Min()), past.Where(column => Row(column) > touching.Max()) }.Max(side => side.Select(Row).Distinct().Count()));
    }

    private static int Contacts(Columns zone, Columns land, Side one, Side other) =>
        BlockEdge.Leaving(zone, column => !land.Contains(column)).Count(edge => edge.Side == one || edge.Side == other);
}
