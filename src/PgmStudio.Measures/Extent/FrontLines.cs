using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>One front line, and how much of the island's side it takes.</summary>
/// <param name="Region">The front line.</param>
/// <param name="Width">How far it reaches along one axis, in blocks.</param>
/// <param name="Faced">The widest front line of another team it faces, or 0.</param>
/// <param name="Side">The side most of it faces.</param>
/// <param name="Front">The blocks of front line on that side of the island.</param>
/// <param name="Open">The blocks of that side of the island that face no ground.</param>
public sealed record FrontLine(BoardRegion Region, int Width, int Faced, Side Side, int Front, int Open);

/// <summary>Reads the front lines of the board reading.</summary>
public static class FrontLines
{
    /// <summary>The share of a front line that has to lie across from another to face it.</summary>
    public const double LeastFaced = 0.5;

    /// <summary>Every front line that is no image of an earlier one, or null where the space holds no board reading.</summary>
    public static IReadOnlyList<FrontLine>? Of(Space space) =>
        RegionCount.Of(space, BoardRegions.FrontLine) is { } fronts ? space.Once(nameof(FrontLines), () => (IReadOnlyList<FrontLine>)
            [.. RegionCount.Authored(space, fronts).Select(front => Read(space, front, fronts))]) : null;

    private static FrontLine Read(Space space, BoardRegion front, IReadOnlyList<BoardRegion> fronts)
    {
        var side = front.Edges.GroupBy(edge => edge.Side).MaxBy(edges => edges.Count())!.Key;
        var island = RegionCount.Of(space, BoardRegions.Island)!.First(island => island.Columns.Overlaps(front.Columns)).Columns;
        return new FrontLine(front, RegionWidth.Reach(front.Edges), Faced(front, side, fronts), side,
            fronts.SelectMany(other => other.Edges).Distinct().Count(edge => edge.Side == side && island.Contains(edge.Inside)),
            BlockEdge.Leaving(island, island.Contains).Count(edge => edge.Side == side));
    }

    private static int Faced(BoardRegion front, Side side, IReadOnlyList<BoardRegion> fronts)
    {
        if (front.Team is null) return 0;
        var rows = Rows(front, side);
        return fronts.Where(other => other.Team is not null && other.Team != front.Team && Ahead(other)).Select(other => RegionWidth.Reach(other.Edges)).DefaultIfEmpty().Max();

        bool Ahead(BoardRegion other)
        {
            var (from, to) = (front.Edges[0].Inside, other.Edges[0].Inside);
            return side.Lean((to.X - from.X, to.Z - from.Z)) > 0 && Rows(other, side.Opposite()).Count(rows.Contains) >= rows.Count * LeastFaced;
        }
    }

    private static HashSet<int> Rows(BoardRegion front, Side side) =>
        [.. front.Edges.Where(edge => edge.Side == side).Select(edge => side.AlongX() ? edge.Inside.X : edge.Inside.Z)];
}
