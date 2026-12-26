using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Export.Tests;

public sealed class WaterPaintWorldTests
{
    private const string Layout =
        """
        {"mapTheme":"turf","themes":{"turf":{"rim":{"material":{"kind":"solid","id":2},"depth":1},"surface":{"material":{"kind":"solid","id":2},"depth":1}}},
         "modifiers":[{"id":"pit","op":"crater","floor":3,"mask":{"areas":[{"type":"ellipse","center_x":-10, "center_z":0,"radius":9}],"mirror":false}}],
         "paint":[{"id":"lay","material":{"kind":"solid","id":4},"near":{"fluid":"mere","width":WIDTH}}],
         "dressing":{"props":[{"kind":"fluid","id":"mere","shape":"basin","level":5,"shore":0,"outline":{"type":"polygon","vertices":[[-22,-12],[2,-12],[2,12],[-22,12]]}}]},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":8}],"groups":[]}}]}
        """;

    private const int Grass = 2, Dirt = 3, Cobble = 4, Water = 9;

    [Test]
    [Arguments(0)]
    [Arguments(2)]
    public async Task A_rule_on_a_fluid_paints_the_ground_under_its_water_and_as_far_round_it_as_it_states(int width)
    {
        var built = BuiltWorlds.Of(Layout.Replace("WIDTH", $"{width}"), new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var wet = ground.Keys.Where(cell => Enumerable.Range(ground[cell], 8).Any(y => built.World.GetBlock(cell.X, y, cell.Z).Id == Water)).ToList();
        var wanted = ground.Keys.Where(cell => wet.Any(at => at.DistanceTo(cell) <= width)).ToHashSet();
        var painted = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id == Cobble).ToHashSet();

        await Assert.That(wet).IsNotEmpty();
        await Assert.That(painted).IsEquivalentTo(wanted);
    }

