using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>How many regions of a word the board reading names.</summary>
public static class RegionCount
{
    /// <summary>The regions of <paramref name="word"/>, or null where the space holds no board reading.</summary>
    public static IReadOnlyList<BoardRegion>? Of(Space space, string word) =>
        space.Board is { } board ? [.. board.Where(region => region.Word == word)] : null;

    /// <summary>The columns of every island together, or null where the space holds no board reading.</summary>
    public static Columns? Land(Space space) => Of(space, BoardRegions.Island) is { } islands
        ? space.Once(nameof(Land), () => islands.Aggregate(Columns.Empty, (all, island) => all.Union(island.Columns))) : null;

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

    /// <summary>The regions that are no image of an earlier one under the symmetry of the map.</summary>
    public static IReadOnlyList<BoardRegion> Authored(Space space, IReadOnlyList<BoardRegion> regions) =>
        space.Mirror is not { } mirror ? regions
        : [.. regions.Where((region, index) => !regions.Take(index).Any(earlier =>
            Enumerable.Range(1, mirror.Order - 1).Any(step => mirror.Carries(region.Columns, earlier.Columns, step))))];
}
