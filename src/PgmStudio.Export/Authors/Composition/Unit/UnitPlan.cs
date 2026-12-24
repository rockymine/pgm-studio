using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>A side of the hub as its team sees it: the front looks at the enemy.</summary>
public enum UnitSide { Front, Back, Left, Right }

/// <summary>Which side of the hub the spawn and each wool take; the front is the front line's.</summary>
/// <param name="Spawn">The side of the spawn.</param>
/// <param name="Wools">The side of each wool.</param>
public sealed record UnitPlan(UnitSide Spawn, IReadOnlyList<UnitSide> Wools)
{
    /// <summary>A drawn plan: the number of wools, the side of the spawn, and the wools around it.</summary>
    public static UnitPlan Sample(ComposeEnvelope envelope, ComposeRng rng)
    {
        var wools = envelope.Band == SizeBands.Nano
            ? (rng.NextBool(ComposerNumbers.SecondWool) ? WoolCounts.Min + 1 : WoolCounts.Min)
            : (rng.NextBool(ComposerNumbers.ThirdWool) ? WoolCounts.Max : WoolCounts.Max - 1);
        return Around(new[] { UnitSide.Back, UnitSide.Left, UnitSide.Right }[rng.NextInt(0, 3)], wools);
    }

    /// <summary>One wool on each side <paramref name="spawn"/> leaves free, the back first, and any further wool with the spawn.</summary>
    public static UnitPlan Around(UnitSide spawn, int wools)
    {
        var free = new[] { UnitSide.Back, UnitSide.Left, UnitSide.Right }.Where(side => side != spawn).ToArray();
        return new(spawn, [.. Enumerable.Range(0, wools).Select(index => index < free.Length ? free[index] : spawn)]);
    }
}

/// <summary>The sides of a hub laid on the board.</summary>
public static class UnitSides
{
    /// <summary>The side of the hub's rectangle that <paramref name="side"/> is in <paramref name="frame"/>.</summary>
    public static Side On(this UnitSide side, Frame frame) => (side switch
    {
        UnitSide.Front => Side.North,
        UnitSide.Back => Side.South,
        UnitSide.Left => Side.West,
        _ => Side.East,
    }).Turned(frame.Turn);
}
