using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

/// <summary>A goal as an eye looks for it: what it is, who defends it, and the box of blocks a player has to
/// see. For a destroyable or a core that is the box it was stamped into.</summary>
/// <param name="Kind">What it is, as a player meets it: <c>monument</c> or <c>core</c>.</param>
/// <param name="Name">The goal's own name.</param>
/// <param name="Owner">The team that defends it.</param>
/// <param name="Box">The blocks an eye has to reach.</param>
public sealed record GoalTarget(string Kind, string Name, string Owner, BlockCuboid Box);

/// <summary>One team's walk from a spawn to a goal and what the eye meets on it.</summary>
/// <param name="Team">The team whose spawn the walk starts at.</param>
/// <param name="Attacks">Whether the team attacks the goal; false where it defends it.</param>
/// <param name="From">The place the walk starts at.</param>
/// <param name="Length">How far the walk is, in blocks.</param>
/// <param name="SeenAhead">How far along the walk, as a share of its length, an eye looking where it walks
/// first sees the goal; null where it never does.</param>
/// <param name="SeenAround">How far along the walk an eye turning round first sees the goal, the earliest a
/// player who looks for it can; null where no place on the walk sees it.</param>
/// <param name="Roofed">The share of the walk's places with something solid over them.</param>
/// <param name="SkySwitches">How many times the walk passes between open sky and a roof.</param>
/// <param name="Hiders">The first block in the way of each eye on the walk before the goal is seen ahead.</param>
/// <param name="Stations">Every place of the walk in order, with what its eye sees and how crowded it is.</param>
/// <param name="Climb">The walk's steepest climb over a stretch of <see cref="WalkGrade.Span"/> blocks
/// (<see cref="WalkGrade.Steepest"/>).</param>
/// <param name="Narrowest">The walk's narrowest stretch, read off its stations' breadths
/// (<see cref="WalkGrade.Narrowest"/>).</param>
public sealed record GoalJourney(string Team, bool Attacks, WalkPlace From, int Length, double? SeenAhead,
    double? SeenAround, double Roofed, int SkySwitches, IReadOnlyList<(int X, int Y, int Z)> Hiders,
    IReadOnlyList<JourneyStation> Stations, WalkClimb? Climb, WalkNarrow? Narrowest)
{
    /// <summary>The crowded share of each station's space (<see cref="Crowding"/>), averaged over the walk.</summary>
    public double Crowded => Stations.Average(station => station.Crowded);

    /// <summary>The station whose space is the most crowded, the first of them where several are.</summary>
    public JourneyStation MostCrowded => Stations.MaxBy(station => station.Crowded)!;
}

/// <summary>One station of a walk to a goal: a place the walk stands on and what a player standing there sees
/// of the goal.</summary>
/// <param name="Place">Where the player stands.</param>
/// <param name="Along">How far along the walk the place is, as a share of its length.</param>
/// <param name="Facing">The yaw an eye looking where it walks faces, in the game's degrees.</param>
/// <param name="SeenAhead">Whether that eye sees the goal.</param>
/// <param name="SeenAround">Whether an eye turning round sees it: nothing stands between the eye and the goal.</param>
/// <param name="Roofed">Whether something solid stands over the place.</param>
/// <param name="Crowded">The crowded share of the space round the place (<see cref="Crowding.Round(WalkPlace)"/>).</param>
/// <param name="Grade">The grade of the stretch of walk ahead of the place, in degrees from level, negative where
/// it falls (<see cref="WalkGrade.Grades"/>).</param>
/// <param name="Breadth">How much ground stands across the walk at the place, in blocks (<see cref="GoalFooting.Breadth"/>).</param>
public sealed record JourneyStation(WalkPlace Place, double Along, double Facing, bool SeenAhead, bool SeenAround,
    bool Roofed, double Crowded, int Grade, int Breadth);

