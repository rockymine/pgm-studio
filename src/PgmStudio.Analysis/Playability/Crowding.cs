using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

/// <summary>What stands in a space: how many blocks of it there are and which of them hold a block a body does
/// not pass through.</summary>
/// <param name="Space">How many blocks the space holds, the goal's own box left out.</param>
/// <param name="Blocks">Every block in it that stands in a player's way.</param>
public sealed record Crowd(int Space, IReadOnlyList<(int X, int Y, int Z)> Blocks)
{
    /// <summary>The share of the space that holds a block.</summary>
    public double Share => Space == 0 ? 0 : (double)Blocks.Count / Space;
}

/// <summary>How crowded one team's way to a goal is.</summary>
/// <param name="Team">The team whose way it is.</param>
/// <param name="Mean">The crowded share of each location's space, averaged over the way.</param>
/// <param name="Most">The location whose space is the most crowded.</param>
/// <param name="MostShare">That location's crowded share.</param>
/// <param name="Steps">The crowded share at every location of the way, in order.</param>
/// <param name="Widths">How wide the ground is across the way at every location, in blocks (<see cref="Crowding.Across"/>).</param>
/// <param name="Narrow">The narrowest stretch of <see cref="WalkGrade.Span"/> locations along the way.</param>
public sealed record WayCrowding(string Team, double Mean, WalkPlace Most, double MostShare,
    IReadOnlyList<double> Steps, IReadOnlyList<int> Widths, WayNarrow Narrow);

/// <summary>The narrowest stretch of a way: the run of locations whose widest point is the narrowest, so one
/// doorway does not make a way narrow and a long ledge does.</summary>
/// <param name="Width">The widest the ground is across the stretch, in blocks.</param>
/// <param name="From">Where the stretch starts.</param>
/// <param name="To">Where it ends.</param>
public sealed record WayNarrow(int Width, WalkPlace From, WalkPlace To);

/// <summary>How high a goal's seat stands over the ground round it.</summary>
/// <param name="Rise">The median of how far each column round the goal lies under the seat, in blocks, over the
/// columns that hold ground.</param>
/// <param name="Falls">The share of the columns round the goal whose ground lies <see cref="Crowding.Fall"/> or
/// more blocks under the seat, the void among them.</param>
/// <param name="Void">The share of those columns with no ground at all.</param>
/// <param name="Columns">How many columns round the goal were read.</param>
/// <param name="Platform">How many of them hold ground within a step (<see cref="Walk.FreeRise"/>) of the seat:
/// the ground a player stands on beside the goal.</param>
public sealed record GoalRise(int Rise, double Falls, double Void, int Columns, int Platform);

/// <summary>
/// The space round a location or a goal, and what stands in it. The space round a location is a box
/// <see cref="Radius"/> blocks out on every side and <see cref="Height"/> blocks high from the player's feet,
/// so the ground under the player is never in it and a wall, a slope or a tree beside the way is. The space round
/// a goal is its box widened by the same radius, from the feet of the location it is reached at to its top, with
/// the goal's own blocks left out. Both are one question asked of two boxes, so a goal's surroundings and a
/// player's are measured alike.
/// </summary>
public static class Crowding
{
    /// <summary>How far out round a location or a goal the space reaches, in blocks.</summary>
    public const int Radius = 4;

    /// <summary>How high above a player's feet the space round a location reaches, in blocks.</summary>
    public const int Height = 3;

    /// <summary>How far under a seat the ground of a column lies before it counts as fallen away, in blocks: more
    /// than a step down.</summary>
    public const int Fall = 3;

    /// <summary>What stands in <paramref name="space"/>, leaving out <paramref name="hollow"/>.
    /// <paramref name="stands"/> names the blocks a body does not pass through.</summary>
    public static Crowd In(BlockBox space, Func<int, int, int, bool> stands, BlockBox? hollow = null)
    {
        var blocks = new List<(int X, int Y, int Z)>();
        var count = 0;
        for (var x = space.MinX; x <= space.MaxX; x++)
        for (var y = space.MinY; y <= space.MaxY; y++)
        for (var z = space.MinZ; z <= space.MaxZ; z++)
        {
            if (hollow is { } kept && x >= kept.MinX && x <= kept.MaxX && y >= kept.MinY && y <= kept.MaxY
                && z >= kept.MinZ && z <= kept.MaxZ) continue;
            count++;
            if (stands(x, y, z)) blocks.Add((x, y, z));
        }
        return new Crowd(count, blocks);
    }

