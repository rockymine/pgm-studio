using PgmStudio.Geom;
using PgmStudio.Measures;

namespace PgmStudio.Build.Place;

/// <summary>Whether a building cuts a road in two or stands at its end: a crossing leaves more runs of paving than before.</summary>
public static class RouteCrossing
{
    /// <summary>Whether <paramref name="building"/> meets <paramref name="paving"/> and breaks it into more runs than it had.</summary>
    /// <param name="paving">The paved courses of each column; empty where unknown.</param>
    /// <param name="building">The courses it takes, air between included.</param>
    public static bool Crosses(IReadOnlyDictionary<Column, CourseSet> paving, IReadOnlyDictionary<Column, CourseSet> building)
    {
        var road = Columns.Of(paving.Keys);
        var taken = Columns.Of(building.Where(column => paving.TryGetValue(column.Key, out var paved) && Meets(paved, column.Value)).Select(column => column.Key));
        if (taken.IsEmpty) return false;

        var rest = road.Except(taken);
        if (rest.IsEmpty) return false;
        return rest.Components(DressingLimits.RouteRunGap).Count > road.Components(DressingLimits.RouteRunGap).Count;
    }

    private static bool Meets(CourseSet paved, CourseSet built)
    {
        if (built.IsEmpty) return false;
        var taken = CourseSet.Span(built.Lowest, built.Highest);
        return paved.IsEmpty || paved.Courses().Any(course => !taken.Intersect(CourseSet.Span(course, course + Space.OpenAir)).IsEmpty);
    }
}