/// <summary>What the eye and the walk say about one goal.</summary>
/// <param name="Goal">The goal read.</param>
/// <param name="Seat">The place the walk reaches the goal at, or null where no ground stands by it.</param>
/// <param name="SkyWalk">How far a player walks from the goal to the nearest place under open sky, in blocks;
/// null where no such place is reachable.</param>
/// <param name="Around">How many places lie within <see cref="GoalSight.Reach"/> blocks' walk of the goal.</param>
/// <param name="SeenFrom">The share of those places whose eye sees the goal.</param>
/// <param name="Journeys">Every spawn's walk to the goal, attackers first.</param>
/// <param name="Hiders">The first block in the way of each eye around the goal that does not see it.</param>
/// <param name="Ways">The ways into the ground round the goal (<see cref="GoalWays"/>), widest first.</param>
/// <param name="SkyWay">The walk from the seat to the nearest place under open sky, every place with what its
/// eye sees of the goal; empty where no such place is reachable.</param>
/// <param name="Crowd">What stands in the space round the goal's box (<see cref="Crowding.Round(BlockCuboid, WalkPlace)"/>),
/// the box itself left out; null where the goal has no seat.</param>
/// <param name="Rise">How high the seat stands over the ground round the goal (<see cref="GoalFooting.Rise"/>); null
/// where the goal has no seat.</param>
public sealed record GoalRead(GoalTarget Goal, WalkPlace? Seat, int? SkyWalk, int Around, double SeenFrom,
    IReadOnlyList<GoalJourney> Journeys, IReadOnlyList<(int X, int Y, int Z)> Hiders, IReadOnlyList<GoalWay> Ways,
    IReadOnlyList<JourneyStation>? SkyWay = null, Crowd? Crowd = null, GoalRise? Rise = null)
{
    /// <summary>The block that roofs the goal's seat, or null where the seat is under open sky.</summary>
    public (int X, int Y, int Z)? Roof(WalkGround ground) =>
        Seat is { } seat && ground.ClearAbove(seat) is var clear && clear != int.MaxValue
            ? (seat.X, seat.Y + clear, seat.Z) : null;
}

/// <summary>
/// The reads of how a goal is found: the walk from it to open sky, the share of the ground around it that sees
/// it, and each team's walk to it from its spawn with the point the goal first comes into sight. Every read
/// takes the walk's ground and a predicate naming the blocks that stop an eye, so the same answer comes off a
/// built world, a scanned one and a test board.
///
/// <para>Sight is a straight line from a player's eye to the middle of the goal's box (<see cref="Sight"/>).
/// An eye looking ahead faces the place a few steps further on its walk and sees within the game's field of
/// view; an eye turning round sees in every direction. The two differ where a goal stands to one side of the
/// way to it, behind glass or across a gap.</para>
/// </summary>
public static class GoalSight
{
    /// <summary>How far round a goal the ground that should see it reaches, in blocks of walk.</summary>
    public const int Reach = 48;

    /// <summary>How many steps ahead on its walk a walking player looks.</summary>
    public const int LookAhead = 4;

    /// <summary>How far from a goal's box its seat is looked for, in blocks.</summary>
    private const int SeatSearch = 4;

    /// <summary>The way every check judges a goal by: the one placing the fewest blocks, since a player takes
    /// the stairs and the way round before building through a wall.</summary>
    public const WalkAim Judged = WalkAim.Reach;

