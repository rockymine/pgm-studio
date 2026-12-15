using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

/// <summary>How high a goal's seat stands over the ground round it.</summary>
/// <param name="Rise">The median of how far each column round the goal lies under the seat, in blocks, over the
/// columns that hold ground.</param>
/// <param name="FallenShare">The share of the columns round the goal whose ground lies more than a scramble
/// (<see cref="Step.MaxClimb"/>) under the seat, the void among them.</param>
/// <param name="VoidShare">The share of those columns with no ground at all.</param>
/// <param name="Columns">How many columns round the goal were read.</param>
/// <param name="Platform">How many of them hold ground within a step (<see cref="Step.MaxWalk"/>) of the seat:
/// the ground a player stands on beside the goal.</param>
public sealed record GoalRise(int Rise, double FallenShare, double VoidShare, int Columns, int Platform);

/// <summary>
/// The ground a player stands on round a goal and across a way to it. Round a goal it is every column within
/// <see cref="GoalWays.Margin"/> of its box, read against the seat; across a way it is the ground beside each
/// station, square to the way's heading, out to <see cref="Crowding.Radius"/> blocks on either side.
/// </summary>
public static class GoalFooting
{
    /// <summary>How high the goal in <paramref name="box"/>, reached at <paramref name="seat"/>, stands over the
    /// ground round it: every column within <see cref="GoalWays.Margin"/> of the box outside the box itself, its
    /// highest ground no higher than a step over the seat measured against the seat. A column whose ground all
    /// stands higher is level with it.</summary>
    public static GoalRise Rise(BlockCuboid box, WalkPlace seat, WalkGround ground)
    {
        var drops = new List<int>();
        int columns = 0, fallen = 0, empty = 0, platform = 0;
        for (var x = box.MinX - GoalWays.Margin; x <= box.LastX + GoalWays.Margin; x++)
        for (var z = box.MinZ - GoalWays.Margin; z <= box.LastZ + GoalWays.Margin; z++)
        {
            if (box.Contains(x, box.MinY, z)) continue;
            columns++;
            if (!ground.Floors.TryGetValue((x, z), out var floors) || floors.Length == 0)
            {
                empty++;
                fallen++;
                continue;
            }
            if (floors.Any(place => Math.Abs(place.Y - seat.Y) <= Step.MaxWalk)) platform++;
            var under = floors.Where(place => place.Y <= seat.Y + Step.MaxWalk).Select(place => place.Y)
                .DefaultIfEmpty(seat.Y).Max();
            var drop = Math.Max(0, seat.Y - under);
            drops.Add(drop);
            if (drop > Step.MaxClimb) fallen++;
        }
        drops.Sort();
        return new GoalRise(drops.Count == 0 ? 0 : drops[drops.Count / 2], columns == 0 ? 0 : (double)fallen / columns,
            columns == 0 ? 0 : (double)empty / columns, columns, platform);
    }

    /// <summary>How much ground stands across a way at its <paramref name="index"/>th station, in blocks: the
    /// station itself and every column beside it square to the way's heading, out to <see cref="Crowding.Radius"/>
    /// blocks of distance on either side, while each holds ground within a step (<see cref="Step.MaxWalk"/>) of
    /// the column before it, so a hillside beside the way is room and a ledge, a drop or a wall is not. On a
    /// diagonal heading each column beside is <see cref="Walk.Diagonal"/> hundredths of a block further out.
    /// Void a player may build over counts as ground, since the way there is as broad as the player builds it.</summary>
    public static int Breadth(IReadOnlyList<WalkPlace> places, int index, WalkGround ground)
    {
        var place = places[index];
        var behind = places[Math.Max(0, index - 2)];
        var ahead = places[Math.Min(places.Count - 1, index + 2)];
        var (headX, headZ) = (Math.Sign(ahead.X - behind.X), Math.Sign(ahead.Z - behind.Z));
        if (headX == 0 && headZ == 0) return 1;
        var stride = headX != 0 && headZ != 0 ? Walk.Diagonal : Walk.Straight;
        var steps = Crowding.Radius * Walk.Straight / stride;
        var reached = 0;
        foreach (var side in new[] { 1, -1 })
        {
            var height = place.Y;
            for (var step = 1; step <= steps; step++)
            {
                var cell = (place.X - headZ * side * step, place.Z + headX * side * step);
                if (!ground.Stacks.TryGetValue(cell, out var floors)) break;
                var next = floors.Where(floor => Math.Abs(floor.Y - height) <= Step.MaxWalk)
                    .Select(floor => (int?)floor.Y).MinBy(y => Math.Abs(y!.Value - height));
                if (next is not { } stood) break;
                height = stood;
                reached++;
            }
        }
        return (int)Math.Round((Walk.Straight + reached * stride) / (double)Walk.Straight);
    }

    /// <summary>The ground round a goal and across every way to it as lines of text.</summary>
    public static IEnumerable<string> Describe(GoalRead read)
    {
        if (read.Rise is { } rise)
            yield return $"  ground within {GoalWays.Margin} blocks of the box lies {rise.Rise} under the seat (median), "
                         + $"{Percent(rise.FallenShare)} of {rise.Columns} columns more than {Step.MaxClimb} under it, "
                         + $"{Percent(rise.VoidShare)} void, {rise.Platform} columns within a step of it";
        foreach (var way in read.Journeys)
            if (way.Narrowest is { } narrow)
                yield return $"  team '{way.Team}' way narrowest {narrow.Breadth} blocks across over {WalkGrade.Span} "
                             + $"blocks from ({narrow.From.X}, {narrow.From.Y}, {narrow.From.Z}) to "
                             + $"({narrow.To.X}, {narrow.To.Y}, {narrow.To.Z})";
    }

    private static string Percent(double share) => $"{Math.Round(share * 100)} percent";
}
