using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The distance between things in space, read off the blocks the build record says each owns.</summary>
public static class Distance
{
    /// <summary>How two things lie to each other: the steps, the straight distance and the faces between their blocks.</summary>
    public static BlockRelation Between(WorldProvenance record, StampId first, StampId second) =>
        BlockRelation.Of(record.BlocksOf(first), record.BlocksOf(second));

    /// <summary>The fewest steps from <paramref name="subject"/> to a block outside it, or null beyond <paramref name="within"/>.</summary>
    public static int? ToNearest(WorldProvenance record, Subject subject, int within)
    {
        var own = subject.BlocksIn(record);
        int? nearest = null;
        foreach (var ((x, z), courses) in own)
            for (var acrossX = -within; acrossX <= within; acrossX++)
                for (var acrossZ = -within; acrossZ <= within; acrossZ++)
                {
                    var plan = Math.Max(Math.Abs(acrossX), Math.Abs(acrossZ));
                    if (nearest is { } best && plan >= best) continue;
                    var others = Subject.Others(record, (x + acrossX, z + acrossZ), own);
                    if (others.IsEmpty) continue;
                    var reach = Math.Max(plan, courses.NearestTo(others));
                    if (reach <= within && (nearest is not { } known || reach < known)) nearest = reach;
                }
        return nearest;
    }
}
