using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Sketch;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Overlay;

/// <summary>Builds the snow of a map.</summary>
public static class SnowOperations
{
    /// <summary>Lays the snow of all themes at once on ground that nothing stands on.</summary>
    public static void Snow(BuildSite site, MapPaint paint)
    {
        var (log, ground) = (site.Log, OpenGround(site));
        SnowCover.Lay(site.World, log, ground, (x, z) => paint.At(LayerAt(site, ground, x, z), x, z),
            (x, z) => ground.TryGetValue((x, z), out var top) && log.BlockAt(x, top, z) is null
                      && log.BlockAt(x, top - 1, z) is { Piece: { OfTheGround: true } or { Kind: PieceKinds.Enclosure } });
    }

    private static string LayerAt(BuildSite site, IReadOnlyDictionary<(int X, int Z), int> ground, int x, int z)
    {
        if (ground.TryGetValue((x, z), out var top))
            foreach (var (layer, tops) in site.Terrain.SurfaceByLayer)
                if (tops.TryGetValue((x, z), out var at) && at == top) return layer;
        return SketchLayer.GroundId;
    }

    private static IReadOnlyDictionary<(int X, int Z), int> OpenGround(BuildSite site)
    {
        var terrain = site.Terrain;
        if (site.Enclosures.Count == 0) return terrain.Ground;
        var open = new Dictionary<(int X, int Z), int>(terrain.Ground);
        foreach (var layer in site.Enclosures.SelectMany(enclosure => enclosure.Layers).Distinct(StringComparer.Ordinal))
            if (terrain.SurfaceByLayer.TryGetValue(layer, out var tops))
                foreach (var (cell, top) in tops)
                    if (terrain.SurfaceTop.TryGetValue(cell, out var highest) && highest == top) open[cell] = top;
        return open;
    }
}
