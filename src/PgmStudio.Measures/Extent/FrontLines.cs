using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>One front line, and how much of the island's side it takes.</summary>
/// <param name="Region">The front line.</param>
/// <param name="Width">How far it reaches along one axis, in blocks.</param>
/// <param name="Side">The side most of it faces.</param>
/// <param name="Front">The blocks of front line on that side of the island.</param>
/// <param name="Open">The blocks of that side of the island that face no ground.</param>
public sealed record FrontLine(BoardRegion Region, int Width, Side Side, int Front, int Open);

/// <summary>Reads the front lines of the board reading.</summary>
public static class FrontLines
{
    /// <summary>Every front line that is no image of an earlier one, or null where the space holds no board reading.</summary>
    public static IReadOnlyList<FrontLine>? Of(Space space) =>
        RegionCount.Of(space, BoardRegions.FrontLine) is { } fronts ? space.Once(nameof(FrontLines), () => (IReadOnlyList<FrontLine>)
            [.. RegionCount.Authored(space, fronts).Select(front => Read(space, front, fronts))]) : null;

    private static FrontLine Read(Space space, BoardRegion front, IReadOnlyList<BoardRegion> fronts)
    {
        var side = front.Edges.GroupBy(edge => edge.Side).MaxBy(edges => edges.Count())!.Key;
        var island = RegionCount.Of(space, BoardRegions.Island)!.First(island => island.Columns.Overlaps(front.Columns)).Columns;
        return new FrontLine(front, RegionWidth.Reach(front.Edges), side,
            fronts.SelectMany(other => other.Edges).Distinct().Count(edge => edge.Side == side && island.Contains(edge.Inside)),
            BlockEdge.Leaving(island, island.Contains).Count(edge => edge.Side == side));
    }
}