    /// <summary>Every read of <paramref name="goal"/>. Spawns are the walk's starts: a spawn of the goal's
    /// owner defends it, every other spawn attacks it. <paramref name="aim"/> picks which way each spawn
    /// walks, and the walk out to open sky and the ground around the goal are taken by the same aim.
    /// <paramref name="stopsSight"/> names the blocks that stop an eye and <paramref name="stands"/> the blocks
    /// that stand in a player's way, which are what crowds a space.</summary>
    public static GoalRead Read(GoalTarget goal, WalkGround ground, Func<int, int, int, bool> stopsSight,
        Func<int, int, int, bool> stands, IEnumerable<NavPoint> spawns, WalkAim aim = Judged)
    {
        if (SeatOf(goal.Box, ground) is not { } seat)
            return new GoalRead(goal, null, null, 0, 0, [], [], []);

        var fieldAim = aim == WalkAim.Comfort ? WalkAim.Travel : aim;
        var field = Walk.Field(seat, ground, fieldAim);
        WalkCost? skyCost = null;
        WalkPlace? sky = null;
        var around = 0;
        var seen = 0;
        var hiders = new List<(int X, int Y, int Z)>();
        foreach (var (place, cost) in field)
        {
            if (ground.ClearAbove(place) == int.MaxValue && (skyCost is not { } best || Nearer(cost, best, fieldAim)))
                (skyCost, sky) = (cost, place);
            if (cost.Distance > Reach) continue;
            around++;
            if (Sight.FirstBlocker(Eye(place), goal.Box, stopsSight) is { } hider) hiders.Add(hider);
            else seen++;
        }
        int? skyWalk = skyCost?.Distance;

        var skyWay = sky is { } open && Walk.Between(seat, open, ground, fieldAim)
            is { } outward ? Journey(goal, false, "", outward, ground, stopsSight, stands).Stations : [];

        var journeys = new List<GoalJourney>();
        foreach (var spawn in spawns.Where(point => point.Kind == "spawn"))
            if (spawn.Seat(ground) is { } start && Walk.Between(start, seat, ground, aim) is { } path)
                journeys.Add(Journey(goal, spawn.Owner != goal.Owner, spawn.Owner, path, ground, stopsSight, stands));

        return new GoalRead(goal, seat, skyWalk, around, around == 0 ? 0 : (double)seen / around,
            [.. journeys.OrderByDescending(journey => journey.Attacks).ThenBy(journey => journey.Team, StringComparer.Ordinal)],
            hiders, GoalWays.Of(goal.Box, seat, ground), skyWay,
            Crowding.In(Crowding.Round(goal.Box, seat), stands, goal.Box), GoalFooting.Rise(goal.Box, seat, ground));
    }

    private static bool Nearer(WalkCost cost, WalkCost best, WalkAim aim) =>
        aim == WalkAim.Reach && cost.Blocks != best.Blocks ? cost.Blocks < best.Blocks : cost.Distance < best.Distance;

    /// <summary>The longest walk from a goal to open sky before the goal reads as buried, in blocks.</summary>
    public const int SkyWalkMost = 20;

    /// <summary>The least share of the ground around a goal that sees it before the goal reads as hidden.</summary>
    public const double SeenFromLeast = 0.15;

    /// <summary>The latest share of an attacking walk by which the goal is first seen ahead.</summary>
    public const double SeenAheadBy = 0.6;

    /// <summary>The least rise over the ground round a goal at which a small platform makes the goal raised.</summary>
    public const int RaisedFrom = 8;

    /// <summary>The fewest columns of ground level with a raised goal's seat that keep it from reading as raised.</summary>
    public const int PlatformLeast = 40;

