using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

/// <summary>
/// The ground a player stands on round a goal and across a way to it. Round a goal it is every column within
/// <see cref="GoalWays.Margin"/> of its box, read against the seat; across a way it is the ground beside each
/// station, square to the way's heading, out to <see cref="Crowding.Radius"/> blocks on either side.
/// </summary>
public static class GoalFooting
{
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
