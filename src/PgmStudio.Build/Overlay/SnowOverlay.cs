using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Overlay;

/// <summary>The snow of a map, one overlay for each theme that states a <see cref="SnowFall"/> and each of its images.</summary>
public static class SnowOverlay
{
    private const int WholeBlock = 8;

    private static readonly BlockMask OnDryGround = new(
        [.. BlockGroups.Named(BlockGroups.Water)!.Blocks, .. BlockGroups.Named(BlockGroups.Lava)!.Blocks, (Blocks.Air, null)], Side: MaskSides.Below, Not: true);

    private static readonly IReadOnlyList<Mask> OnBareGround =
        [new OwnerMask([.. PieceKinds.OfTheGround, PieceKinds.Enclosure], Below: true), new OwnerMask([null])];

    /// <summary>The snow of each piece on the ground nothing stands on and no path crosses.</summary>
    /// <param name="site">The site, its props placed.</param>
    /// <param name="pieces">The snow of each theme on each image.</param>
    public static IEnumerable<GroundCover> Of(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var (ground, paint) = (OpenGround(site), (MapPaint)pieces[0].Settings!);
        var painted = ground.ToDictionary(column => column.Key, column => paint.Over(LayerAt(site, column.Key, column.Value), column.Key.X, column.Key.Z));
        var depths = SnowDepths.Of(ground, cell => painted[cell].Theme.Snow).ToLookup(column => (painted[column.Key].Name, painted[column.Key].Image));
        return pieces.Select(piece => Of(piece, ground, depths[(piece.Id.Unit, piece.Id.Image)].Where(column => site.Log.PathsAt(column.Key.X, column.Key.Z).Count == 0).ToDictionary()) with { Masks = OnBareGround });
    }

    /// <summary>Snow of the given eighths of a block on each column of <paramref name="depths"/>.</summary>
    public static GroundCover Of(Piece piece, IReadOnlyDictionary<Column, int> ground, IReadOnlyDictionary<Column, int> depths) =>
        new(piece, depths.Keys, ground, [new([OnDryGround], position => Drift(depths[position.Cell]))]);

    private static List<BlockState> Drift(int eighths) =>
    [
        .. Enumerable.Repeat(new BlockState(Blocks.SnowBlock, 0), eighths / WholeBlock),
        .. eighths % WholeBlock is var part and > 0 ? new[] { new BlockState(Blocks.SnowLayer, part - 1) } : [],
    ];

    private static string? LayerAt(BuildSite site, Column cell, int top)
    {
        foreach (var (layer, tops) in site.Terrain.SurfaceByLayer)
            if (tops.TryGetValue(cell, out var at) && at == top) return layer;
        return null;
    }

    private static IReadOnlyDictionary<Column, int> OpenGround(BuildSite site)
    {
        var terrain = site.Terrain;
        if (site.Enclosures.Count == 0) return terrain.Ground;
        var open = new Dictionary<Column, int>(terrain.Ground);
        foreach (var layer in site.Enclosures.SelectMany(enclosure => enclosure.Layers).Distinct(StringComparer.Ordinal))
            if (terrain.SurfaceByLayer.TryGetValue(layer, out var tops))
                foreach (var (cell, top) in tops)
                    if (terrain.SurfaceTop.TryGetValue(cell, out var highest) && highest == top) open[cell] = top;
        return open;
    }
}