    /// <summary>The findings of one goal's read: <see cref="ObjectiveRules.GoalBuried"/>,
    /// <see cref="ObjectiveRules.GoalHidden"/> and
    /// <see cref="ObjectiveRules.GoalFoundLate"/>, <see cref="ObjectiveRules.GoalRaised"/> and
    /// <see cref="ObjectiveRules.GoalUnderAThing"/>, each a complaint naming the build step whose blocks roof or hide
    /// the goal most (<paramref name="causeAt"/>). <paramref name="thingAt"/> names the thing that laid a block, or
    /// null where the ground or an enclosure laid it; without it no roof is judged by its maker. Every goal is
    /// judged by them, a monument, a core and a wool room alike; a goal <paramref name="inEnclosure"/> is not
    /// buried, since an enclosure's ways in are built for what stands in it.</summary>
    public static IEnumerable<Finding> Check(GoalRead read, WalkGround ground, Func<int, int, int, string?> causeAt,
        Func<int, int, int, string?>? thingAt = null, bool inEnclosure = false)
    {
        var goal = read.Goal;
        var named = $"the {goal.Kind} '{goal.Name}' at ({goal.Box.MinX}, {goal.Box.MinY}, {goal.Box.MinZ})";
        if (read.Seat is null) yield break;

        if (!inEnclosure && (read.SkyWalk is not { } sky || sky > SkyWalkMost))
        {
            var roof = read.Roof(ground);
            var by = roof is { } at ? Cause(causeAt, [at]) : "";
            yield return new Finding(ObjectiveRules.GoalBuried,
                (read.SkyWalk is { } walked
                    ? $"{named} is {walked} blocks of walking distance from open sky"
                    : $"{named} has no open sky within walking distance")
                + (roof is { } over ? $", roofed at ({over.X}, {over.Y}, {over.Z}){by}" : ""),
                Severity.Complaint, Subjects: [goal.Name],
                Measured: read.SkyWalk is { } measured ? new Measurement(measured, High: SkyWalkMost) : null);
        }

        if (read.Around > 0 && read.SeenFrom < SeenFromLeast)
            yield return new Finding(ObjectiveRules.GoalHidden,
                $"{named} is seen from {Percent(read.SeenFrom)} of the ground within {Reach} blocks of walking distance"
                + Cause(causeAt, read.Hiders),
                Severity.Complaint, Subjects: [goal.Name],
                Measured: new Measurement(Math.Round(read.SeenFrom, 3), Low: SeenFromLeast));

        if (thingAt is not null && read.Roof(ground) is { } cover && thingAt(cover.X, cover.Y, cover.Z) is { } thing)
            yield return new Finding(ObjectiveRules.GoalUnderAThing,
                $"{named} is roofed at ({cover.X}, {cover.Y}, {cover.Z}) by {thing}",
                Severity.Complaint, Subjects: [goal.Name]);

        if (read.Rise is { } rise && read.Seat is { } stood && rise.Rise >= RaisedFrom && rise.Platform < PlatformLeast)
            yield return new Finding(ObjectiveRules.GoalRaised,
                $"{named} stands {rise.Rise} blocks over the ground round it, with {rise.Platform} columns of ground "
                + $"within {GoalWays.Margin} blocks level with where a player stands at it"
                + Cause(causeAt, [(stood.X, stood.Y - 1, stood.Z)]),
                Severity.Complaint, Subjects: [goal.Name],
                Measured: new Measurement(rise.Platform, Low: PlatformLeast));

        foreach (var journey in read.Journeys.Where(journey => journey.Attacks))
        {
            if (journey.SeenAhead is { } ahead && ahead <= SeenAheadBy) continue;
            yield return new Finding(ObjectiveRules.GoalFoundLate,
                $"team '{journey.Team}' starting at ({journey.From.X}, {journey.From.Y}, {journey.From.Z}), "
                + $"{journey.Length} blocks of walking distance away, first sees {named} "
                + (journey.SeenAhead is { } late ? $"after {Percent(late)} of the walking distance" : "nowhere on the way")
                + Cause(causeAt, journey.Hiders),
                Severity.Complaint, Subjects: [goal.Name, journey.Team],
                Measured: new Measurement(Math.Round(journey.SeenAhead ?? 1, 3), High: SeenAheadBy));
        }
    }

    private static string Percent(double share) => $"{Math.Round(share * 100)} percent";

    /// <summary>The build step that laid most of <paramref name="blocks"/>, as a clause, or empty where none
    /// is recorded.</summary>
    private static string Cause(Func<int, int, int, string?> causeAt, IEnumerable<(int X, int Y, int Z)> blocks) =>
        MostlyBy(causeAt, blocks) is { } most
            ? $", mostly by blocks of {most.Step} such as ({most.Block.X}, {most.Block.Y}, {most.Block.Z})"
            : "";

    /// <summary>The build step that laid most of <paramref name="blocks"/>, with one of its blocks to check in
    /// game, or null where no step is recorded for any of them.</summary>
    public static (string Step, (int X, int Y, int Z) Block)? MostlyBy(Func<int, int, int, string?> causeAt,
        IEnumerable<(int X, int Y, int Z)> blocks)
    {
        var tally = blocks.Select(block => (Block: block, Step: causeAt(block.X, block.Y, block.Z)))
            .Where(entry => entry.Step is not null)
            .GroupBy(entry => entry.Step!, StringComparer.Ordinal)
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        return tally is null ? null : (tally.Key, tally.First().Block);
    }