    /// <summary>The space round a player standing at <paramref name="place"/>.</summary>
    public static BlockBox Round(WalkPlace place) =>
        new(place.X - Radius, place.Y, place.Z - Radius, place.X + Radius, place.Y + Height - 1, place.Z + Radius);

    /// <summary>The space round a goal's box reached at <paramref name="seat"/>.</summary>
    public static BlockBox Round(BlockBox box, WalkPlace seat) =>
        new(box.MinX - Radius, Math.Min(seat.Y, box.MinY), box.MinZ - Radius, box.MaxX + Radius,
            Math.Max(box.MaxY, seat.Y + Height - 1), box.MaxZ + Radius);

    /// <summary>What stands round the goal of <paramref name="read"/>, or null where it has no seat.</summary>
    public static Crowd? OfGoal(GoalRead read, Func<int, int, int, bool> stands) =>
        read.Seat is { } seat ? In(Round(read.Goal.Box, seat), stands, read.Goal.Box) : null;

    /// <summary>How high the goal of <paramref name="read"/> stands over the ground round it: every column of
    /// the space round its box (<see cref="Round(BlockBox, WalkPlace)"/>) outside the box itself, its highest
    /// ground no higher than a step over the seat measured against the seat. A column whose ground all stands
    /// higher is level with it. Null where the goal has no seat.</summary>
    public static GoalRise? RiseOf(GoalRead read, WalkGround ground)
    {
        if (read.Seat is not { } seat) return null;
        var box = read.Goal.Box;
        var drops = new List<int>();
        int columns = 0, falls = 0, empty = 0, platform = 0;
        for (var x = box.MinX - Radius; x <= box.MaxX + Radius; x++)
        for (var z = box.MinZ - Radius; z <= box.MaxZ + Radius; z++)
        {
            if (x >= box.MinX && x <= box.MaxX && z >= box.MinZ && z <= box.MaxZ) continue;
            columns++;
            if (!ground.Floors.TryGetValue((x, z), out var floors) || floors.Length == 0)
            {
                empty++;
                falls++;
                continue;
            }
            if (floors.Any(place => Math.Abs(place.Y - seat.Y) <= Walk.FreeRise)) platform++;
            var under = floors.Where(place => place.Y <= seat.Y + 1).Select(place => place.Y).DefaultIfEmpty(seat.Y).Max();
            var drop = Math.Max(0, seat.Y - under);
            drops.Add(drop);
            if (drop >= Fall) falls++;
        }
        drops.Sort();
        return new GoalRise(drops.Count == 0 ? 0 : drops[drops.Count / 2], columns == 0 ? 0 : (double)falls / columns,
            columns == 0 ? 0 : (double)empty / columns, columns, platform);
    }

    /// <summary>How crowded each team's way to the goal of <paramref name="read"/> is, in the read's order.</summary>
    public static IReadOnlyList<WayCrowding> OfWays(GoalRead read, Func<int, int, int, bool> stands, WalkGround ground) =>
        [.. read.Journeys.Where(journey => journey.Steps.Count > 0).Select(journey => OfWay(journey, stands, ground))];

    private static WayCrowding OfWay(GoalJourney journey, Func<int, int, int, bool> stands, WalkGround ground)
    {
        var shares = journey.Steps.Select(step => In(Round(step.Place), stands).Share).ToList();
        var most = 0;
        for (var i = 1; i < shares.Count; i++)
            if (shares[i] > shares[most]) most = i;
        var places = journey.Steps.Select(step => step.Place).ToList();
        var widths = places.Select((_, i) => Across(places, i, ground)).ToList();
        return new WayCrowding(journey.Team, shares.Average(), journey.Steps[most].Place, shares[most], shares,
            widths, Narrowest(places, widths));
    }

