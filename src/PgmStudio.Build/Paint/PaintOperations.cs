using PgmStudio.Build.Painting;
using PgmStudio.Build.Reading;

namespace PgmStudio.Build.Paint;

/// <summary>Builds the paint of a map.</summary>
public static class PaintOperations
{
    /// <summary>Paints every layer with all themes at once, a room's foundation as part of its ground.</summary>
    public static void Themes(BuildSite site, MapPaint paint) =>
        TerrainPainter.Paint(site.World, site.Log, OverPlinths(site.Terrain.SurfaceByLayer, site.Plinths), paint.At,
            TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent, site.Ground.ThingLayers, site.Ground.ThingImages),
            site.Map.Fold.Canonical, site.Terrain.FloorByLayer, site.Ground.ThingLayers, site.Ground.Moves);

    /// <summary>Gives every column of every chunk its biome, the same on every side of the symmetry.</summary>
    public static void Biome(BuildSite site, BiomeField field) => BiomeScope.Paint(site.World, field, site.Map.Fold.Canonical);

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> OverPlinths(
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> byLayer,
        Dictionary<(int X, int Z), int> plinths)
    {
        if (plinths.Count == 0) return byLayer;
        var painted = new Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>>(byLayer.Count);
        foreach (var (layer, tops) in byLayer)
        {
            Dictionary<(int X, int Z), int>? raised = null;
            foreach (var (cell, top) in plinths)
                if (tops.TryGetValue(cell, out var held) && held < top)
                    (raised ??= new Dictionary<(int X, int Z), int>(tops))[cell] = top;
            painted[layer] = raised ?? tops;
        }
        return painted;
    }
}
