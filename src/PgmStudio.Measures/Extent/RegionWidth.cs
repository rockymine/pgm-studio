using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>How wide and how long the regions of the board reading lie, in blocks.</summary>
public static class RegionWidth
{
    /// <summary>The region of <paramref name="word"/> whose edges reach farthest along one axis, or null where there is none.</summary>
    public static (BoardRegion Region, int Blocks)? Widest(Space space, string word) =>
        Measured(space, word, region => Reach(region.Edges)) is { Count: > 0 } found ? found.MaxBy(entry => entry.Blocks) : null;

    /// <summary>How far the middle zone reaches across the fronts and from front to front, or null where there is none.</summary>
    public static (int Across, int Along)? MiddleZone(Space space)
    {
        if (RegionCount.Of(space, BoardRegions.MiddleZone) is not [var zone, ..]) return null;
        var local = Frame.OfFold((space.Mirror ?? Fold.None).Mode).ToLocal(zone.Columns.Bounds);
        return (local.Width, local.Depth);
    }

    /// <summary>How wide the middle zone has to be across the fronts for <paramref name="players"/> a team.</summary>
    public static int Needed(int players) => SizeBands.Of(players) switch
    {
        SizeBands.Nano => 24,
        SizeBands.Micro => 32,
        SizeBands.Milli => 40,
        _ => 48,
    };

    private static List<(BoardRegion Region, int Blocks)> Measured(Space space, string word, Func<BoardRegion, int> blocks) =>
        [.. (RegionCount.Of(space, word) ?? []).Where(region => region.Edges.Count > 0).Select(region => (region, blocks(region)))];

    /// <summary>How far <paramref name="edges"/> reach along one axis, in blocks.</summary>
    public static int Reach(IEnumerable<BlockEdge> edges) =>
        Columns.Of(edges.SelectMany(edge => new Column[]
        {
            new(Math.Max(edge.Inside.X, edge.Outside.X), Math.Max(edge.Inside.Z, edge.Outside.Z)),
            new(Math.Min(edge.Inside.X, edge.Outside.X) + 1, Math.Min(edge.Inside.Z, edge.Outside.Z) + 1),
        })).Bounds.LongSide - 1;
}
