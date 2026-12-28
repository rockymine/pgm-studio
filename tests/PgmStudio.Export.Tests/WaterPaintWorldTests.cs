using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Export.Tests;

public sealed class WaterPaintWorldTests
{
    private const string Layout =
        """
        {"mapTheme":"turf","themes":{"turf":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
         "modifiers":[{"id":"pit","op":"crater","floor":3,"mask":{"areas":[{"type":"ellipse","center_x":-10, "center_z":0,"radius":9}],"mirror":false}}],
         "paint":[{"id":"lay","material":{"kind":"solid","id":4},"masks":[MASKS]}],
         "dressing":{"pieces":[{"kind":"fluid","id":"mere","shape":"basin","level":5,"outline":{"type":"polygon","vertices":[[-22,-12],[2,-12],[2,12],[-22,12]]}}]},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":8}],"groups":[]}}]}
        """;

    private const int Grass = 2, Dirt = 3, Cobble = 4, Sand = 12, Ladder = 65, Clay = 82, Water = 9;

    [Test]
    [Arguments(0, """{"kind":"blocks","of":"mere","side":"above"}""")]
    [Arguments(0, """{"kind":"blocks","blocks":["water"],"side":"above"}""")]
    [Arguments(2, """{"kind":"depth","to":1},{"kind":"blocks","of":"mere","side":"around","within":2}""")]
    [Arguments(2, """{"kind":"depth","to":1},{"kind":"blocks","blocks":["water"],"side":"around","within":2}""")]
    public async Task A_rule_on_a_fluid_paints_the_ground_under_its_water_and_as_far_round_it_as_it_states(int width, string mask)
    {
        var built = BuiltWorlds.Of(Layout.Replace("MASKS", mask), new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var water = ground.Keys.SelectMany(cell => Enumerable.Range(1, 12).Where(y => built.World.GetBlock(cell.X, y, cell.Z).Id == Water).Select(y => (Cell: cell, Y: y))).ToList();
        var wanted = ground.Keys.Where(cell => water.Any(at => width == 0 ? at.Cell == cell
            : Math.Pow(at.Cell.DistanceTo(cell), 2) + Math.Pow(at.Y - (ground[cell] - 1), 2) <= width * width)).ToHashSet();
        var painted = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id == Cobble).ToHashSet();

        await Assert.That(water).IsNotEmpty();
        await Assert.That(painted).IsEquivalentTo(wanted);
    }

    [Test]
    [Arguments(0, "mere")]
    [Arguments(2, "mere")]
    [Arguments(2, "fluid")]
    public async Task A_rule_across_a_fluid_counts_blocks_over_the_ground_and_not_the_height(int width, string of)
    {
        var mask = $$"""{"kind":"depth","to":1},{"kind":"blocks","of":"{{of}}","side":"across","within":{{width}}}""";
        var built = BuiltWorlds.Of(Layout.Replace("MASKS", mask), new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var water = ground.Keys.Where(cell => Enumerable.Range(1, 12).Any(y => built.World.GetBlock(cell.X, y, cell.Z).Id == Water)).ToHashSet();
        var wanted = ground.Keys.Where(cell => water.Any(at => at.StepsTo(cell) <= width)).ToHashSet();
        var painted = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id == Cobble).ToHashSet();

        await Assert.That(water).IsNotEmpty();
        await Assert.That(painted).IsEquivalentTo(wanted);
    }

