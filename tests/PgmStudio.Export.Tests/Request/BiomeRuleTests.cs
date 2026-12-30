using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A paint rule that states a biome gives it to the columns its outline and masks name.</summary>
public sealed class BiomeRuleTests
{
    private const int Stone = 1, Sandstone = 24;

    private static string Layout(string rules, string biome = "null") => """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"land","type":"rectangle","operation":"add","min_x":4,"min_z":4,"max_x":24,"max_z":24,"floor":0,"height":8},
            {"id":"step","type":"rectangle","operation":"add","min_x":16,"min_z":4,"max_x":24,"max_z":24,"floor":0,"height":12,
             "material":{"kind":"solid","id":1}}],
            "groups":[{"id":"half","mirrors":true,"shapeIds":["land","step"]}]}}],
         "biome":BIOME,
         "paint":[RULES]}
        """.Replace("BIOME", biome).Replace("RULES", rules);

    private static BuiltWorld Build(string layout) =>
        BuiltWorlds.Of(layout, new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

    private static string Forest(string fields) => $$"""{"id":"forest","biome":{"kind":"solid","id":{{Biome.Forest}}},{{fields}}}""";

    private const string West = """
        "outline":{"type":"polygon","vertices":[[4,4],[12,4],[12,24],[4,24]]}
        """;

    [Test]
    public async Task The_columns_in_the_outline_take_the_biome_on_every_image_and_no_block_changes()
    {
        var plain = Build(Layout("""{"id":"none"}"""));
        var ruled = Build(Layout(Forest(West)));

        await Assert.That(ruled.World.GetBiome(8, 8)).IsEqualTo(Biome.Forest);
        await Assert.That(ruled.World.GetBiome(-9, -9)).IsEqualTo(Biome.Forest);
        await Assert.That(ruled.World.GetBiome(14, 8)).IsEqualTo(Biome.Plains);
        await Assert.That(plain.World.GetBiome(8, 8)).IsEqualTo(Biome.Plains);
        for (var y = 0; y < 16; y++)
            await Assert.That(ruled.World.GetBlock(8, y, 8)).IsEqualTo(plain.World.GetBlock(8, y, 8));
    }

    [Test]
    public async Task Other_columns_keep_the_biome_of_the_map()
    {
        var world = Build(Layout(Forest(West), $$"""{"kind":"solid","id":{{Biome.Mesa}}}""")).World;

        await Assert.That(world.GetBiome(8, 8)).IsEqualTo(Biome.Forest);
        await Assert.That(world.GetBiome(14, 8)).IsEqualTo(Biome.Mesa);
    }

    [Test]
    public async Task A_later_rule_lies_over_an_earlier_one_and_masks_say_where()
    {
        var all = """{"id":"all","biome":{"kind":"solid","id":2}}""";
        var high = Forest("""  "masks":[{"kind":"height","from":10}]  """.Trim());
        var world = Build(Layout($"{all},{high}")).World;

        await Assert.That(world.GetBiome(8, 8)).IsEqualTo((byte)2);
        await Assert.That(world.GetBiome(20, 8)).IsEqualTo(Biome.Forest);
    }

    [Test]
    public async Task A_biome_reaches_ground_that_states_its_own_material_and_a_material_does_not()
    {
        var both = $$$"""{"id":"both","material":{"kind":"solid","id":{{{Sandstone}}}},"biome":{"kind":"solid","id":{{{Biome.Forest}}}}}""";
        var world = Build(Layout(both)).World;

        await Assert.That(world.GetBlock(8, 7, 8).Id).IsEqualTo(Sandstone);
        await Assert.That(world.GetBlock(20, 11, 8).Id).IsEqualTo(Stone);
        await Assert.That(world.GetBiome(8, 8)).IsEqualTo(Biome.Forest);
        await Assert.That(world.GetBiome(20, 8)).IsEqualTo(Biome.Forest);
    }

    [Test]
    public async Task A_pattern_of_biomes_is_the_same_on_both_images()
    {
        var rule = """{"id":"mixed","biome":{"kind":"cell","seed":7,"cellSize":4,"jitter":100,"palette":[2,5]}}""";
        var world = Build(Layout(rule)).World;

        await Assert.That(world.Columns.Select(column => world.GetBiome(column.X, column.Z)).Distinct().Count()).IsGreaterThan(1);
        await Assert.That(world.Columns.All(column => world.GetBiome(column.X, column.Z) == world.GetBiome(-column.X - 1, -column.Z - 1))).IsTrue();
    }

    [Test]
    public async Task A_crown_over_the_void_takes_the_biome_of_its_rule_on_every_image()
    {
        const string shore = """
            {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
                {"id":"land","type":"rectangle","operation":"add","min_x":4,"min_z":4,"max_x":24,"max_z":24,"floor":0,"height":8}],
                "groups":[{"id":"half","mirrors":true,"shapeIds":["land"]}]}}],
             "dressing":{"recipes":{"oak-9":{"kind":"tree","species":"oak","height":9}},
                         "pieces":[{"kind":"tree","id":"oak","x":22,"z":12,"recipe":"oak-9","seed":4}]},
             "paint":[{"id":"forest","biome":{"kind":"solid","id":4},
                       "outline":{"type":"rectangle","min_x":12,"min_z":0,"max_x":40,"max_z":28}}]}
            """;
        var world = Build(shore).World;
        var hanging = world.Columns.Where(column => column.X >= 24
            && Enumerable.Range(0, 64).Any(y => world.GetBlock(column.X, y, column.Z).Id != 0)).ToList();

        await Assert.That(hanging).IsNotEmpty();
        await Assert.That(hanging.All(column => world.GetBiome(column.X, column.Z) == Biome.Forest)).IsTrue();
        await Assert.That(hanging.All(column => world.GetBiome(-column.X - 1, -column.Z - 1) == Biome.Forest)).IsTrue();
    }

    [Test]
    public async Task A_biome_field_the_studio_cannot_read_is_refused_by_its_path()
    {
        var findings = MaterialCheck.Check(Layout("""{"id":"bad","biome":{"id":4}}"""));

        await Assert.That(findings.Any(finding => finding.Field == "paint[0].biome.kind")).IsTrue();
    }

    [Test]
    public async Task A_rule_on_a_house_says_it_takes_no_biome()
    {
        var findings = SketchLayoutCheck.Check("""
            {"dressing":{"pieces":[{"id":"hut","kind":"house"}]},
             "paint":[{"id":"roof","material":{"kind":"solid","id":1},"biome":{"kind":"solid","id":4},"masks":[{"kind":"blocks","of":"hut"}]}]}
            """);

        await Assert.That(findings.Any(finding => finding.Field == "paint[0].biome")).IsTrue();
    }

    [Test]
    public async Task A_rule_with_a_biome_that_takes_no_column_says_so()
    {
        var high = Build(Layout(Forest("""  "masks":[{"kind":"height","from":200}]  """.Trim())));
        var low = Build(Layout(Forest(West)));

        await Assert.That(high.Declined!.Any(finding => finding.Rule == SketchRules.DrawsNothing && finding.Message.Contains("forest"))).IsTrue();
        await Assert.That(low.Declined?.Any(finding => finding.Message.Contains("forest")) ?? false).IsFalse();
    }

    [Test]
    public async Task A_rule_that_states_neither_a_material_nor_a_biome_is_refused_unless_it_is_off()
    {
        var bare = SketchLayoutCheck.Check("""{"paint":[{"id":"bare"}]}""");
        var off = SketchLayoutCheck.Check("""{"paint":[{"id":"bare","off":true}]}""");

        await Assert.That(bare.Any(finding => finding.Field == "paint[0].material" && finding.Refuses)).IsTrue();
        await Assert.That(off.Any(finding => finding.Field == "paint[0].material")).IsFalse();
    }

    [Test]
    [Arguments("""{"kind":"checker","cellSize":4,"to":0}""", 4, 0, 4, 4)]
    [Arguments("""{"kind":"stripes","cellSize":8,"to":0.45}""", 4, 0, 0, 1)]
    [Arguments("""{"kind":"stripes","cellSize":8,"angle":90,"to":0.45}""", 0, 4, 1, 0)]
    public async Task A_grid_mask_takes_one_part_of_its_period_and_leaves_the_other(
        string mask, int oppositeX, int oppositeZ, int alikeX, int alikeZ)
    {
        var rule = $$$"""{"id":"grid","material":{"kind":"solid","id":{{{Sandstone}}}},"masks":[{{{mask}}}]}""";
        var world = Build(Layout(rule)).World;
        bool Painted(int x, int z) => world.GetBlock(x, 7, z).Id == Sandstone;
        var columns = Enumerable.Range(4, 4).SelectMany(x => Enumerable.Range(4, 8).Select(z => (X: x, Z: z))).ToList();

        await Assert.That(columns.All(at => Painted(at.X, at.Z) != Painted(at.X + oppositeX, at.Z + oppositeZ))).IsTrue();
        await Assert.That(columns.All(at => Painted(at.X, at.Z) == Painted(at.X + alikeX, at.Z + alikeZ))).IsTrue();
    }
}
