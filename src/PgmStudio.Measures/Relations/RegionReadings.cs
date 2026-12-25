using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class RegionReadings
{
    internal static IEnumerable<Reading>? Count(Space space, Subject subject, Other? against, int broken)
    {
        var word = against!.Word;
        if (against.Whose == Whose.Each)
            return RegionCount.ByTeam(space, word) is { } teams && teams.Any(team => team.Regions.Count > 0)
                ? teams.Select(team => Counted(space, word, team.Regions, $"{team.Team} has") with { Subject = new Subject(SubjectKind.Region, word, team.Team) }) : null;
        if (RegionCount.Of(space, word) is not { } regions) return null;
        if (against.Whose == Whose.Shared) return [Counted(space, word, [.. regions.Where(region => region.Team is null)], "the teams share")];
        return regions.Count > 0 ? [Counted(space, word, regions, "the map has")] : null;
    }

    internal static IEnumerable<Reading>? Corners(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Board?.FirstOrDefault(region => region.Subject == subject) is not { } own) return ZoneReadings.Corners(space, subject, against, broken);
        var met = space.Board.Where(other => other.Word == against!.Word && other.Number > own.Number && ShapeRelation.Of(own.Columns, other.Columns).Contact == ShapeContact.Corner).ToList();
        var at = met.Select(other => own.Columns.First(column => column.Beside(Neighbours.Eight).Any(other.Columns.Contains))).ToList();
        return [new(Value: met.Count, Where: [.. at.Select(space.OverGround)], Against: met.FirstOrDefault()?.Subject,
            Says: $"it meets {string.Join(" and ", met.Zip(at, (other, column) => $"{other.Subject} at ({column.X}, {column.Z})"))} at a corner only")];
    }

    /// <summary>The middle zone's gap to each room <paramref name="against"/> names, or null for a spawn's room.</summary>
    internal static IEnumerable<Reading>? MiddleOffRooms(Space space, Other against) =>
        NamesGoals(space, against) && space.Named(Subject.Region(BoardRegions.MiddleZone)).ToList() is { Count: > 0 } zones
            ? zones.SelectMany(zone => OffRooms(space, zone, against) ?? []) : null;

    private static bool NamesGoals(Space space, Other against) =>
        space.Stood.Any(place => place.Role == PlayRole.Goal && against.Subjects.Any(room => room.Word == place.Word));

    private static IEnumerable<Reading>? OffRooms(Space space, Subject subject, Other against)
    {
        if (space.Board!.FirstOrDefault(region => region.Subject == subject) is not { } own) return null;
        return StatedRoom.All(space).Where(room => room.Word == against.Word).Select(room => (Room: room, ShapeRelation.Of(own.Columns, room.Columns).Gap))
            .Select(near => new Reading(Value: near.Gap, Where: [.. near.Room.Columns.Select(space.OverGround)], Subject: Subject.Region(near.Room.Id),
                Says: $"{own.Subject} comes {Wording.Count(near.Gap, "block")} from the room of '{near.Room.Id}'"));
    }

    internal static IEnumerable<Reading>? Teams(Space space, Subject subject, Other? against, int broken) =>
        space.Teams.Count > 0 ? [new(Value: space.Teams.Count, Says: $"{space.Teams.Count} teams")] : null;

    internal static IEnumerable<Reading>? WidestFrontLine(Space space, Subject subject, Other? against, int broken) =>
        space.Stated is { Wools: null or { Count: 0 } } and ({ Destroyables.Count: > 0 } or { Cores.Count: > 0 }) ? null
        : Found(space, RegionWidth.Widest(space, BoardRegions.FrontLine));

    internal static IEnumerable<Reading>? FrontLineWidth(Space space, Subject subject, Other? against, int broken) =>
        FrontLines.Of(space)?.Where(front => front.Width >= front.Faced).ToList() is { Count: > 0 } fronts ? fronts.Select(front =>
            Region(space, front.Region, front.Width, front.Region.Columns, $"{front.Region.Subject} is {front.Width} blocks wide")) : null;

    internal static IEnumerable<Reading>? FrontLineShare(Space space, Subject subject, Other? against, int broken) =>
        FrontLines.Of(space)?.Where(front => front.Front >= LeastFront).ToList() is { Count: > 0 } fronts ? fronts.Select(front =>
            Region(space, front.Region, Math.Round((double)front.Front / front.Open, 3), front.Region.Columns,
                $"front lines take {front.Front} of the {front.Open} open blocks on the {front.Side.Word()} side of the island of {front.Region.Subject}")) : null;

    internal static IEnumerable<Reading>? HoleWidth(Space space, Subject subject, Other? against, int broken) =>
        HoleWidths.Narrowest(space) is { Count: > 0 } holes ? holes.Select(hole =>
            Region(space, hole.Hole, hole.Way.Count, hole.Way, $"{hole.Hole.Subject} is {hole.Way.Count} blocks across at its narrowest")) : null;

    internal static IEnumerable<Reading>? Closest(Space space, Subject subject, Other? against, int broken) =>
        Walks(space, subject, against)?.Select(team => Way(space, team.MinBy(way => way.Blocks)!, against!));

    internal static IEnumerable<Reading>? Farthest(Space space, Subject subject, Other? against, int broken) =>
        Walks(space, subject, against)?.Select(team => Way(space, team.MaxBy(way => way.Blocks)!, against!));

    internal static IEnumerable<Reading>? Apart(Space space, Subject subject, Other? against, int broken) =>
        Spread(space, Walks(space, subject, against)?.Select(team => team.Select(way => (way.From, way.Blocks))), $"the walking distance to the {against}");

    internal static IEnumerable<Reading>? PastTheCrossing(Space space, Subject subject, Other? against, int broken) =>
        BoardWays.To(space, subject.Word!, BoardRegions.Crossing) is not { } crossing ? null
        : Spread(space, Walks(space, subject, against)?.Select(team => team.Join(crossing, way => way.From, way => way.From, (way, front) => (way.From, way.Blocks - front.Blocks))),
            $"the walking distance to the {against} less that to the crossing");

    internal static IEnumerable<Reading>? OffEveryWay(Space space, Subject subject, Other? against, int broken) =>
        WayGround.Off(space) is not var (off, ground) ? null
        : [new(Value: (double)off.Count / ground, Where: [.. off.Select(space.OverGround)], Says: $"{off.Count} of {ground} columns of ground lie on no way between two spawns or goals")];

    internal static IEnumerable<Reading>? EnemyWay(Space space, Subject subject, Other? against, int broken) =>
        WayGround.Shared(space, subject.Word!)?.Where(way => way.Defence.Count > 0).ToList() is not { Count: > 0 } ways ? null
        : [new(Value: ways.Average(way => (double)way.Shared.Count / way.Defence.Count),
            Where: [.. ways.SelectMany(way => way.Shared).Distinct().Select(space.OverGroundOfCell)],
            Says: $"the attackers walk on {string.Join(" and ", ways.Select(way => $"{way.Shared.Count * 100 / way.Defence.Count} percent of the defenders' way to '{way.Goal.Id}'"))}")];

    private static IEnumerable<IGrouping<string, BoardWay>>? Walks(Space space, Subject subject, Other? against) =>
        BoardWays.To(space, subject.Word!, against!.Word) is { Count: > 0 } ways ? ways.GroupBy(way => way.From.Team, StringComparer.OrdinalIgnoreCase) : null;

    private static Reading Way(Space space, BoardWay way, Other to) =>
        new(Value: way.Blocks, Where: [space.OverGround(way.End)], Says: $"the walking distance from '{way.From.Id}' to the {to} is {way.Blocks} blocks", Subject: Subject.Region(way.From.Id));

    private static IEnumerable<Reading>? Spread(Space space, IEnumerable<IEnumerable<(Seated From, int Blocks)>>? teams, string what) =>
        teams?.Select(team => team.OrderBy(way => way.Blocks).ToList()).Where(team => team.Count > 1).ToList() is not { Count: > 0 } several ? null
        : several.Select(team => (Near: team[0], Far: team[^1])).Select(team => new Reading(Value: team.Far.Blocks - team.Near.Blocks,
            Where: [space.OverGroundOfCell(team.Near.From.Seat.Cell), space.OverGroundOfCell(team.Far.From.Seat.Cell)],
            Says: $"{what} is {team.Far.Blocks - team.Near.Blocks} blocks longer from '{team.Far.From.Id}' than from '{team.Near.From.Id}'", Subject: Subject.Region(team.Far.From.Id)));

    internal static IEnumerable<Reading>? ZoneWidth(Space space, Subject subject, Other? against, int broken) =>
        StatedZones.Across(space) is { Count: > 0 } zones ? zones.Select(zone => Stated(space, zone.Area.Id, zone.Across, zone.Area.Columns(),
            $"{(zone.Water ? "water lane" : "build region")} '{zone.Area.Id}' is {zone.Across} blocks across its shorter side")) : null;

    internal static IEnumerable<Reading>? PastTheLand(Space space, Subject subject, Other? against, int broken) =>
        ZoneOverhang.Of(space) is { Count: > 0 } zones ? zones.Select(zone => new Reading(Value: zone.Blocks,
            Where: [.. (zone.Past.IsEmpty ? zone.Zone : zone.Past).Select(space.OverGround)], Subject: ZoneAt(space, zone.Zone),
            Says: zone.Blocks == 0 ? "it ends with the land it touches"
                : $"{Wording.Count(zone.Blocks, "block")} of it lie past the land it touches, from ({zone.Past.Bounds.MinX}, {zone.Past.Bounds.MinZ}) to ({zone.Past.Bounds.LastX}, {zone.Past.Bounds.LastZ})")) : null;

    private static Subject ZoneAt(Space space, Columns zone) =>
        space.Stated.Build!.Areas.FirstOrDefault(area => area.Columns().Overlaps(zone)) is { } area ? Subject.Region(area.Id) : Subject.Map;

    internal static IEnumerable<Reading>? GapTowardFront(Space space, Subject subject, Other? against, int broken) => RoomGap(space, subject, towardFront: true);

    internal static IEnumerable<Reading>? GapTowardHome(Space space, Subject subject, Other? against, int broken) => RoomGap(space, subject, towardFront: false);

    private static IEnumerable<Reading>? RoomGap(Space space, Subject subject, bool towardFront) =>
        RoomGaps.Of(space, subject.Word!, towardFront) is { Count: > 0 } gaps ? gaps.Select(gap => Stated(space, gap.Room.Id, gap.Over.Count, gap.Over,
            $"the gap at the room of '{gap.Room.Id}' is {Wording.Count(gap.Over.Count, "block")} wide at ({gap.Over.Middle.X}, {gap.Over.Middle.Z})")) : null;

    internal static IEnumerable<Reading>? WallMouth(Space space, Subject subject, Other? against, int broken) =>
        WallMouths.Of(space) is { Count: > 0 } walls ? walls.Select(wall => Stated(space, wall.Wall.Id, wall.Blocks, wall.Band,
            $"approach wall '{wall.Wall.Id}' closes a way {wall.Blocks} blocks wide")) : null;

    internal static IEnumerable<Reading>? TeamGap(Space space, Subject subject, Other? against, int broken) =>
        space is { Teams.Count: 2, Stated.Wools.Count: > 0 } ? Gaps(space, teams: true) : null;

    internal static IEnumerable<Reading>? Hop(Space space, Subject subject, Other? against, int broken) => Gaps(space, teams: false);

    internal static IEnumerable<Reading>? NarrowestLane(Space space, Subject subject, Other? against, int broken) =>
        LaneSizes.Of(space)?.Where(size => size.Width is not null).MinBy(size => size.Width) is { } lane
            ? [new(Value: lane.Width, Where: [.. lane.Narrowest.Select(space.OverGround)], Says: $"{lane.Lane.Subject} is {Math.Round(lane.Width!.Value, 1)} blocks wide at its narrowest", Subject: lane.Lane.Subject)]
            : null;

    internal static IEnumerable<Reading>? LongestLane(Space space, Subject subject, Other? against, int broken) =>
        LaneSizes.Of(space)?.MaxBy(size => size.Length) is { } lane
            ? [new(Value: lane.Length, Where: [.. lane.Lane.Columns.Select(space.OverGround)], Says: $"{lane.Lane.Subject} is {lane.Length} blocks long", Subject: lane.Lane.Subject)]
            : null;

    internal static IEnumerable<Reading>? MiddleAcross(Space space, Subject subject, Other? against, int broken) =>
        RegionWidth.MiddleZone(space) is { } middle ? [Middle(space, middle.Across, "wide")] : null;

    internal static IEnumerable<Reading>? MiddleAlong(Space space, Subject subject, Other? against, int broken) =>
        RegionWidth.MiddleZone(space) is { } middle ? [Middle(space, middle.Along, "long from front to front")] : null;

    internal static IEnumerable<Reading>? MiddleNeeded(Space space, Subject subject, Other? against, int broken) =>
        [new(Value: RegionWidth.Needed(space.Stated.MaxPlayers), Says: $"{RegionWidth.Needed(space.Stated.MaxPlayers)} blocks for {space.Stated.MaxPlayers} players a team")];

    private const int LeastFront = 10;

    private static IEnumerable<Reading>? Gaps(Space space, bool teams) =>
        IslandGaps.Of(space)?.Where(gap => gap.Teams == teams).ToList() is { Count: > 0 } gaps ? gaps.Select(gap =>
            Region(space, gap.From, gap.Blocks, gap.Over, $"{gap.From.Subject} and {gap.To.Subject} lie {gap.Blocks} blocks apart") with { Against = gap.To.Subject }) : null;

    private static Reading Region(Space space, BoardRegion region, double value, Columns where, string says) =>
        new(Value: value, Where: [.. where.Select(space.OverGround)], Says: says, Subject: region.Subject);

    private static Reading Stated(Space space, string id, double value, Columns where, string says) =>
        new(Value: value, Where: [.. where.Select(space.OverGround)], Says: says, Subject: Subject.Region(id));

    private static Reading Middle(Space space, int blocks, string way) =>
        new(Value: blocks, Where: [.. RegionCount.Of(space, BoardRegions.MiddleZone)!.SelectMany(region => region.Columns).Select(space.OverGround)],
            Says: $"the middle zone is {blocks} blocks {way}");

    private static IEnumerable<Reading>? Found(Space space, (BoardRegion Region, int Blocks)? found) =>
        found is not var (region, blocks) ? null
        : [new(Value: blocks, Where: [.. region.Columns.Select(space.OverGround)], Says: $"{region.Subject} is {blocks} blocks wide", Subject: region.Subject)];

    private static Reading Counted(Space space, string word, IReadOnlyList<BoardRegion> regions, string whose) =>
        new(Value: RegionCount.Places(regions), Where: [.. regions.SelectMany(region => region.Columns).Distinct().Select(space.OverGround)],
            Says: $"{whose} {RegionCount.Places(regions)} of the region {word}");
}
