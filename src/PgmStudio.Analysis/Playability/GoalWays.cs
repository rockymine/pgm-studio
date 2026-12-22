using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

/// <summary>One way into the ground round a goal: a run of locations just outside it that a player steps in
/// from.</summary>
/// <param name="Width">How many columns the run holds, counted along the edge of the goal's ground; a station's
/// breadth (<see cref="GoalFooting.Breadth"/>) measures the ground across a way instead.</param>
/// <param name="Middle">The location in the middle of the run.</param>
/// <param name="Bridged">Whether a player has to build to cross it: every location of the run is over the
/// void.</param>
public sealed record GoalWay(int Width, WalkPlace Middle, bool Bridged);

/// <summary>
/// The ways into the ground round a goal. The ground round it is every location within a margin of its box
/// that a player reaches from the goal without leaving that margin; a way in is a run of touching locations just
/// outside it that a player steps into from inside, straight across a side. A goal in the open has one way in
/// all the way round; a goal in a room has one per door.
/// </summary>
public static class GoalWays
{
    /// <summary>How far round a monument or core its own ground reaches, in blocks.</summary>
    public const int Margin = SeatRise.Margin;

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static readonly (int X, int Z)[] Around =
        [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    /// <summary>Every way into the ground within <paramref name="margin"/> blocks of <paramref name="box"/>,
    /// reached from <paramref name="seat"/>, widest first.</summary>
    public static IReadOnlyList<GoalWay> Of(BlockCuboid box, WalkPlace seat, WalkGround ground, int margin = Margin)
    {
        bool Within((int X, int Z) cell) =>
            cell.X >= box.MinX - margin && cell.X <= box.LastX + margin
            && cell.Z >= box.MinZ - margin && cell.Z <= box.LastZ + margin;

        var inside = new HashSet<WalkPlace> { seat };
        var frontier = new HashSet<WalkPlace>();
        var queue = new Queue<WalkPlace>([seat]);
        while (queue.TryDequeue(out var place))
            foreach (var side in Sides)
            {
                var cell = (place.X + side.X, place.Z + side.Z);
                if (!ground.Stacks.TryGetValue(cell, out var stack)) continue;
                foreach (var next in stack)
                {
                    if (!Steps(place, next, ground)) continue;
                    if (!Within(cell)) frontier.Add(next);
                    else if (inside.Add(next)) queue.Enqueue(next);
                }
            }

        var ways = new List<GoalWay>();
        var left = new HashSet<WalkPlace>(frontier);
        while (left.Count > 0)
        {
            var start = left.First();
            left.Remove(start);
            var run = new List<WalkPlace> { start };
            for (var i = 0; i < run.Count; i++)
                foreach (var near in Around)
                foreach (var other in left.Where(other =>
                             other.X == run[i].X + near.X && other.Z == run[i].Z + near.Z
                             && Math.Abs(other.Y - run[i].Y) <= Step.MaxClimb).ToList())
                {
                    left.Remove(other);
                    run.Add(other);
                }

            var ordered = run.OrderBy(place => place.X).ThenBy(place => place.Z).ToList();
            var cells = run.Select(place => place.Cell).Distinct().Count();
            ways.Add(new GoalWay(cells, ordered[ordered.Count / 2],
                run.All(place => ground.Bridgeable.Contains(place) && !ground.Ground.Contains(place))));
        }
        return [.. ways.OrderByDescending(way => way.Width).ThenBy(way => way.Middle.X).ThenBy(way => way.Middle.Z)];
    }

    /// <summary>Whether a player steps from one location to the next beside it: up no more than a scramble,
    /// down any fall, and with room overhead (<see cref="WalkGround.Steps"/>).</summary>
    private static bool Steps(WalkPlace from, WalkPlace to, WalkGround ground) =>
        to.Y - from.Y <= Step.MaxClimb && ground.Steps(from, to);
}
