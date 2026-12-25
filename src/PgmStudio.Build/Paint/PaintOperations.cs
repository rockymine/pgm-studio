using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>Builds the paint of a map.</summary>
public static class PaintOperations
{
    /// <summary>Paints every layer with all themes at once, a room's foundation as part of its ground.</summary>
    /// <param name="site">The site, its game pieces placed.</param>
    /// <param name="pieces">The paint of each theme on each image.</param>
    public static void Themes(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var paint = (MapPaint)pieces[0].Settings!;
        if (paint.Wetted is { } wetted) paint = wetted(Wet(site));
        site.WaterRules = paint.Held;
        TerrainPainter.Paint(site.World, site.Log, OverRooms(site), paint.At,
            TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent, site.Ground.PieceLayers, site.Ground.PieceImages),
            site.Around.SampleOf, site.Terrain.FloorByLayer, site.Ground.PieceLayers, site.Ground.WholeMoves(),
            [.. pieces.DistinctBy(piece => piece.Id.Image).OrderBy(piece => piece.Id.Image).Select(piece => piece.Placement.Frame)]);
    }

    /// <summary>Gives every column of every chunk its biome, the same on every side of the symmetry.</summary>
    /// <param name="site">The site.</param>
    /// <param name="pieces">The one biome piece of the map.</param>
    public static void Biome(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var (field, sampleOf) = ((BiomeField)pieces[0].Settings!, site.Around.SampleOf);
        Commit.Tint(site.World, site.Log, pieces[0].Id, site.World.Columns, column => field.At(sampleOf(column.X, column.Z)));
    }

    private static Func<string, double, IReadOnlySet<Column>> Wet(BuildSite site)
    {
        var context = DressingContext.Of(site);
        return (water, width) =>
        {
            var columns = site.Map.Pieces.Where(piece => piece.Settings is FluidProp fluid && fluid.Id == water)
                .SelectMany(piece => FluidSite.Wet(site, context, piece, (FluidProp)piece.Settings!))
                .Concat(context.StackWater?.Columns.Where(column => column.Value.Body == water).Select(column => column.Key) ?? [])
                .SelectMany(at => at.Within((int)width).CellsAlongZ().Where(near => at.DistanceTo(near) <= width))
                .ToHashSet();
            site.Watered.UnionWith(columns);
            return columns;
        };
    }

    private static Dictionary<string, IReadOnlyDictionary<Column, int>> OverRooms(BuildSite site)
    {
        var levelled = site.Map.Pieces.Where(piece => piece.Settings is RoomSettings)
            .SelectMany(room => SiteReadings.LevelledBy(site.Terrain.SurfaceFor(((RoomSettings)room.Settings!).Layer), room)).ToList();
        return site.Terrain.SurfaceByLayer.ToDictionary(layer => layer.Key, layer =>
        {
            var tops = new Dictionary<Column, int>(layer.Value);
            foreach (var (cell, top) in levelled)
                if (tops.TryGetValue(cell, out var held) && held < top) tops[cell] = top;
            return (IReadOnlyDictionary<Column, int>)tops;
        });
    }
}
