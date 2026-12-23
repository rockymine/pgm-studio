using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class StepReadings
{
    private const int LeastRise = 2;

    /// <summary>Every step past a walked one on the ways of each team, on the walk of <paramref name="walk"/>.</summary>
    internal static TakesReading Stepped(MeasureWay walk) => (space, subject, against, broken) =>
        space.Ground is not { } ground || space.Stated.Spawns.Count == 0 ? null
        : from way in TeamWays.All(space, Walks.Aim(walk))
          let path = TeamWays.Path(space, way, Walks.Aim(walk))
          where path is not null
          from step in Steps.Along(path, ground)
          where !Step.IsWalked(step.Height)
          group way by step into ways
          select Of(ways.Key, $"on the way of {string.Join(" and ", ways.Select(way => way.Team).Distinct())} to {ways.First().To}", Subject.Map);

    /// <summary>At each end of a climbing shape, the least step off it onto other ground.</summary>
    internal static IEnumerable<Reading>? OffItsEnd(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Ground is not { } ground) return null;
        var standing = space.Once(nameof(Distance.Standing), () => Distance.Standing(space, ground));
        if (!standing.TryGetValue(subject.Thing(), out var places)) return null;
        var (low, high) = (places.Min(place => place.Y), places.Max(place => place.Y));
        if (high - low < LeastRise) return null;
        var off = Steps.Off(places, ground).ToList();
        return new[] { ("low", low), ("high", high) }.SelectMany(end => off.Where(step => step.From.Y == end.Item2)
            .OrderBy(step => Math.Abs(step.Height)).Take(1).Select(step => Of(step, $"at its {end.Item1} end")));
    }

    /// <summary>For each patch of a region, the highest step off it onto other ground, or that it holds no ground.</summary>
    internal static IEnumerable<Reading>? OffTheRegion(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Ground is not { } ground || space.Regions?.GetValueOrDefault(subject.Word!) is not { IsEmpty: false } region) return null;
        return region.Components().SelectMany(patch =>
        {
            var places = patch.Where(cell => ground.Stacks.ContainsKey(cell)).Select(cell => ground.Stacks[cell][^1]).Where(ground.Ground.Contains).ToList();
            return places.Count == 0 ? [new Reading(false, Where: [.. patch.Select(cell => (cell.X, 0, cell.Z))], Says: "no ground")]
                : Steps.Off(places, ground).OrderByDescending(step => Math.Abs(step.Height)).Take(1).Select(step => Of(step, "at its edge"));
        });
    }

    /// <summary>The highest step on the easiest way out of a spawn's room.</summary>
    internal static IEnumerable<Reading>? OutOfTheRoom(Space space, Subject subject, Other? against, int broken) =>
        PlacedReadings.At(space, subject) is { Seat: var seat }
            && Steps.LeastOut(space, seat, Subject.Columns(space.Record, subject.Word!)) is { } height
                ? [new Reading(Value: height, Where: [Under(seat)], Says: $"every way out has a step of {height} blocks")] : null;

    private static Reading Of(WalkStep step, string where, Subject? of = null) => new(Value: Math.Abs(step.Height),
        Where: [Under(step.From), Under(step.To)], Subject: of,
        Says: $"a step {(step.Height > 0 ? "up" : "down")} of {Math.Abs(step.Height)} blocks {where}");

    private static (int X, int Y, int Z) Under(WalkPlace place) => (place.X, place.Y - 1, place.Z);
}
