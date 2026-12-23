using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>A stretch of a walk a player only walks, or one where every step asks for placed blocks.</summary>
/// <param name="Built">Whether blocks are placed on it.</param>
/// <param name="Places">Its places in order, from the last one of the stretch before.</param>
/// <param name="Distance">Its length in blocks.</param>
/// <param name="Blocks">The blocks placed on it.</param>
public sealed record WalkSegment(bool Built, IReadOnlyList<WalkPlace> Places, int Distance, int Blocks);

/// <summary>The walks between two places, each chosen by one of <see cref="MeasureWays.Walks"/>.</summary>
public static class Walks
{
    /// <summary>The walk between two places, or null where there is none taken that way.</summary>
    /// <param name="way">One of <see cref="MeasureWays.Walks"/>.</param>
    public static WalkPath? Between(WalkPlace from, WalkPlace to, WalkGround ground, MeasureWay way) =>
        Walk.Between(from, to, ground, Aim(way)) is { } path && (way != MeasureWay.WalkOnFoot || path.Cost.Blocks == 0) ? path : null;

    /// <summary>What it costs to walk that way to every place reached from <paramref name="from"/>.</summary>
    /// <param name="way">One of <see cref="MeasureWays.Walks"/>.</param>
    public static IReadOnlyDictionary<WalkPlace, WalkCost> Field(WalkPlace from, WalkGround ground, MeasureWay way) =>
        Walk.Field(from, ground, Aim(way)) is var field && way != MeasureWay.WalkOnFoot ? field
            : field.Where(reached => reached.Value.Blocks == 0).ToDictionary(reached => reached.Key, reached => reached.Value);

    /// <summary>The stretches of a walk, a walked and a built one in turn.</summary>
    public static IReadOnlyList<WalkSegment> Segments(WalkPath path, WalkGround ground)
    {
        var placed = Walk.Placed(path.Places, ground);
        var segments = new List<WalkSegment>();
        for (var at = 0; at < placed.Count;)
        {
            var (first, built) = (at, placed[at] > 0);
            while (at < placed.Count && placed[at] > 0 == built) at++;
            var places = path.Places.Skip(Math.Max(0, first - 1)).Take(at - Math.Max(0, first - 1)).ToList();
            segments.Add(new(built, places, Walk.Measure(places, ground).Distance, placed.Skip(first).Take(at - first).Sum()));
        }
        return segments;
    }

    /// <summary>What the solver is asked for one way; its comfort walk is drawn and has no way.</summary>
    public static WalkAim Aim(MeasureWay way) => way switch
    {
        MeasureWay.ShortestWalk => WalkAim.Travel,
        MeasureWay.FewestBlocksWalk or MeasureWay.WalkOnFoot => WalkAim.Reach,
        MeasureWay.CarefulWalk => WalkAim.Careful,
        _ => throw new ArgumentOutOfRangeException(nameof(way), way, "no walk"),
    };
}
