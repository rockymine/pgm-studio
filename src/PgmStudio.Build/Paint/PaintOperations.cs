using PgmStudio.Build.Change;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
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
        TerrainPainter.Paint(site.World, site.Log, OverRooms(site), paint.At,
            TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent, site.Ground.PieceLayers, site.Ground.PieceImages),
            site.Around.SampleOf, site.Terrain.FloorByLayer, site.Ground.PieceLayers, site.Ground.WholeMoves(),
            [.. pieces.DistinctBy(piece => piece.Id.Image).OrderBy(piece => piece.Id.Image).Select(piece => piece.Placement.Frame)]);
    }

    /// <summary>Lays the paint rules one after the other, a later one over an earlier one.</summary>
    /// <param name="site">The site, its caves opened and its water standing.</param>
    /// <param name="pieces">The paint of each rule on each image.</param>
    public static void Rules(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var rules = ((PaintRules)pieces[0].Settings!).Rules;
        var depth = rules.Max(rule => rule.Depth);
        var ground = RuledGround.Of(site, depth);
        foreach (var stated in rules)
        {
            var rule = stated.Water is { } water ? stated with { Masks = [.. stated.Masks, new CellsMask(Wet(site, water.Id, water.Reach))] } : stated;
            var laid = ground.Laid(rule);
            foreach (var image in laid)
                Commit.Write(site.World, site.Log, BuildOperations.Paint, new PieceId(PieceKinds.Paint, TerrainThemeScope.RuleName(rule.Id), image.Key), [],
                    [(null, [.. image.Select(block => Lies(site.World, block))])]);
            if (laid.Any(image => image.Any(block => block.Id == Blocks.Air || Blocks.Is(block.Id, BlockTag.Liquid)))) ground = RuledGround.Of(site, depth);
        }
    }

    /// <summary>Gives every column of every chunk its biome, the same on every side of the symmetry.</summary>
    /// <param name="site">The site.</param>
    /// <param name="pieces">The one biome piece of the map.</param>
    public static void Biome(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var (field, sampleOf) = ((BiomeField)pieces[0].Settings!, site.Around.SampleOf);
        Commit.Tint(site.World, site.Log, pieces[0].Id, site.World.Columns, column => field.At(sampleOf(column.X, column.Z)));
    }

    private static LaidBlock Lies(VoxelWorld world, LaidBlock block) =>
        Blocks.Is(block.Id, block.Data, BlockTag.Surfacing) && Cover.Above(world, block.X, block.Y, block.Z, within: 1).Until?.Is(BlockTag.Liquid) == true
            ? SoilOperations.Covered(world, block.X, block.Y, block.Z, byFluid: true) : block;

    private static HashSet<Column> Wet(BuildSite site, string water, double reach)
    {
        var stack = site.Map.Options.StackWater?.Columns;
        return site.Log.Every.Where(entry => entry.Held.Piece.Kind == PieceKinds.Fluid && StampParts.Within(entry.Held.Part, StampParts.Fluid)
                && (entry.Held.Piece.Unit == water || entry.Held.Piece == FluidOperations.StackWaterPiece && stack?.GetValueOrDefault(entry.Cell).Body == water))
            .SelectMany(entry => entry.Cell.Within((int)reach).CellsAlongZ().Where(near => entry.Cell.DistanceTo(near) <= reach))
            .ToHashSet();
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