    /// <summary>How wide the ground is across a way at its <paramref name="index"/>th location: the location
    /// itself and every column beside it, out to <see cref="Radius"/> blocks on either side square to the way's
    /// heading, while each holds ground within a step (<see cref="Walk.FreeRise"/>) of the column before it, so a
    /// hillside beside the way is room and a ledge, a drop or a wall is not. Void a player may build over
    /// counts as ground, since the way there is as wide as the player builds it.</summary>
    public static int Across(IReadOnlyList<WalkPlace> places, int index, WalkGround ground)
    {
        var place = places[index];
        var behind = places[Math.Max(0, index - 2)];
        var ahead = places[Math.Min(places.Count - 1, index + 2)];
        var (headX, headZ) = (Math.Sign(ahead.X - behind.X), Math.Sign(ahead.Z - behind.Z));
        if (headX == 0 && headZ == 0) return 1;
        var width = 1;
        foreach (var side in new[] { 1, -1 })
        {
            var height = place.Y;
            for (var reach = 1; reach <= Radius; reach++)
            {
                var cell = (place.X - headZ * side * reach, place.Z + headX * side * reach);
                if (!ground.Stacks.TryGetValue(cell, out var floors)) break;
                var next = floors.Where(floor => Math.Abs(floor.Y - height) <= Walk.FreeRise)
                    .Select(floor => (int?)floor.Y).MinBy(y => Math.Abs(y!.Value - height));
                if (next is not { } stood) break;
                height = stood;
                width++;
            }
        }
        return width;
    }

    /// <summary>The run of <see cref="WalkGrade.Span"/> locations whose widest point is the narrowest; the whole
    /// way where it is shorter.</summary>
    public static WayNarrow Narrowest(IReadOnlyList<WalkPlace> places, IReadOnlyList<int> widths)
    {
        var span = Math.Min(WalkGrade.Span, places.Count);
        var (best, start) = (int.MaxValue, 0);
        for (var i = 0; i + span <= places.Count; i++)
        {
            var widest = 0;
            for (var j = i; j < i + span; j++) widest = Math.Max(widest, widths[j]);
            if (widest < best) (best, start) = (widest, i);
        }
        return new WayNarrow(best, places[start], places[start + span - 1]);
    }

    /// <summary>The crowding of a goal and of every way to it as lines of text, each naming the build step whose
    /// blocks crowd the goal most.</summary>
    public static IEnumerable<string> Describe(Crowd? goal, GoalRise? rise, IReadOnlyList<WayCrowding> ways,
        Func<int, int, int, string?> causeAt)
    {
        if (rise is not null)
            yield return $"  ground within {Radius} blocks of the box lies {rise.Rise} under the seat (median), "
                         + $"{Percent(rise.Falls)} of {rise.Columns} columns {Fall} or more under it, "
                         + $"{Percent(rise.Void)} void, {rise.Platform} columns within a step of it";
        if (goal is not null)
            yield return $"  within {Radius} blocks of the box: {Percent(goal.Share)} of {goal.Space} blocks of space "
                         + "hold a block"
                         + (GoalSight.MostlyBy(causeAt, goal.Blocks) is { } most
                             ? $", mostly by {most.Step}, such as ({most.Block.X}, {most.Block.Y}, {most.Block.Z})"
                             : "");
        foreach (var way in ways)
            yield return $"  team '{way.Team}' way crowded {Percent(way.Mean)} on average, most at "
                         + $"({way.Most.X}, {way.Most.Y}, {way.Most.Z}) with {Percent(way.MostShare)}; "
                         + $"narrowest {way.Narrow.Width} blocks across over {WalkGrade.Span} locations from "
                         + $"({way.Narrow.From.X}, {way.Narrow.From.Y}, {way.Narrow.From.Z}) to "
                         + $"({way.Narrow.To.X}, {way.Narrow.To.Y}, {way.Narrow.To.Z})";
    }

    private static string Percent(double share) => $"{Math.Round(share * 100)} percent";
}
