using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The named relations of a subject to everything else, each read off one measure with no value to set.</summary>
public static class Relations
{
    /// <summary>Whether no block outside the subject lies within one step of it, along all 26 neighbours.</summary>
    public static Reading Floats(Space space, Subject subject) => Distance.ToNearest(space.Record, subject, 1) is null;

    /// <summary>Whether the subject's lowest blocks rest on other blocks with no air under them somewhere.</summary>
    public static Reading StandsOnGround(Space space, Subject subject) =>
        HeightDifference.Local(space.Record, subject).Values.DefaultIfEmpty(-1).Min() == 0;

    /// <summary>Whether the subject shares a face with some other block, or meets none at all.</summary>
    public static Reading MeetsNothingAtCornersAlone(Space space, Subject subject)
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
        return !BlockRelation.Of(own, around).TouchesOnlyAtCorners;
    }

    /// <summary>Whether every column beside the subject holds another block level with the subject's top.</summary>
    public static Reading LiesLevel(Space space, Subject subject) =>
        HeightDifference.Beside(space.Record, subject) is { Count: > 0 } drops && drops.Values.All(drop => drop == 0);

    /// <summary>Whether the subject and every thing joined to it, step by step, keep one step clear of the ground.</summary>
    public static Reading FloatsWithWhatItTouches(Space space, Subject subject)
    {
        var record = space.Record;
        var joined = new HashSet<PieceId> { subject.Thing() };
        var group = new Dictionary<(int X, int Z), CourseSet>(subject.BlocksIn(record));
        var reached = true;
        while (reached)
        {
            reached = false;
            foreach (var (x, z) in group.Keys.ToList())
                for (var acrossX = -1; acrossX <= 1; acrossX++)
                    for (var acrossZ = -1; acrossZ <= 1; acrossZ++)
                        foreach (var (piece, held, _) in record.StackAt(x + acrossX, z + acrossZ))
                        {
                            if (joined.Contains(piece)) continue;
                            if (held.Except(group.GetValueOrDefault((x + acrossX, z + acrossZ))).NearestTo(group[(x, z)]) is < 0 or > 1) continue;
                            if (piece.OfTheGround) return false;
                            joined.Add(piece);
                            foreach (var (cell, courses) in record.BlocksOf(piece))
                                group[cell] = group.GetValueOrDefault(cell).Union(courses);
                            reached = true;
                        }
        }
        return true;
    }

    /// <summary>Whether the record holds no block of the subject.</summary>
    public static Reading Absent(Space space, Subject subject) => Extent.Box(space.Record, subject) is null;

    /// <summary>Whether a player can stand beside the subject on the walked ground.</summary>
    public static Reading ReachableOnFoot(Space space, Subject subject) => space.SeatOf(subject) is not null;

    /// <summary>Whether some column of the subject has nothing built over its top.</summary>
    public static Reading OpenToTheSky(Space space, Subject subject) => Cover.Over(space, subject).Values.Any(roof => roof is null);

    /// <summary>Whether the ground a tree stands on is soil it roots in, or null where no ground is under it.</summary>
    public static Reading? RootsInSoil(Space space, Subject subject) =>
        Cover.Under(space, subject.Thing()) is not { } ground ? null
            : new Reading(Blocks.RootsATree(ground.Id), Where: [ground.At], Says: $"it stands on {Blocks.Name(ground.Id, ground.Data)}");

    /// <summary>Whether the first subject shares no block and no block face with another piece of the second's kind.</summary>
    public static Reading SharesNoFace(Space space, Subject first, Subject second) =>
        Distance.Touching(space, first.Thing(), second.Word!) is { } met
            ? new Reading(false, Where: [met.At], Says: $"it meets {met.Piece} there", Against: met.Piece)
            : true;

    /// <summary>Whether a player can walk from where one stands at the first subject to where one stands at the second.</summary>
    public static Reading WalkableBetween(Space space, Subject first, Subject second) => Distance.Walked(space, first, second) is not null;

    /// <summary>Whether a player standing where one reaches the first subject sees the second.</summary>
    public static Reading InSightOf(Space space, Subject first, Subject second) =>
        space.SeatOf(first) is { } seat && Sightline.Sees(space, seat, second) == true;
}
