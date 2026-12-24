using PgmStudio.Geom;

namespace PgmStudio.Build.Dressing;

/// <summary>Whether a building cuts a road in two or stands at its end: a crossing leaves more runs of paving than before.</summary>
public static class RouteCrossing
{
    /// <summary>Whether <paramref name="footprint"/> touches <paramref name="paving"/> and breaks it into more runs than it had.</summary>
    public static bool Crosses(IReadOnlyCollection<Column> paving,
                               IReadOnlySet<Column> footprint)
    {
        var road = Columns.Of(paving);
        var taken = Columns.Of(footprint);
        if (!road.Overlaps(taken)) return false;

        var rest = road.Except(taken);
        if (rest.IsEmpty) return false;
        return rest.Components(DressingLimits.RouteRunGap).Count > road.Components(DressingLimits.RouteRunGap).Count;
    }
}
