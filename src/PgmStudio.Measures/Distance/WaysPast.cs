using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>How a way changes once some columns are taken out of the ground.</summary>
/// <param name="Again">The new way, or null where none is left.</param>
/// <param name="Longer">The blocks it is longer.</param>
/// <param name="Placed">The blocks a player places more.</param>
public readonly record struct WayPast(WalkPath? Again, int Longer, int Placed)
{
    /// <summary>Whether no way is left that asks for no more blocks.</summary>
    public bool Closed => Again is null || Placed > 0;
}

/// <summary>The walk asked again with the columns of one piece taken out of the ground.</summary>
public static class WaysPast
{
    /// <summary>Whether <paramref name="path"/> leads through <paramref name="taken"/> without starting or ending there.</summary>
    public static bool Leads(WalkPath path, Columns taken) =>
        !Holds(taken, path.Places[0]) && !Holds(taken, path.Places[^1]) && path.Places.Any(place => Holds(taken, place));

    /// <summary>The ground without <paramref name="taken"/>.</summary>
    public static WalkGround Without(WalkGround ground, Columns taken) => ground.Narrowed(place => !Holds(taken, place));

    /// <summary>What <paramref name="path"/> becomes on the ground that is <paramref name="left"/>.</summary>
    public static WayPast Again(WalkPath path, WalkGround left, MeasureWay walk) =>
        Walks.Between(path.Places[0], path.Places[^1], left, walk) is not { } again ? new WayPast(null, 0, 0)
            : new WayPast(again, again.Cost.Distance - path.Cost.Distance, again.Cost.Blocks - path.Cost.Blocks);

    /// <summary>Every way of a team that leads through <paramref name="taken"/>, and what it becomes.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="taken">The columns taken out.</param>
    /// <param name="walk">One of <see cref="MeasureWays.Walks"/>.</param>
    public static IEnumerable<(TeamWay Way, WayPast Past)> Of(Space space, Columns taken, MeasureWay walk) =>
        from ways in space.Once($"{nameof(WaysPast)} {walk}", () => TeamWays.All(space, walk)
            .Select(way => (Way: way, Path: TeamWays.Path(space, way, walk))).Where(way => way.Path is not null).ToList())
            .Where(way => Leads(way.Path!, taken)).GroupBy(way => way.Way.Team)
        let left = new Lazy<WalkGround>(() => Without(TeamWays.Ground(space, ways.Key), taken))
        from way in ways
        select (way.Way, Kept(space, (taken, ways.Key, way.Path!.Places[0], way.Path.Places[^1], walk), () => Again(way.Path, left.Value, walk)));

    private static WayPast Kept(Space space, (Columns, string, WalkPlace, WalkPlace, MeasureWay) asked, Func<WayPast> search)
    {
        var known = space.Once($"{nameof(WaysPast)} {nameof(Kept)}", () => new Dictionary<(Columns, string, WalkPlace, WalkPlace, MeasureWay), WayPast>());
        return known.TryGetValue(asked, out var past) ? past : known[asked] = search();
    }

    /// <summary>How wide the way past <paramref name="piece"/> is, or null where wider than <paramref name="most"/>.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="piece">The columns walked round.</param>
    /// <param name="most">The widest one named.</param>
    /// <param name="walk">One of <see cref="MeasureWays.Walks"/>.</param>
    /// <param name="to">The region or piece kind walked to, or null for every one.</param>
    public static (int Width, TeamWay Way)? Width(Space space, Columns piece, int most, MeasureWay walk, string? to = null)
    {
        if (ClosedAt(most) is null) return null;
        for (var width = 0; ; width++)
            if (ClosedAt(width) is { } way) return (width, way);

        TeamWay? ClosedAt(int grown) => Of(space, grown == 0 ? piece : piece.Grown(grown, Neighbours.Eight), walk)
            .Where(entry => entry.Past.Closed && (to is null || entry.Way.Word == to)).Select(entry => entry.Way).FirstOrDefault();
    }

    private static bool Holds(Columns taken, WalkPlace place) => taken.Contains(place.X, place.Z);
}
