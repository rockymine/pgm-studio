using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The named relations of a thing to everything else, each read off one measure with no value to set.</summary>
public static class Relations
{
    /// <summary>Whether no block anything else owns lies within one step of the thing, along all 26 neighbours.</summary>
    public static bool Floats(WorldProvenance record, StampId thing) => Distance.ToNearest(record, thing, 1) is null;

    /// <summary>Whether the thing's lowest blocks rest on the ground with no air under them.</summary>
    public static bool StandsOnGround(WorldProvenance record, StampId thing) =>
        HeightDifference.OfThings(record).TryGetValue(thing, out var height) && height == 0;

    /// <summary>Whether the thing meets other blocks at edges or corners alone, with no face against any.</summary>
    public static bool TouchesOnlyAtCorners(WorldProvenance record, StampId thing) =>
        BlockRelation.Of(record.BlocksOf(thing), Around(record, thing)).TouchesOnlyAtCorners;

    private static Dictionary<(int X, int Z), CourseSet> Around(WorldProvenance record, StampId thing)
    {
        var own = record.BlocksOf(thing);
        var around = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var (x, z) in own.Keys)
            for (var acrossX = -1; acrossX <= 1; acrossX++)
                for (var acrossZ = -1; acrossZ <= 1; acrossZ++)
                {
                    var cell = (x + acrossX, z + acrossZ);
                    if (around.ContainsKey(cell)) continue;
                    var others = default(CourseSet);
                    foreach (var claim in record.StackAt(cell.Item1, cell.Item2))
                        if (claim.Owner != thing && claim.Courses is { } held) others = others.Union(held);
                    others = others.Except(own.GetValueOrDefault(cell));
                    if (!others.IsEmpty) around[cell] = others;
                }
        return around;
    }
}
