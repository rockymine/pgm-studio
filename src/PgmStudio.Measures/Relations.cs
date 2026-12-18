using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The named relations of a subject to everything else, each read off one measure with no value to set.</summary>
public static class Relations
{
    /// <summary>Whether no block outside the subject lies within one step of it, along all 26 neighbours.</summary>
    public static bool Floats(Space space, Subject subject) => Distance.ToNearest(space.Record, subject, 1) is null;

    /// <summary>Whether the subject's lowest blocks rest on other blocks with no air under them somewhere.</summary>
    public static bool StandsOnGround(Space space, Subject subject) =>
        HeightDifference.Local(space.Record, subject).Values.DefaultIfEmpty(-1).Min() == 0;

    /// <summary>Whether the subject meets other blocks at edges or corners alone, with no face against any.</summary>
    public static bool TouchesOnlyAtCorners(Space space, Subject subject)
    {
        var record = space.Record;
        var own = subject.BlocksIn(record);
        var around = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var (x, z) in own.Keys)
            for (var acrossX = -1; acrossX <= 1; acrossX++)
                for (var acrossZ = -1; acrossZ <= 1; acrossZ++)
                {
                    var cell = (x + acrossX, z + acrossZ);
                    if (!around.ContainsKey(cell) && Subject.Others(record, cell, own) is { IsEmpty: false } others)
                        around[cell] = others;
                }
        return BlockRelation.Of(own, around).TouchesOnlyAtCorners;
    }

    /// <summary>Whether every column beside the subject holds another block level with the subject's top.</summary>
    public static bool LiesLevel(Space space, Subject subject) =>
        HeightDifference.Beside(space.Record, subject) is { Count: > 0 } drops && drops.Values.All(drop => drop == 0);

    /// <summary>Whether the subject and every thing joined to it, step by step, keep one step clear of the ground.</summary>
    public static bool FloatsWithWhatItTouches(Space space, Subject subject)
    {
        var record = space.Record;
        var joined = new HashSet<StampId> { subject.Thing };
        var group = new Dictionary<(int X, int Z), CourseSet>(subject.BlocksIn(record));
        var reached = true;
        while (reached)
        {
            reached = false;
            foreach (var (x, z) in group.Keys.ToList())
                for (var acrossX = -1; acrossX <= 1; acrossX++)
                    for (var acrossZ = -1; acrossZ <= 1; acrossZ++)
                        foreach (var claim in record.StackAt(x + acrossX, z + acrossZ))
                        {
                            if (claim.Owner is not { } owner || claim.Courses is not { } held || joined.Contains(owner)) continue;
                            if (held.Except(group.GetValueOrDefault((x + acrossX, z + acrossZ))).NearestTo(group[(x, z)]) is < 0 or > 1) continue;
                            if (claim.OfTheGround) return false;
                            joined.Add(owner);
                            foreach (var (cell, courses) in record.BlocksOf(owner))
                                group[cell] = group.GetValueOrDefault(cell).Union(courses);
                            reached = true;
                        }
        }
        return true;
    }

    /// <summary>Whether the record holds any block of the subject.</summary>
    public static bool Present(Space space, Subject subject) => Extent.Box(space.Record, subject) is not null;

    /// <summary>Whether a player can stand beside the subject on the walked ground.</summary>
    public static bool ReachableOnFoot(Space space, Subject subject) => space.SeatOf(subject) is not null;

    /// <summary>Whether some column of the subject has nothing built over its top.</summary>
    public static bool OpenToTheSky(Space space, Subject subject) => Cover.Over(space, subject).Values.Any(roof => roof is null);

    /// <summary>Whether a player can walk from where one stands at the first subject to where one stands at the second.</summary>
    public static bool WalkableBetween(Space space, Subject first, Subject second) => Distance.Walked(space, first, second) is not null;

    /// <summary>Whether a player standing where one reaches the first subject sees the second.</summary>
    public static bool InSightOf(Space space, Subject first, Subject second) =>
        space.SeatOf(first) is { } seat && Sightline.Sees(space, seat, second) == true;
}
