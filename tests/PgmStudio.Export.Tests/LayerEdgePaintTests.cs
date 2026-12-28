using PgmStudio.Build.Builder;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Export.Tests;

/// <summary>A pattern that follows the edge of the ground, on a map whose ground lies in two layers.</summary>
public sealed class LayerEdgePaintTests
{
    private const string Rings = """
        {"kind":"banded","axis":"inward","stack":{"ending":"hold","bands":[
           {"material":{"kind":"solid","id":4,"data":0},"thickness":1},
           {"material":{"kind":"solid","id":12,"data":0},"thickness":2},
           {"material":{"kind":"solid","id":13,"data":0},"thickness":1}]}}
        """;

    private const string Stone = """{"kind":"solid","id":1,"data":0}""";

    private static BuiltWorld Built(string surface, string rules) => BuiltWorlds.Of($$"""
        {"layers":[
           {"id":"ground","base_y":0,"layout":{"shapes":[
              {"id":"field","type":"rectangle","operation":"add","min_x":-16,"min_z":-16,"max_x":16,"max_z":16,"height":8}],"groups":[]} },
           {"id":"deck","base_y":14,"layout":{"shapes":[
              {"id":"slab","type":"rectangle","operation":"add","min_x":4,"min_z":-8,"max_x":24,"max_z":8,"height":3}],"groups":[]} }],
         "themes":{"plain":{"rim":{"enabled":false,"material":{{Stone}} },"wallEnabled":false,"wall":{{Stone}},"fill":{{Stone}},"surface":{"depth":1,"material":{{surface}} } } },
         "mapTheme":"plain","paint":[{{rules}}]}
        """, new MapIntent(), pastRefusals: true);

    [Test]
    public async Task A_rule_follows_the_edge_of_the_layer_on_top_as_its_theme_does()
    {
        var themed = Built(Rings, "");
        var ruled = Built(Stone, $$"""{"id":"rings","material":{{Rings}},"masks":[{"kind":"depth","to":1}]}""");

        var tops = themed.Surface.ToList();
        await Assert.That(tops.Count(top => top.Value > 10)).IsGreaterThan(100);
        await Assert.That(tops.Select(top => themed.World.GetBlock(top.Key.X, top.Value - 1, top.Key.Z).Id).Distinct())
            .IsEquivalentTo(new[] { Blocks.Cobblestone, Blocks.Sand, 13 });
        await Assert.That(tops.Where(top => themed.World.GetBlock(top.Key.X, top.Value - 1, top.Key.Z) != ruled.World.GetBlock(top.Key.X, top.Value - 1, top.Key.Z))).IsEmpty();
    }
}
