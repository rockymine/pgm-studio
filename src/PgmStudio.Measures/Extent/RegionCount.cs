namespace PgmStudio.Measures;

/// <summary>How many regions of a word the board reading names.</summary>
public static class RegionCount
{
    /// <summary>The regions of <paramref name="word"/>, or null where the space holds no board reading.</summary>
    public static IReadOnlyList<BoardRegion>? Of(Space space, string word) =>
        space.Board is { } board ? [.. board.Where(region => region.Word == word)] : null;

    /// <summary>How many places <paramref name="regions"/> name, those sharing a number counted once.</summary>
    public static int Places(IEnumerable<BoardRegion> regions) => regions.Select(region => region.Number).Distinct().Count();

    /// <summary>The regions of <paramref name="word"/> each team of the map has, or null where the space holds no board reading.</summary>
    public static IReadOnlyList<(string Team, IReadOnlyList<BoardRegion> Regions)>? ByTeam(Space space, string word) =>
        Of(space, word) is not { } regions ? null
        :
        [
            .. space.Teams.Select(team => (team, (IReadOnlyList<BoardRegion>)
                [.. regions.Where(region => string.Equals(region.Team, team, StringComparison.OrdinalIgnoreCase))])),
        ];
}