    /// <summary>One goal's read as lines of text: the goal, the way out to open sky, the share of its locations
    /// that see it, and every team's way to it, each with the build step whose blocks roof or hide it.</summary>
    public static IEnumerable<string> Describe(GoalRead read, WalkGround ground, Func<int, int, int, string?> causeAt)
    {
        var goal = read.Goal;
        var box = goal.Box;
        yield return $"{goal.Kind} '{goal.Name}' of team '{goal.Owner}', box ({box.MinX}, {box.MinY}, {box.MinZ}) "
                     + $"to ({box.LastX}, {box.LastY}, {box.LastZ})";
        if (read.Seat is not { } seat)
        {
            yield return "  no location within 4 blocks of the box: nothing measured";
            yield break;
        }
        yield return $"  reached at ({seat.X}, {seat.Y}, {seat.Z})";

        var roof = read.Roof(ground);
        yield return "  open sky: " + (read.SkyWalk is { } sky ? $"{sky} blocks away" : "none reachable")
                     + (roof is { } over ? $"; roofed at ({over.X}, {over.Y}, {over.Z})" + By(causeAt, [over]) : "; open over it");
        yield return $"  ways in within {GoalWays.Margin} blocks of the box: {read.Ways.Count}"
                     + (read.Ways.Count == 0 ? "" : ", " + string.Join(", ", read.Ways.Select(way =>
                         $"{way.Width} wide at ({way.Middle.X}, {way.Middle.Y}, {way.Middle.Z}){(way.Bridged ? " built across" : "")}")));
        yield return $"  seen from {Percent(read.SeenFrom)} of {read.Around} locations within {Reach} blocks"
                     + Hidden(causeAt, read.Hiders);

        foreach (var journey in read.Journeys)
        {
            var from = journey.From;
            yield return $"  team '{journey.Team}' {(journey.Attacks ? "attacks" : "defends")}, {journey.Length} blocks "
                         + $"from ({from.X}, {from.Y}, {from.Z}): seen turning round {Along(journey.SeenAround)}, "
                         + $"seen ahead {Along(journey.SeenAhead)}; roofed {Percent(journey.Roofed)} of the way, "
                         + $"{journey.SkySwitches} sky switches" + "; " + WalkGrade.Describe(journey.Climb)
                         + Hidden(causeAt, journey.Hiders);
        }
    }

    private static string Along(double? share) => share is { } at ? $"at {Percent(at)}" : "never";

    private static string By(Func<int, int, int, string?> causeAt, IEnumerable<(int X, int Y, int Z)> blocks) =>
        MostlyBy(causeAt, blocks) is { } most ? $" by {most.Step}" : "";

    private static string Hidden(Func<int, int, int, string?> causeAt, IReadOnlyList<(int X, int Y, int Z)> hiders) =>
        MostlyBy(causeAt, hiders) is { } most
            ? $"; hidden mostly by {most.Step}, such as ({most.Block.X}, {most.Block.Y}, {most.Block.Z})"
            : "";

    /// <summary>The same ground with every place whose only roof is a thing held aloft (a goal's sky marker, a
    /// cloud) read as under open sky. <paramref name="aloft"/> is each column's floating span.</summary>
    public static WalkGround UnderSky(WalkGround ground,
        IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> aloft)
    {
        if (ground.Clear is not { } clear || aloft.Count == 0) return ground;
        var kept = clear.Where(entry => !(aloft.TryGetValue(entry.Key.Cell, out var span)
                                          && entry.Key.Y + entry.Value == span.Floor))
            .ToDictionary(entry => entry.Key, entry => entry.Value);
        return ground with { Clear = kept };
    }

    /// <summary>The eye of a player standing at <paramref name="place"/>.</summary>
    public static Vec3 Eye(WalkPlace place) => Sight.EyeAt(place.X, place.Y, place.Z);