    [Test]
    [Arguments("""{"id":"lay","material":{"kind":"solid","id":4},"near":{"fluid":"other","width":0}}""")]
    [Arguments("""{"id":"lay","material":{"kind":"solid","id":2},"near":{"fluid":"mere","width":2}}""")]
    public async Task No_grass_lies_under_water_and_the_ground_beside_it_is_left_as_painted(string rule)
    {
        var layout = Layout.Replace("""{"id":"lay","material":{"kind":"solid","id":4},"near":{"fluid":"mere","width":WIDTH}}""", rule)
            .Replace("\"surface\":{", "\"fill\":{\"kind\":\"solid\",\"id\":3},\"surface\":{");
        var built = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;
        int Top(Column cell) => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id;

        var wet = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell], cell.Z).Id == Water).ToList();

        await Assert.That(wet).IsNotEmpty();
        await Assert.That(wet.Select(Top).Distinct()).IsEquivalentTo([Dirt]);
        await Assert.That(ground.Keys.Except(wet).Select(Top).Distinct()).IsEquivalentTo([Grass]);
    }

    [Test]
    public async Task A_shore_lies_over_the_blocks_it_may_replace_and_leaves_the_rest()
    {
        var layout = Layout.Replace("\"width\":WIDTH}", "\"width\":2},\"replaces\":[{\"id\":2}],\"depth\":2")
            .Replace("\"surface\":{", "\"fill\":{\"kind\":\"solid\",\"id\":3},\"surface\":{")
            .Replace("\"paint\":[", "\"paint\":[{\"id\":\"quay\",\"material\":{\"kind\":\"solid\",\"id\":5},\"outline\":{\"type\":\"rectangle\",\"min_x\":-40,\"min_z\":-20,\"max_x\":-10,\"max_z\":20}},");
        var built = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;
        int At(Column cell, int under) => built.World.GetBlock(cell.X, ground[cell] - 1 - under, cell.Z).Id;

        var wet = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell], cell.Z).Id == Water).ToList();
        var shore = ground.Keys.Where(cell => cell.X >= -10 && wet.Any(at => at.DistanceTo(cell) <= 2)).ToList();

        await Assert.That(shore).IsNotEmpty();
        await Assert.That(shore.Select(cell => At(cell, 0)).Distinct()).IsEquivalentTo([Cobble]);
        await Assert.That(shore.Select(cell => At(cell, 1))).DoesNotContain(Cobble).Because("the dirt under the grass is not in the list");
        await Assert.That(ground.Keys.Where(cell => cell.X < -10).Select(cell => At(cell, 0)).Distinct()).IsEquivalentTo([5])
            .Because("the first rule of the list lays there");
    }

    [Test]
    public async Task A_stated_bank_lies_on_the_bed_of_a_basin_in_grass()
    {
        var layout = Layout.Replace("\"shore\":0,", "\"shore\":0,\"bank\":{\"kind\":\"solid\",\"id\":4},")
            .Replace("\"fluid\":\"mere\",\"width\":WIDTH", "\"fluid\":\"other\",\"width\":0");
        var built = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var wet = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell], cell.Z).Id == Water).ToList();

        await Assert.That(wet).IsNotEmpty();
        await Assert.That(wet.Select(cell => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id).Distinct()).IsEquivalentTo([Cobble]);
    }

    [Test]
    [Arguments(FoldMode.Rot180, "rot_180")]
    [Arguments(FoldMode.MirrorX, "mirror_x")]
    public async Task No_grass_lies_under_any_copy_of_a_water(FoldMode fold, string mode)
    {
        var layout = Layout.Replace("\"fluid\":\"mere\",\"width\":WIDTH", "\"fluid\":\"other\",\"width\":0")
            .Replace("\"surface\":{", "\"fill\":{\"kind\":\"solid\",\"id\":3},\"surface\":{")
            .Replace("\"mapTheme\"", $"\"symmetry\":{{\"mode\":\"{mode}\",\"centerX\":0,\"centerZ\":0}},\"mapTheme\"")
            .Replace("\"mirror\":false", "\"mirror\":true")
            .Replace("\"max_x\":40", "\"max_x\":0")
            .Replace("\"groups\":[]", "\"groups\":[{\"id\":\"half\",\"mirrors\":true,\"shapeIds\":[\"plate\"]}]");
        var built = BuiltWorlds.Of(layout, new MapIntent { Symmetry = new Fold(fold) }, pastRefusals: true);
        var ground = built.Surface!;

        var wet = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell], cell.Z).Id == Water).ToList();
        var copies = wet.Where(cell => cell.X >= 0).ToList();

        await Assert.That(copies).IsNotEmpty();
        await Assert.That(wet.Count).IsEqualTo(2 * copies.Count);
        await Assert.That(wet.Select(cell => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id).Distinct()).IsEquivalentTo([Dirt]);
    }

    private const string Channel =
        """
        {"mapTheme":"turf","themes":{"turf":{"rim":{"material":{"kind":"solid","id":2},"depth":1},"surface":{"material":{"kind":"solid","id":2},"depth":1}}},
         "paint":[{"id":"dry","material":{"kind":"solid","id":12}},
                  {"id":"first","material":{"kind":"solid","id":4},"near":{"fluid":"run","width":0}},
                  {"id":"second","material":{"kind":"solid","id":82},"near":{"fluid":"run","width":0}}],
         "dressing":{"props":[{"kind":"fluid","id":"run","points":[[-20,0],[20,0]],"radius":3,"depth":3,"shore":0}]},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":8}],"groups":[]}}]}
        """;

    [Test]
    public async Task A_dug_bed_takes_the_first_rule_held_to_its_water_and_no_dry_rule()
    {
        var built = BuiltWorlds.Of(Channel, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        int Bed(Column cell) => Enumerable.Range(1, ground[cell]).Reverse().Select(y => built.World.GetBlock(cell.X, y, cell.Z).Id).First(id => id != Water && id != 0);
        var dug = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 2, cell.Z).Id == Water).ToList();

        await Assert.That(dug).IsNotEmpty();
        await Assert.That(dug.Select(Bed).Distinct()).IsEquivalentTo([Cobble]);
    }

    private const string River =
        """
        {"mapTheme":"turf","themes":{"turf":{"rim":{"material":{"kind":"solid","id":2},"depth":1},"surface":{"material":{"kind":"solid","id":2},"depth":1}}},
         "modifiers":[{"id":"beck","op":"river","depth":3,"water":2,"mask":{"areas":[{"type":"polyline","vertices":[[-30,0],[30,0]],"radius":2.5}],"mirror":false}}],
         "paint":[{"id":"lay","material":{"kind":"solid","id":4},"near":{"fluid":"beck","width":0}}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":10}],"groups":[]}}]}
        """;

    [Test]
    public async Task A_rule_names_the_water_a_river_makes()
    {
        var built = BuiltWorlds.Of(River, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var wet = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell], cell.Z).Id == Water).ToHashSet();
        var painted = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id == Cobble).ToHashSet();

        await Assert.That(wet).IsNotEmpty();
        await Assert.That(painted).IsEquivalentTo(wet);
    }

    [Test]
    [Arguments("\"shore\":0,\"bank\":{\"kind\":\"solid\",\"id\":13}", 1)]
    [Arguments("\"shore\":0", 7)]
    public async Task A_rule_lies_over_a_stated_bank_and_over_thick_turf(string fluid, int turf)
    {
        var layout = Channel.Replace("\"shore\":0", fluid)
            .Replace("\"surface\":{\"material\":{\"kind\":\"solid\",\"id\":2},\"depth\":1}",
                     $"\"surface\":{{\"material\":{{\"kind\":\"solid\",\"id\":2}},\"depth\":{turf}}}");
        var built = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var dug = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 2, cell.Z).Id == Water).ToList();
        var beds = dug.Select(cell => Enumerable.Range(1, ground[cell]).Reverse()
            .Select(y => built.World.GetBlock(cell.X, y, cell.Z).Id).First(id => id != Water && id != 0));

        await Assert.That(dug).IsNotEmpty();
        await Assert.That(beds.Distinct()).IsEquivalentTo([Cobble]);
    }
}
