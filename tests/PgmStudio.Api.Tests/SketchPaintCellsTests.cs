using PgmStudio.Build.Place;
using System.Text.Json;
using PgmStudio.Api.Services;
using PgmStudio.Data.Features;
using PgmStudio.Minecraft;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Paint;
using PgmStudio.Build;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The sketch's terrain paint as the block-pixel payload the Blocks overlay blits.
/// <see cref="TerrainPreview.SketchPaintCells"/> runs the export's own
/// path — rasterise, build the terrain, paint through the scoped resolver — so what the overlay shows is the
/// block the export places, per cell. That is the property under test: a themed shape's own surface block
/// reaches the payload, buckets other than the surface do too, and the whole footprint is covered.
/// </summary>
public sealed class SketchPaintCellsTests
{
    private const int Grass = 2, Sandstone = 24, Quartz = 155;

    // A theme whose surface is one solid block, so a cell's block names the theme that painted it.
    private static JsonElement Surface(int id) => JsonSerializer.Deserialize<JsonElement>(
        TerrainThemeJson.Serialize(TerrainTheme.Default with
        {
            Surface = TerrainTheme.Default.Surface with { Material = new SolidMaterial(id) },
        }));

    private static SketchShape Rect(string id, double minX, double minZ, double maxX, double maxZ, string? theme) =>
        new()
        {
            Id = id, Type = "rectangle", Operation = "add",
            MinX = minX, MinZ = minZ, MaxX = maxX, MaxZ = maxZ,
            Height = 4, Floor = 0, Theme = theme,
        };

    // A non-mirroring island, so each shape paints exactly its own footprint.
    private static string Layout(Dictionary<string, JsonElement>? themes, string? mapTheme, params SketchShape[] shapes)
        => new SketchLayout
        {
            Themes = themes,
            MapTheme = mapTheme,
            Layers = [SketchLayer.Ground([.. shapes],
                [new SketchGroup { Id = "i", Mirrors = false, ShapeIds = [.. shapes.Select(s => s.Id)] }])],
        }.ToJson();

    private static IReadOnlyList<SurfaceCell> Paint(string layoutJson)
        => TerrainPreview.SketchPaintCells(layoutJson, new MapIntent()).Cells;

    [Test]
    public async Task Each_paint_rule_says_the_columns_it_lays_and_the_columns_a_later_rule_lies_over()
    {
        const string layout = """
            {"layers":[{"id":"ground","base_y":0,"layout":{
               "shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":10,"max_z":10,
                          "floor":0,"height":8}],"groups":[]}}],
             "paint":[{"id":"sand","material":{"kind":"solid","id":12}},
                      {"id":"gravel","material":{"kind":"solid","id":13}}]}
            """;

        var rules = TerrainPreview.SketchPaintCells(layout, new MapIntent()).Rules;

        await Assert.That(rules.Select(rule => (rule.Rule, rule.Columns, rule.Shadowed)))
            .IsEquivalentTo(new[] { ("sand", 0, 100), ("gravel", 100, 0) });
        var shown = rules[1].Runs;
        await Assert.That(shown.Count).IsEqualTo(10 * 3);
        await Assert.That(shown.Take(3)).IsEquivalentTo(new[] { 0, 0, 9 });
    }

    [Test]
    public async Task A_rule_held_to_water_is_answered_as_unjudged_rather_than_as_taking_nothing()
    {
        const string layout = """
            {"paint":[{"id":"bed","material":{"kind":"solid","id":4},"masks":[{"kind":"blocks","of":"mere","side":"above"}]}],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":10,"max_z":10,"height":6}],"groups":[]}}]}
            """;

        var claim = TerrainPreview.SketchPaintCells(layout, new MapIntent()).Rules.Single();

        await Assert.That(claim.Rule).IsEqualTo("bed");
        await Assert.That(claim.Judged).IsFalse();
    }

    [Test]
    public async Task A_rule_that_only_leaves_water_out_is_shown_as_if_it_met_none()
    {
        const string layout = """
            {"paint":[{"id":"way","material":{"kind":"solid","id":4},"masks":[{"kind":"blocks","groups":["water"],"side":"above","not":true}]}],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":10,"max_z":10,"height":6}],"groups":[]}}]}
            """;

        var claim = TerrainPreview.SketchPaintCells(layout, new MapIntent()).Rules.Single();

        await Assert.That((claim.Judged, claim.Columns)).IsEqualTo((true, 100));
    }