    /// <summary>The place a player stands at to reach a goal: the place under or beside its box nearest the
    /// box's middle, looked for up to a few blocks out from the box and with the feet no higher than a block over
    /// the box's bottom, so the top of the goal itself is never its seat. Null where no ground stands that
    /// near.</summary>
    public static WalkPlace? SeatOf(BlockCuboid box, WalkGround ground) =>
        SeatOf(box, ground, beside: true) ?? SeatOf(box, ground, beside: false);

    /// <summary>The seat looked for beside the box only, where <paramref name="beside"/>, so the goal's own blocks
    /// do not roof it; else under it too.</summary>
    private static WalkPlace? SeatOf(BlockCuboid box, WalkGround ground, bool beside)
    {
        var middle = Sight.Middle(box);
        WalkPlace? best = null;
        var bestDistance = double.MaxValue;
        for (var x = box.MinX - SeatSearch; x <= box.LastX + SeatSearch; x++)
            for (var z = box.MinZ - SeatSearch; z <= box.LastZ + SeatSearch; z++)
            {
                if (beside && x >= box.MinX && x < box.MaxX && z >= box.MinZ && z < box.MaxZ) continue;
                if (!ground.Stacks.TryGetValue((x, z), out var places)) continue;
                foreach (var place in places)
                {
                    if (place.Y > box.MinY + 1) continue;
                    var distance = Math.Pow(place.X + 0.5 - middle.X, 2) + Math.Pow(place.Y - middle.Y, 2)
                                   + Math.Pow(place.Z + 0.5 - middle.Z, 2);
                    if (distance < bestDistance) (best, bestDistance) = (place, distance);
                }
            }
        return best;
    }

    private static GoalJourney Journey(GoalTarget goal, bool attacks, string team, WalkPath path, WalkGround ground,
        Func<int, int, int, bool> stopsSight, Func<int, int, int, bool> stands)
    {
        var places = path.Places;
        var along = Walk.Run(places, ground.BlocksPerCell);
        var grades = WalkGrade.Grades(places, ground.BlocksPerCell);
        var breadths = places.Select((_, i) => GoalFooting.Breadth(places, i, ground)).ToList();
        var total = Math.Max(along[^1], 0.01);
        var target = Sight.Middle(goal.Box);

        double? ahead = null, turned = null;
        var hiders = new List<(int X, int Y, int Z)>();
        var stations = new List<JourneyStation>(places.Count);
        var roofed = 0;
        var switches = 0;
        for (var i = 0; i < places.Count; i++)
        {
            var covered = ground.ClearAbove(places[i]) != int.MaxValue;
            if (covered) roofed++;
            if (i > 0 && covered != (ground.ClearAbove(places[i - 1]) != int.MaxValue)) switches++;

            var eye = Eye(places[i]);
            var next = places[Math.Min(i + LookAhead, places.Count - 1)];
            var facing = next == places[i] ? Heading.YawTo(eye.X, eye.Z, target.X, target.Z)
                : Heading.YawTo(eye.X, eye.Z, next.X + 0.5, next.Z + 0.5);
            var hider = Sight.FirstBlocker(eye, goal.Box, stopsSight);
            var inView = hider is null && Sight.InView(eye, target, facing);
            stations.Add(new JourneyStation(places[i], along[i] / total, facing, inView, hider is null, covered,
                Crowding.In(Crowding.Round(places[i]), stands).Share, grades[i], breadths[i]));
            if (ahead is not null) continue;

            if (hider is { } blocker) { hiders.Add(blocker); continue; }
            turned ??= along[i] / total;
            if (inView) ahead = along[i] / total;
        }

        return new GoalJourney(team, attacks, places[0], (int)Math.Round(total), ahead, turned,
            (double)roofed / places.Count, switches, hiders, stations, WalkGrade.Steepest(places, ground.BlocksPerCell),
            WalkGrade.Narrowest(places, breadths, ground.BlocksPerCell));
    }
}
