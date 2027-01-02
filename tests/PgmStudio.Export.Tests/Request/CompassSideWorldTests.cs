using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A mask that looks north, east, south or west holds for the side the author draws and turns with each copy.</summary>
public sealed class CompassSideWorldTests
{
    private const int Sandstone = 24, Brick = 45, Top = 11;

    private const string Air = """{"kind":"blocks","blocks":["air"],"side":"SIDE"}""";

    private static string Layout(string rules, string themes = "null", string shapes = "", string groups = """{"id":"half","mirrors":true,"shapeIds":["land"]}""") => """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"land","type":"rectangle","operation":"add","min_x":4,"min_z":4,"max_x":24,"max_z":20,"floor":0,"height":12THEMED}SHAPES],
            "groups":[GROUPS]}}],
         "themes":THEMES,
         "paint":[RULES]}
        """.Replace("THEMED", themes == "null" ? "" : ",\"theme\":\"court\"").Replace("SHAPES", shapes).Replace("GROUPS", groups)
            .Replace("THEMES", themes).Replace("RULES", rules);

    private static BuiltWorld Build(string layout) =>
        BuiltWorlds.Of(layout, new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

    private static string Wall(string id, int block, string side) =>
        $$"""{"id":"{{id}}","material":{"kind":"solid","id":{{block}}},"masks":[{{Air.Replace("SIDE", side)}},{"kind":"depth","from":2,"to":6}]}""";

    private static int At(BuiltWorld map, int x, int z) => map.World.GetBlock(x, Top - 2, z).Id;

    [Test]
    public async Task A_rule_for_the_west_wall_paints_it_alone_and_the_east_wall_of_the_turned_copy()
    {
        var map = Build(Layout(Wall("west", Sandstone, MaskSides.West)));

        await Assert.That(At(map, 4, 10)).IsEqualTo(Sandstone);
        await Assert.That(At(map, 23, 10)).IsNotEqualTo(Sandstone);
        await Assert.That(At(map, 10, 4)).IsNotEqualTo(Sandstone);
        await Assert.That(At(map, -5, -11)).IsEqualTo(Sandstone);
        await Assert.That(At(map, -24, -11)).IsNotEqualTo(Sandstone);
    }

    [Test]
    [Arguments(MaskSides.North, 10, 4)]
    [Arguments(MaskSides.South, 10, 19)]
    [Arguments(MaskSides.East, 23, 10)]
    [Arguments(MaskSides.West, 4, 10)]
    public async Task Each_word_takes_its_own_wall(string side, int x, int z)
    {
        var map = Build(Layout(Wall("wall", Sandstone, side)));
        var walls = new[] { (10, 4), (10, 19), (23, 10), (4, 10) };

        await Assert.That(walls.Where(wall => At(map, wall.Item1, wall.Item2) == Sandstone)).IsEquivalentTo([(x, z)]);
    }

    [Test]
    public async Task A_theme_states_the_same_words_and_turns_them_with_the_copy()
    {
        var theme = """{"court":{"paint":[{"id":"body","material":{"kind":"solid","id":1}},THERULE]}}"""
            .Replace("THERULE", Wall("posts", Brick, MaskSides.West));
        var map = Build(Layout("", themes: theme));

        await Assert.That(At(map, 4, 10)).IsEqualTo(Brick);
        await Assert.That(At(map, 23, 10)).IsNotEqualTo(Brick);
        await Assert.That(At(map, -5, -11)).IsEqualTo(Brick);
        await Assert.That(At(map, -24, -11)).IsNotEqualTo(Brick);
    }

    [Test]
    public async Task The_void_on_one_side_is_a_column_without_any_block()
    {
        var rule = """{"id":"edge","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","of":"void","side":"west"}]}""";
        var map = Build(Layout(rule));

        await Assert.That(map.World.GetBlock(4, Top, 10).Id).IsEqualTo(Sandstone);
        await Assert.That(map.World.GetBlock(5, Top, 10).Id).IsNotEqualTo(Sandstone);
        await Assert.That(map.World.GetBlock(23, Top, 10).Id).IsNotEqualTo(Sandstone);
    }

    [Test]
    public async Task A_side_rule_on_a_shape_across_the_middle_stays_the_same_on_both_halves()
    {
        var across = """,{"id":"centre","type":"rectangle","operation":"add","min_x":-2,"min_z":-6,"max_x":2,"max_z":6,"floor":0,"height":12}""";
        var map = Build(Layout(Wall("west", Sandstone, MaskSides.West), shapes: across,
            groups: """{"id":"half","mirrors":true,"shapeIds":["land","centre"]}"""));
        var differing = (from x in Enumerable.Range(-4, 8) from z in Enumerable.Range(-8, 16)
                         where At(map, x, z) != At(map, -x - 1, -z - 1) select (x, z)).ToList();

        await Assert.That(differing).IsEmpty();
    }

    [Test]
    public async Task A_side_rule_on_a_shape_drawn_once_across_the_middle_turns_on_the_other_half()
    {
        var once = """,{"id":"centre","type":"rectangle","operation":"add","min_x":-6,"min_z":-6,"max_x":6,"max_z":6,"floor":0,"height":12}""";
        var map = Build(Layout(Wall("west", Sandstone, MaskSides.West), shapes: once,
            groups: """{"id":"half","mirrors":true,"shapeIds":["land"]},{"id":"mid","mirrors":false,"shapeIds":["centre"]}"""));
        var differing = (from x in Enumerable.Range(-8, 16) from z in Enumerable.Range(-8, 16)
                         where At(map, x, z) != At(map, -x - 1, -z - 1) select (x, z)).ToList();

        await Assert.That(differing).IsEmpty();
        await Assert.That(At(map, -6, -3)).IsEqualTo(Sandstone);
    }

    [Test]
    [Arguments(MaskSides.North, -3, -6)]
    [Arguments(MaskSides.West, -6, -3)]
    public async Task The_drawn_half_of_a_shape_drawn_once_is_the_one_toward_low_z(string side, int x, int z)
    {
        var once = """,{"id":"centre","type":"rectangle","operation":"add","min_x":-6,"min_z":-6,"max_x":6,"max_z":6,"floor":0,"height":12}""";
        var map = Build(Layout(Wall("wall", Sandstone, side), shapes: once,
            groups: """{"id":"half","mirrors":true,"shapeIds":["land"]},{"id":"mid","mirrors":false,"shapeIds":["centre"]}"""));

        await Assert.That(At(map, x, z)).IsEqualTo(Sandstone);
        await Assert.That(At(map, -x - 1, -z - 1)).IsEqualTo(Sandstone);
        if (side == MaskSides.West)
        {
            await Assert.That(At(map, 5, -3)).IsNotEqualTo(Sandstone);
            await Assert.That(At(map, -6, 2)).IsNotEqualTo(Sandstone);
        }
    }

    [Test]
    public async Task A_side_with_a_within_and_a_side_on_a_placement_line_are_said()
    {
        var wide = SketchLayoutCheck.Check(Layout("""{"id":"w","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"west","within":3}]}"""));
        var placed = SketchLayoutCheck.Check("""{"dressing":{"placement":[{"id":"off water","for":["tree"],"masks":[{"kind":"blocks","blocks":["air"],"side":"west"}]}]}}""");

        await Assert.That(wide.Any(finding => finding.Field == "paint[0].masks[0].within")).IsTrue();
        await Assert.That(placed.Any(finding => finding.Field?.EndsWith(".side") == true)).IsTrue();
    }
}
