using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The named relations of a subject to everything else, each read off one measure with no value to set.</summary>
public static class Relations
{
    /// <summary>Whether no block outside the subject lies within one step of it, along all 26 neighbours.</summary>
    public static bool Floats(WorldProvenance record, Subject subject) => Distance.ToNearest(record, subject, 1) is null;

    /// <summary>Whether the subject's lowest blocks rest on other blocks with no air under them somewhere.</summary>
    public static bool StandsOnGround(WorldProvenance record, Subject subject) =>
        HeightDifference.Local(record, subject).Values.DefaultIfEmpty(-1).Min() == 0;

    /// <summary>Whether the subject meets other blocks at edges or corners alone, with no face against any.</summary>
    public static bool TouchesOnlyAtCorners(WorldProvenance record, Subject subject)
    {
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
}
