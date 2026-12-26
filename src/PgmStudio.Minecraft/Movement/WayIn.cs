using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>One way into the ground round a goal: the touching places just outside it that a player steps in from.</summary>
/// <param name="Width">How many columns they stand in.</param>
/// <param name="Middle">The place in their middle.</param>
/// <param name="Bridged">Whether all of them lie over void.</param>
public sealed record WayIn(int Width, WalkPlace Middle, bool Bridged)
{
    /// <summary>Every way into the ground within <see cref="SeatRise.Margin"/> of <paramref name="box"/>, widest first.</summary>
    /// <param name="box">The goal.</param>
    /// <param name="seat">Where a player stands at it.</param>
    /// <param name="ground">The ground walked over.</param>
    public static IReadOnlyList<WayIn> Into(BlockCuboid box, WalkPlace seat, WalkGround ground)
    {
        var round = box.Footprint.Grown(SeatRise.Margin);
        var outside = Walk.Reached(seat, ground with { Jumps = false }, Step.OneBlockClimb, int.MaxValue, place => round.Contains(place.Cell))
            .SelectMany(place => place.Cell.Beside().Where(cell => !round.Contains(cell))
                .SelectMany(cell => ground.Stacks.GetValueOrDefault(cell) ?? [])
                .Where(next => next.Y - place.Y <= Step.OneBlockClimb && ground.Steps(place, next) && ground.Climbs(place.Y, next.Y, next.Cell)))
            .ToHashSet();
        return
        [
            .. Runs(outside).Select(run => run.OrderBy(place => place.Cell).ToList())
                .Select(run => new WayIn(run.Select(place => place.Cell).Distinct().Count(), run[run.Count / 2], !run.Exists(ground.Ground.Contains)))
                .OrderByDescending(way => way.Width).ThenBy(way => way.Middle.Cell),
        ];
    }

    private static IEnumerable<List<WalkPlace>> Runs(HashSet<WalkPlace> places)
    {
        var standing = places.ToLookup(place => place.Cell);
        foreach (var start in places)
        {
            if (!places.Remove(start)) continue;
            var run = new List<WalkPlace> { start };
            for (var at = 0; at < run.Count; at++)
                run.AddRange(run[at].Cell.Beside(Neighbours.Eight).SelectMany(cell => standing[cell])
                    .Where(next => Math.Abs(next.Y - run[at].Y) <= Step.OneBlockClimb && places.Remove(next)).ToList());
            yield return run;
        }
    }
}
