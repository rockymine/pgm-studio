using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class RegionReadings
{
    internal static IEnumerable<Reading>? Count(Space space, Subject subject, string? against, int broken) =>
        RegionCount.Of(space, against!) is { Count: > 0 } regions ? [Counted(space, against!, regions, "the map has")] : null;

    internal static IEnumerable<Reading>? Shared(Space space, Subject subject, string? against, int broken) =>
        RegionCount.Of(space, against!) is { } regions ? [Counted(space, against!, [.. regions.Where(region => region.Team is null)], "the teams share")] : null;

    internal static IEnumerable<Reading>? OfEachTeam(Space space, Subject subject, string? against, int broken) =>
        RegionCount.ByTeam(space, against!) is { } teams && teams.Any(team => team.Regions.Count > 0)
            ? teams.Select(team => Counted(space, against!, team.Regions, $"{team.Team} has") with
            {
                Subject = new Subject(SubjectKind.Region, against, team.Team),
            })
            : null;

    internal static IEnumerable<Reading>? Teams(Space space, Subject subject, string? against, int broken) =>
        space.Teams.Count > 0 ? [new(Value: space.Teams.Count, Says: $"{space.Teams.Count} teams")] : null;

    internal static IEnumerable<Reading>? WidestFrontLine(Space space, Subject subject, string? against, int broken) =>
        space.Stated is { Wools: null or { Count: 0 } } and ({ Destroyables.Count: > 0 } or { Cores.Count: > 0 }) ? null
        : Found(space, RegionWidth.Widest(space, BoardRegions.FrontLine));

    internal static IEnumerable<Reading>? FrontLineWidth(Space space, Subject subject, string? against, int broken) =>
        FrontLines.Of(space) is { Count: > 0 } fronts ? fronts.Select(front =>
            Region(space, front.Region, front.Width, front.Region.Columns, $"{front.Region.Subject} is {front.Width} blocks wide")) : null;

    internal static IEnumerable<Reading>? FrontLineShare(Space space, Subject subject, string? against, int broken) =>
        FrontLines.Of(space)?.Where(front => front.Front >= LeastFront).ToList() is { Count: > 0 } fronts ? fronts.Select(front =>
            Region(space, front.Region, Math.Round((double)front.Front / front.Open, 3), front.Region.Columns,
                $"front lines take {front.Front} of the {front.Open} open blocks on the {front.Side.Word()} side of the island of {front.Region.Subject}")) : null;

    internal static IEnumerable<Reading>? HoleWidth(Space space, Subject subject, string? against, int broken) =>
        HoleWidths.Narrowest(space) is { Count: > 0 } holes ? holes.Select(hole =>
            Region(space, hole.Hole, hole.Way.Count, hole.Way, $"{hole.Hole.Subject} is {hole.Way.Count} blocks across at its narrowest")) : null;

    internal static IEnumerable<Reading>? ToCrossing(Space space, Subject subject, string? against, int broken) =>
        CrossingWays.From(space, against!) is { Count: > 0 } ways && ways.MinBy(way => way.Blocks) is var (id, blocks, end)
            ? [new(Value: blocks, Where: [space.TopOf(end)], Says: $"the walking distance from '{id}' to the crossing is {blocks} blocks", Subject: Subject.Region(id))]
            : null;

    internal static IEnumerable<Reading>? ZoneWidth(Space space, Subject subject, string? against, int broken) =>
        StatedZones.Across(space) is { Count: > 0 } zones ? zones.Select(zone => Stated(space, zone.Area.Id, zone.Across, zone.Area.Columns(),
            $"{(zone.Water ? "water lane" : "build region")} '{zone.Area.Id}' is {zone.Across} blocks across its shorter side")) : null;

    internal static IEnumerable<Reading>? WallMouth(Space space, Subject subject, string? against, int broken) =>
        WallMouths.Of(space) is { Count: > 0 } walls ? walls.Select(wall => Stated(space, wall.Wall.Id, wall.Blocks, wall.Band,
            $"approach wall '{wall.Wall.Id}' closes a way {wall.Blocks} blocks wide")) : null;

    internal static IEnumerable<Reading>? TeamGap(Space space, Subject subject, string? against, int broken) =>
        space is { Teams.Count: 2, Stated.Wools.Count: > 0 } ? Gaps(space, teams: true) : null;

    internal static IEnumerable<Reading>? Hop(Space space, Subject subject, string? against, int broken) => Gaps(space, teams: false);

    internal static IEnumerable<Reading>? NarrowestLane(Space space, Subject subject, string? against, int broken) =>
        LaneSizes.Of(space)?.Where(size => size.Width is not null).MinBy(size => size.Width) is { } lane
            ? [new(Value: lane.Width, Where: [.. lane.Narrowest.Select(space.TopOf)], Says: $"{lane.Lane.Subject} is {Math.Round(lane.Width!.Value, 1)} blocks wide at its narrowest", Subject: lane.Lane.Subject)]
            : null;

    internal static IEnumerable<Reading>? LongestLane(Space space, Subject subject, string? against, int broken) =>
        LaneSizes.Of(space)?.MaxBy(size => size.Length) is { } lane
            ? [new(Value: lane.Length, Where: [.. lane.Lane.Columns.Select(space.TopOf)], Says: $"{lane.Lane.Subject} is {lane.Length} blocks long", Subject: lane.Lane.Subject)]
            : null;

    internal static IEnumerable<Reading>? MiddleAcross(Space space, Subject subject, string? against, int broken) =>
        RegionWidth.MiddleZone(space) is { } middle ? [Middle(space, middle.Across, "wide")] : null;

    internal static IEnumerable<Reading>? MiddleAlong(Space space, Subject subject, string? against, int broken) =>
        RegionWidth.MiddleZone(space) is { } middle ? [Middle(space, middle.Along, "long from front to front")] : null;

    internal static IEnumerable<Reading>? MiddleNeeded(Space space, Subject subject, string? against, int broken) =>
        [new(Value: RegionWidth.Needed(space.Stated.MaxPlayers), Says: $"{RegionWidth.Needed(space.Stated.MaxPlayers)} blocks for {space.Stated.MaxPlayers} players a team")];

    private const int LeastFront = 10;

    private static IEnumerable<Reading>? Gaps(Space space, bool teams) =>
        IslandGaps.Of(space)?.Where(gap => gap.Teams == teams).ToList() is { Count: > 0 } gaps ? gaps.Select(gap =>
            Region(space, gap.From, gap.Blocks, gap.Over, $"{gap.From.Subject} and {gap.To.Subject} lie {gap.Blocks} blocks apart") with { Against = gap.To.Subject }) : null;

    private static Reading Region(Space space, BoardRegion region, double value, Columns where, string says) =>
        new(Value: value, Where: [.. where.Select(space.TopOf)], Says: says, Subject: region.Subject);

    private static Reading Stated(Space space, string id, double value, Columns where, string says) =>
        new(Value: value, Where: [.. where.Select(space.TopOf)], Says: says, Subject: Subject.Region(id));

    private static Reading Middle(Space space, int blocks, string way) =>
        new(Value: blocks, Where: [.. RegionCount.Of(space, BoardRegions.MiddleZone)!.SelectMany(region => region.Columns).Select(space.TopOf)],
            Says: $"the middle zone is {blocks} blocks {way}");

    private static IEnumerable<Reading>? Found(Space space, (BoardRegion Region, int Blocks)? found) =>
        found is not var (region, blocks) ? null
        : [new(Value: blocks, Where: [.. region.Columns.Select(space.TopOf)], Says: $"{region.Subject} is {blocks} blocks wide", Subject: region.Subject)];

    private static Reading Counted(Space space, string word, IReadOnlyList<BoardRegion> regions, string whose) =>
        new(Value: RegionCount.Places(regions), Where: [.. regions.SelectMany(region => region.Columns).Distinct().Select(space.TopOf)],
            Says: $"{whose} {RegionCount.Places(regions)} of the region {word}");
}
