using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>What stands over a subject: for each column of its footprint, the air between its top and the next block above.</summary>
public static class Cover
{
    /// <summary>Each column's courses of air up to the block over the subject's top, null where the sky is open.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int?> Over(Space space, Subject subject)
    {
        var own = subject.BlocksIn(space.Record);
        var over = new Dictionary<(int X, int Z), int?>();
        foreach (var (cell, courses) in own)
        {
            var above = Subject.Others(space.Record, cell, own).Intersect(CourseSet.Span(courses.Highest + 1, CourseSet.Height - 1));
            over[cell] = above.IsEmpty ? null : above.Lowest - courses.Highest - 1;
        }
        return over;
    }
}
