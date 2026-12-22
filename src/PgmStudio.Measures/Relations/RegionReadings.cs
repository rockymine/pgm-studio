namespace PgmStudio.Measures;

internal static class RegionReadings
{
    internal static IEnumerable<Reading>? Count(Space space, Subject subject, string? against, int broken) =>
        RegionCount.Of(space, against!) is { } regions ? [Counted(space, against!, regions, "the map has")] : null;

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

    private static Reading Counted(Space space, string word, IReadOnlyList<BoardRegion> regions, string whose) =>
        new(Value: RegionCount.Places(regions), Where: [.. regions.SelectMany(region => region.Columns).Distinct().Select(space.TopOf)],
            Says: $"{whose} {RegionCount.Places(regions)} of the region {word}");
}
