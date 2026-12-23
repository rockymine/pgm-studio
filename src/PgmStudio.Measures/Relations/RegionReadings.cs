using PgmStudio.Geom;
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