    [Test]
    public async Task A_rule_across_with_no_depth_paints_the_top_course_alone()
    {
        var mask = """{"kind":"blocks","of":"mere","side":"across","within":2}""";
        var built = BuiltWorlds.Of(Layout.Replace("MASKS", mask), new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var painted = ground.Keys.SelectMany(cell => Enumerable.Range(0, 20).Where(y => built.World.GetBlock(cell.X, y, cell.Z).Id == Cobble).Select(y => (Cell: cell, Y: y))).ToList();

        await Assert.That(painted).IsNotEmpty();
        await Assert.That(painted.Where(at => at.Y != ground[at.Cell] - 1)).IsEmpty();
    }

    [Test]
    [Arguments("""{"id":"lay","material":{"kind":"solid","id":4},"masks":[{"kind":"depth","to":2},{"kind":"blocks","blocks":["glass"],"side":"above"}]}""")]
    [Arguments("""{"id":"lay","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","of":"mere","side":"around","within":2}]}""")]
    public async Task No_grass_lies_under_water_and_the_ground_beside_it_is_left_as_painted(string rule)
    {
        var layout = Layout.Replace("""{"id":"lay","material":{"kind":"solid","id":4},"masks":[MASKS]}""", rule)
            .Replace("""{"id":"fill","material":{"kind":"solid","id":1}}""", """{"id":"fill","material":{"kind":"solid","id":3}}""");
        var built = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;
        int Top(Column cell) => built.World.GetBlock(cell.X, ground[cell] - 1, cell.Z).Id;

        var wet = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell], cell.Z).Id == Water).ToList();

        await Assert.That(wet).IsNotEmpty();
        await Assert.That(wet.Select(Top).Distinct()).IsEquivalentTo([Dirt]);
        await Assert.That(ground.Keys.Except(wet).Select(Top).Distinct()).IsEquivalentTo([Grass]);
    }

    [Test]
    [Arguments(FoldMode.Rot180, "rot_180")]
    [Arguments(FoldMode.MirrorX, "mirror_x")]
    public async Task No_grass_lies_under_any_copy_of_a_water(FoldMode fold, string mode)
    {
        var layout = Layout.Replace("MASKS", """{"kind":"blocks","blocks":["glass"],"side":"above"}""")
            .Replace("""{"id":"fill","material":{"kind":"solid","id":1}}""", """{"id":"fill","material":{"kind":"solid","id":3}}""")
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
        {"mapTheme":"turf","themes":{"turf":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
         "paint":[{"id":"dry","material":{"kind":"solid","id":12}},
                  {"id":"first","material":{"kind":"solid","id":4},"masks":[{"kind":"blocks","of":"run","side":"above"}]},
                  {"id":"second","material":{"kind":"solid","id":82},"masks":[{"kind":"blocks","of":"run","side":"above"}]}],
         "dressing":{"pieces":[{"kind":"fluid","id":"run","outline":{"type":"polyline","vertices":[[-20,0],[20,0]],"radius":3},"depth":3}]},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":8}],"groups":[]}}]}
        """;

    [Test]
    public async Task A_dug_bed_takes_the_last_rule_held_to_its_water()
    {
        var built = BuiltWorlds.Of(Channel, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        int Bed(Column cell) => Enumerable.Range(1, ground[cell]).Reverse().Select(y => built.World.GetBlock(cell.X, y, cell.Z).Id).First(id => id != Water && id != 0);
        var dug = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 2, cell.Z).Id == Water).ToList();

        await Assert.That(dug).IsNotEmpty();
        await Assert.That(dug.Select(Bed).Distinct()).IsEquivalentTo([Clay]);
    }

    private const string River =
        """
        {"mapTheme":"turf","themes":{"turf":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
         "modifiers":[{"id":"beck","op":"river","depth":3,"water":2,"mask":{"areas":[{"type":"polyline","vertices":[[-30,0],[30,0]],"radius":2.5}],"mirror":false}}],
         "paint":[{"id":"lay","material":{"kind":"solid","id":4},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["water"],"side":"above"}]}],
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
    [Arguments(1)]
    [Arguments(7)]
    public async Task A_rule_lies_over_thin_and_thick_turf(int turf)
    {
        var layout = Channel.Replace("""{"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1}""",
                     $$"""{"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":{{turf}} }""");
        var built = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        var ground = built.Surface!;

        var dug = ground.Keys.Where(cell => built.World.GetBlock(cell.X, ground[cell] - 2, cell.Z).Id == Water).ToList();
        var beds = dug.Select(cell => Enumerable.Range(1, ground[cell]).Reverse()
            .Select(y => built.World.GetBlock(cell.X, y, cell.Z).Id).First(id => id != Water && id != 0));

        await Assert.That(dug).IsNotEmpty();
        await Assert.That(beds.Distinct()).IsEquivalentTo([Clay]);
    }

    [Test]
    public async Task A_rule_lays_on_the_floor_of_a_shaft_and_nothing_in_its_air()
    {
        const string plain = """
            {"modifiers":[{"id":"hill","op":"level","top":30,"inner":1,"outer":1,"mask":{"areas":[{"type":"polygon","vertices":[[-10,-20],[10,-20],[10,20],[-10,20]]}],"mirror":false}},
                          {"id":"cut","op":"shaft","floor":4,"mask":{"areas":[{"type":"ellipse","center_x":0.5,"center_z":0.5,"radius":4}],"mirror":false}}],
             "paint":[],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],"groups":[]}}]}
            """;
        var bare = BuiltWorlds.Of(plain, new MapIntent(), pastRefusals: true);
        var built = BuiltWorlds.Of(plain.Replace("\"paint\":[]", "\"paint\":[{\"id\":\"sand\",\"material\":{\"kind\":\"solid\",\"id\":12}}]"), new MapIntent(), pastRefusals: true);
        static int Rungs(BuiltWorld map) => map.Surface!.Keys.Sum(cell => Enumerable.Range(0, 31).Count(y => map.World.GetBlock(cell.X, y, cell.Z).Id == Ladder));
        int Id(Column cell, int y) => built.World.GetBlock(cell.X, y, cell.Z).Id;

        int Top(Column cell) => Enumerable.Range(0, 31).Last(y => Id(cell, y) is not (0 or Ladder));

        await Assert.That(built.Surface!.Keys.Count(cell => Top(cell) < built.Surface![cell] - 1)).IsGreaterThan(20).Because("the shaft is open to the sky");
        await Assert.That(Rungs(built)).IsEqualTo(Rungs(bare)).And.IsGreaterThan(10);
        await Assert.That(built.Surface!.Keys.Where(cell => Id(cell, Top(cell)) != Sand)).IsEmpty();
        await Assert.That(built.Surface!.Keys.Sum(cell => Enumerable.Range(0, 31).Count(y => Id(cell, y) == Sand))).IsEqualTo(built.Surface!.Count);
    }

    [Test]
    public async Task A_rule_leaves_a_shape_of_its_own_material_alone()
    {
        const string slab = """
            {"paint":[{"id":"sand","material":{"kind":"solid","id":12}}],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":8},
               {"id":"yard","type":"rectangle","operation":"add","min_x":-5,"min_z":-5,"max_x":5,"max_z":5,"height":8,"material":{"kind":"solid","id":4}}],"groups":[]}}]}
            """;
        var built = BuiltWorlds.Of(slab, new MapIntent(), pastRefusals: true);

        await Assert.That(built.World.GetBlock(0, 7, 0).Id).IsEqualTo(Cobble);
        await Assert.That(built.World.GetBlock(10, 7, 10).Id).IsEqualTo(Sand);
    }

    [Test]
    public async Task A_deep_rule_stops_at_the_gap_under_a_deck_and_at_a_shape_of_its_own_material()
    {
        const string decked = """
            {"paint":[{"id":"sand","material":{"kind":"solid","id":12},"masks":[{"kind":"depth","to":4}]}],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":20},
               {"id":"yard","type":"rectangle","operation":"add","height_mode":"drape","min_x":10,"min_z":10,"max_x":18,"max_z":18,"height":2,"material":{"kind":"solid","id":4}}],"groups":[]}},
              {"id":"deck","base_y":21,"layout":{"shapes":[
               {"id":"d","type":"rectangle","operation":"add","min_x":-5,"min_z":-5,"max_x":5,"max_z":5,"height":1}],"groups":[]}}]}
            """;
        var built = BuiltWorlds.Of(decked, new MapIntent(), pastRefusals: true);
        List<int> Sandy(int x, int z) => [.. Enumerable.Range(0, 40).Where(y => built.World.GetBlock(x, y, z).Id == Sand)];

        await Assert.That(Sandy(0, 0)).IsEquivalentTo([21]);
        await Assert.That(Sandy(14, 14)).IsEmpty();
        await Assert.That(Sandy(-14, 14)).IsEquivalentTo([16, 17, 18, 19]);
    }

    [Test]
    [Arguments("")]
    [Arguments("\"label\":\"path\",")]
    public async Task A_later_rule_takes_the_place_of_a_slab_after_a_rule_between_them_dug_air(string label)
    {
        var slabs = $$$"""
            {"paint":[{"id":"slab",{{{label}}}"material":{"kind":"solid","id":44},"outline":{"type":"polyline","vertices":[[-10,0],[10,0]],"radius":3}},
               {"id":"pit","material":{"kind":"solid","id":0},"outline":{"type":"polyline","vertices":[[-10,12],[10,12]],"radius":2}},
               {"id":"sand","material":{"kind":"solid","id":12}}],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":20}],"groups":[]}}]}
            """;
        var built = BuiltWorlds.Of(slabs, new MapIntent(), pastRefusals: true);

        await Assert.That(built.World.GetBlock(0, 19, 0).Id).IsEqualTo(Sand);
        await Assert.That(built.World.GetBlock(0, 18, 0).Id).IsNotEqualTo(Sand);
        await Assert.That(built.World.GetBlock(0, 18, 12).Id).IsEqualTo(Sand).Because("the pit is one block deep");
    }

    [Test]
    public async Task A_later_rule_takes_the_place_of_a_slab_an_earlier_one_laid()
    {
        const string slabs = """
            {"paint":[{"id":"slab","material":{"kind":"solid","id":44}},{"id":"sand","material":{"kind":"solid","id":12}}],
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
               {"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":20}],"groups":[]}}]}
            """;
        var built = BuiltWorlds.Of(slabs, new MapIntent(), pastRefusals: true);

        await Assert.That(built.World.GetBlock(0, 19, 0).Id).IsEqualTo(Sand);
        await Assert.That(built.World.GetBlock(0, 18, 0).Id).IsNotEqualTo(Sand);
    }
}
