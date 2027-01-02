using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Houses;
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
            [.. pieces.DistinctBy(piece => piece.Id.Image).OrderBy(piece => piece.Id.Image).Select(piece => piece.Placement.Frame)],
            site.Ground.Shapes);
    }

    /// <summary>Lays the paint rules one after the other, a later one over an earlier one.</summary>
    /// <param name="site">The site, its caves opened and its water standing.</param>
    /// <param name="pieces">The paint of each rule on each image.</param>
    public static void Rules(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var rules = ((PaintRules)pieces[0].Settings!).Rules;
        var depth = rules.Where(rule => rule.Target is not { Placed: true }).Select(rule => rule.Depth).DefaultIfEmpty(1).Max();
        var ground = RuledGround.Of(site, depth);
        foreach (var rule in rules)
        {
            if (rule.Target is { Placed: true } piece)
            {
                if (PiecePaint.Lay(site, rule, piece)) ground = RuledGround.Of(site, depth);
                continue;
            }
            if (rule.Biome is { } biome)
            {
                site.BiomeRules.Add(rule);
                site.BiomeGround.UnionWith(ground.Cells);
                foreach (var column in ground.Taking(rule))
                {
                    site.RuledBiomes[column] = biome.At(ground.SampleFor(rule, column));
                    site.BiomeTaken.Add(rule.Id);
                }
            }
            if (rule.Material is null && rule.Pattern is null) continue;
            var laid = rule.Target is { } hall ? OnParts(site, rule, hall, depth) : ground.Laid(rule);
            if (rule.Target is { } named && laid.Count == 0)
                site.Answers.Add(new Finding(SketchRules.DrawsNothing,
                    $"paint rule '{rule.Id}' paints nothing: hall '{named.Id}' has no block it can lay", Severity.Complaint, Subjects: [rule.Id]));
            if (rule.Pattern is { } pattern && laid.Count == 0)
                site.Answers.Add(new Finding(SketchRules.DrawsNothing,
                    $"paint rule '{rule.Id}' paints nothing: its recipe, {pattern.Width} wide and {pattern.Courses} high, "
                        + (pattern.Cut ? "reaches no wall" : "fits whole on no wall"), Severity.Complaint, Subjects: [rule.Id]));
            if (rule.Label is not null) Label(site, rule, pieces, ground, laid);
            foreach (var image in laid)
                Commit.Write(site.World, site.Log, BuildOperations.Paint, rule.PieceOn(image.Key), [],
                    [(rule.Part, [.. image.Select(block => Lies(site.World, block))])]);
            if (laid.Any(image => image.Any(block => block.Id == Blocks.Air || Blocks.Is(block.Id, BlockTag.Liquid)))) ground = RuledGround.Of(site, depth);
        }
    }

    private static ILookup<int, LaidBlock> OnParts(BuildSite site, PaintRule rule, PaintTarget hall, int depth) =>
        hall.Parts!.SelectMany(part => RuledGround.Of(site, (hall.Id, [part]), depth).Laid(rule with { Outlined = true }))
            .SelectMany(image => image.Select(block => (Image: image.Key, Block: block)))
            .DistinctBy(entry => (entry.Block.X, entry.Block.Y, entry.Block.Z))
            .ToLookup(entry => entry.Image, entry => entry.Block);

    /// <summary>Gives every column its biome, a paint rule's over the map's.</summary>
    /// <param name="site">The site.</param>
    /// <param name="pieces">The one biome piece of the map.</param>
    public static void Biome(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var (field, sampleOf) = ((BiomeField)pieces[0].Settings!, site.Around.SampleOf);
        TintColumnsWithoutGround(site);
        foreach (var rule in site.BiomeRules.Where(rule => !site.BiomeTaken.Contains(rule.Id)))
            site.Answers.Add(new Finding(SketchRules.DrawsNothing,
                $"paint rule '{rule.Id}' gives no column its biome", Severity.Complaint, Subjects: [rule.Id]));
        Commit.Tint(site.World, site.Log, pieces[0].Id, site.World.Columns, column =>
            site.RuledBiomes.TryGetValue(column, out var ruled) ? ruled : field.At(sampleOf(column.X, column.Z)));
    }

    private static void TintColumnsWithoutGround(BuildSite site)
    {
        if (site.BiomeRules.Count == 0) return;
        var around = site.Around;
        var images = site.Map.Options.Paint.Images;
        var opened = new Dictionary<Turn, List<(string Id, BiomeField Field, IReadOnlyList<Mask> Masks)>>();
        foreach (var column in site.World.Columns.Where(column => !site.BiomeGround.Contains(column)))
        {
            var sample = around.SampleOf(column.X, column.Z);
            var position = new MaskPosition(column, sample, 0, Around: around).At(0);
            var turn = images.Count > 1 ? Facing.Across(images, sample, column, images[0].Turn) : Turn.None;
            if (!opened.TryGetValue(turn, out var rules))
                opened[turn] = rules = [.. site.BiomeRules.Select(rule => (rule.Id, rule.Biome!, Mask.ForTurn(rule.Masks, turn, around)))];
            foreach (var rule in rules)
            {
                if (!Mask.AllHold(rule.Masks, in position)) continue;
                site.RuledBiomes[column] = rule.Field.At(sample);
                site.BiomeTaken.Add(rule.Id);
            }
        }
    }

    private static void Label(BuildSite site, PaintRule rule, IReadOnlyList<Piece> pieces, RuledGround ground, ILookup<int, LaidBlock> laid)
    {
        var wanted = ground.Wanted(rule, laid, site.Terrain.Ground);
        foreach (var piece in pieces.Where(piece => piece.Id == rule.PieceOn(piece.Id.Image)))
        {
            if (piece.Shape is not null) site.Log.List(piece);
            site.Placed.Stamps.Add(new StatedPiece(piece.Id, [.. wanted[piece.Id.Image]]));
            site.Placed.Cover(piece, [.. laid[piece.Id.Image].Select(block => new Column(block.X, block.Z)).Distinct()]);
        }
    }

    private static LaidBlock Lies(VoxelWorld world, LaidBlock block) =>
        Blocks.Is(block.Id, block.Data, BlockTag.Surfacing) && Cover.Above(world, block.X, block.Y, block.Z, within: 1).Until?.Is(BlockTag.Liquid) == true
            ? SoilOperations.Covered(world, block.X, block.Y, block.Z, byFluid: true) : block;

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
