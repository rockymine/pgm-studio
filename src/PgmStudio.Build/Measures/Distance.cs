using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Measures;

/// <summary>The distance between things in space, read off the blocks the build record says each owns.</summary>
public static class Distance
{
    /// <summary>How two things lie to each other: the steps, the straight distance and the faces between their blocks.</summary>
    public static BlockRelation Between(WorldProvenance record, StampId first, StampId second) =>
        BlockRelation.Of(record.BlocksOf(first), record.BlocksOf(second));

    /// <summary>The fewest steps from <paramref name="thing"/> to a block another owns, or null beyond <paramref name="within"/>.</summary>
    public static int? ToNearest(WorldProvenance record, StampId thing, int within)
    {
        var own = record.BlocksOf(thing);
        int? nearest = null;
        foreach (var ((x, z), courses) in own)
            for (var acrossX = -within; acrossX <= within; acrossX++)
                for (var acrossZ = -within; acrossZ <= within; acrossZ++)
                {
                    var plan = Math.Max(Math.Abs(acrossX), Math.Abs(acrossZ));
                    if (nearest is { } best && plan >= best) continue;
                    var others = default(CourseSet);
                    foreach (var claim in record.StackAt(x + acrossX, z + acrossZ))
                        if (claim.Owner != thing && claim.Courses is { } held) others = others.Union(held);
                    others = others.Except(own.GetValueOrDefault((x + acrossX, z + acrossZ)));
                    if (others.IsEmpty) continue;
                    var reach = Math.Max(plan, courses.NearestTo(others));
                    if (reach <= within && (nearest is not { } known || reach < known)) nearest = reach;
                }
        return nearest;
    }
}