    [Test]
    public async Task A_rule_that_only_states_a_biome_tints_its_columns_and_claims_them()
    {
        const string layout = """
            {"paint":[{"id":"wood","biome":{"kind":"solid","id":4},"outline":{"type":"polygon","vertices":[[0,0],[5,0],[5,10],[0,10]]}}],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":10,"max_z":10,"height":6}],"groups":[]}}]}
            """;

        var painted = TerrainPreview.SketchPaintCells(layout, new MapIntent());
        var claim = painted.Rules.Single();

        await Assert.That((claim.Paints, claim.Columns)).IsEqualTo(("biome", 50));
        await Assert.That((painted.BiomeAt(2, 2), painted.BiomeAt(7, 2))).IsEqualTo(((byte)4, (byte)1));
    }

    [Test]
    public async Task Each_themed_shape_contributes_its_own_surface_block()
    {
        var themes = new Dictionary<string, JsonElement> { ["a"] = Surface(Grass), ["b"] = Surface(Sandstone) };
        var cells = Paint(Layout(themes, null,
            Rect("s0", 0, 0, 20, 20, "a"),
            Rect("s1", 40, 40, 60, 60, "b")));

        var blocks = cells.Select(c => c.BlockId).ToHashSet();
        await Assert.That(blocks).Contains(Grass);
        await Assert.That(blocks).Contains(Sandstone);
        // Every cell of the first shape's interior is its theme's block, not the other's.
        await Assert.That(cells.Where(c => c.X is > 2 and < 18 && c.Z is > 2 and < 18).All(c => c.BlockId == Grass)).IsTrue();
    }

    [Test]
    public async Task The_rim_bucket_reaches_the_payload_not_just_the_surface()
    {
        // Meadow's rim is quartz and only the footprint edge takes it, so a flat "one colour per theme"
        // preview cannot produce it — its presence is what proves the real painter ran.
        var themes = new Dictionary<string, JsonElement>
            { ["map"] = JsonSerializer.Deserialize<JsonElement>(TerrainThemeJson.Serialize(SeedFolder.Meadow)) };
        var cells = Paint(Layout(themes, "map", Rect("s0", 0, 0, 20, 20, null)));
        await Assert.That(cells.Any(c => c.BlockId == Quartz)).IsTrue();
        await Assert.That(cells.Any(c => c.BlockId != Quartz)).IsTrue();   // an interior that is not rim
    }

    [Test]
    public async Task Every_footprint_cell_is_painted_exactly_once()
    {
        var cells = Paint(Layout(null, null, Rect("s0", 0, 0, 10, 10, null)));
        await Assert.That(cells.Count).IsEqualTo(cells.Select(c => (c.X, c.Z)).Distinct().Count());
        await Assert.That(cells.Count).IsEqualTo(100);   // a 10×10 rectangle covers its cells, max exclusive
    }

    [Test]
    public async Task A_copy_shows_the_pattern_of_the_half_it_is_a_copy_of()
    {
        var pattern = TerrainTheme.Default.Surface with
        {
            Material = new CellPalette(7, 3, 100, 0, [new SolidMaterial(Grass), new SolidMaterial(Sandstone)]),
        };
        var themes = new Dictionary<string, JsonElement>
        {
            ["patterned"] = JsonSerializer.Deserialize<JsonElement>(TerrainThemeJson.Serialize(TerrainTheme.Default with { Surface = pattern })),
        };
        var layout = new SketchLayout
        {
            Symmetry = new Fold(FoldMode.Rot180, 0, 0),
            Themes = themes,
            Layers = [SketchLayer.Ground([Rect("s0", 4, 4, 24, 24, "patterned")],
                [new SketchGroup { Id = "i", Mirrors = true, ShapeIds = ["s0"] }])],
        };

        var blocks = Paint(layout.ToJson()).ToDictionary(cell => (cell.X, cell.Z), cell => cell.BlockId);

        await Assert.That(blocks.Count).IsEqualTo(2 * 20 * 20);
        await Assert.That(blocks.Values).Contains(Sandstone);
        await Assert.That(blocks.Where(cell => blocks[(-1 - cell.Key.X, -1 - cell.Key.Z)] != cell.Value)).IsEmpty();
    }

    [Test]
    public async Task An_empty_layout_paints_nothing()
    {
        await Assert.That(Paint(Layout(null, null)).Count).IsEqualTo(0);
    }
}
