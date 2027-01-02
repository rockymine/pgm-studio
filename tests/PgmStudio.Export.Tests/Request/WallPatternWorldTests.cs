using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A paint rule with a recipe lays it whole into walls, turned with the side each wall faces.</summary>
public sealed class WallPatternWorldTests
{
    private const int Wool = 35, Stairs = 53, Low = 3;

    private static readonly string Recipe = "[" + string.Join(',', from i in Enumerable.Range(0, 5) from j in Enumerable.Range(0, 4)
        select i == 2 && j == 1 ? $"[{i},{j},0,{Stairs},2]" : $"[{i},{j},0,{Wool},{i + 1}]") + "]";

    private static string Layout(int minX, int maxX, string more = "") => """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"court","type":"rectangle","operation":"add","min_x":MINX,"min_z":6,"max_x":MAXX,"max_z":22,"floor":0,"height":12}],
            "groups":[{"id":"half","mirrors":true,"shapeIds":["court"]}]}}],
         "paint":[{"id":"panel","countsFrom":"shape","every":10,"recipe":{"parts":[{"name":"panel","blocks":RECIPE}]},
            "masks":[{"kind":"blocks","blocks":["air"],"side":"beside"},{"kind":"height","from":3,"to":6}]}MORE]}
        """.Replace("MINX", $"{minX}").Replace("MAXX", $"{maxX}").Replace("RECIPE", Recipe).Replace("MORE", more);

    private static BuiltWorld Build(string layout) =>
        BuiltWorlds.Of(layout, new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

    private static (int Id, int Data) Expected(int i, int j, Turn turn) =>
        i == 2 && j == 1 ? (Stairs, BlockGeometry.Turned(Stairs, 2, turn)) : (Wool, i + 1);

    [Test]
    [Arguments(6, 6, 1, 0, Turn.None)]
    [Arguments(21, 6, 0, 1, Turn.Clockwise)]
    [Arguments(10, 21, -1, 0, Turn.HalfTurn)]
    [Arguments(6, 10, 0, -1, Turn.Anticlockwise)]
    public async Task Each_wall_takes_the_whole_recipe_turned_to_face_out_and_again_ten_on(int x, int z, int dx, int dz, Turn turn)
    {
        var map = Build(Layout(6, 22));
        var step = Math.Abs(dx) * 10;
        var across = Math.Abs(dz) * 10;

        foreach (var (shiftX, shiftZ) in new[] { (0, 0), (step, across) })
            for (var i = 0; i < 5; i++)
                for (var j = 0; j < 4; j++)
                {
                    var (cellX, cellZ) = (x + shiftX + dx * i, z + shiftZ + dz * i);
                    if (cellX is 6 or 21 && cellZ is 6 or 21) continue;
                    var block = map.World.GetBlock(cellX, Low + j, cellZ);
                    await Assert.That((block.Id, block.Data)).IsEqualTo(Expected(i, j, turn));
                    var copy = map.World.GetBlock(-cellX - 1, Low + j, -cellZ - 1);
                    var turned = turn.Then(Turn.HalfTurn);
                    await Assert.That((copy.Id, copy.Data)).IsEqualTo(Expected(i, j, turned));
                }
    }

    [Test]
    public async Task A_corner_takes_the_wall_that_comes_later_and_the_gap_between_two_places_stays_plain()
    {
        var map = Build(Layout(6, 22));

        await Assert.That((int)map.World.GetBlock(6, Low, 6).Data).IsEqualTo(5);
        await Assert.That(map.World.GetBlock(13, Low, 6).Id).IsNotEqualTo(Wool);
        await Assert.That(map.World.GetBlock(8, Low + 4, 6).Id).IsNotEqualTo(Wool);
    }

    [Test]
    public async Task A_wall_one_block_too_short_takes_none_of_it()
    {
        var map = Build(Layout(6, 10));

        await Assert.That(Enumerable.Range(7, 2).Select(x => map.World.GetBlock(x, Low, 6).Id)).DoesNotContain(Wool);
        await Assert.That(map.World.GetBlock(6, Low, 8).Id).IsEqualTo(Wool);
    }

    private static string CutLayout(int maxX, int top, bool cut, string? bay = null)
    {
        var rows = bay ?? "[" + string.Join(',', from i in Enumerable.Range(0, 6) from j in Enumerable.Range(0, 7)
            from k in Enumerable.Range(0, 2) select $"[{i},{j},{k},{Wool},{(k == 0 ? i + 1 : 9 + j)}]") + "]";
        return """
            {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
             "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
                {"id":"court","type":"rectangle","operation":"add","min_x":6,"min_z":6,"max_x":MAXX,"max_z":22,"floor":0,"height":12}],
                "groups":[{"id":"half","mirrors":true,"shapeIds":["court"]}]}}],
             "paint":[{"id":"paper","countsFrom":"shape",CUT"recipe":{"parts":[{"name":"bay","blocks":RECIPE}]},
                "masks":[{"kind":"blocks","blocks":["air"],"side":"beside"},{"kind":"height","from":3,"to":TOP}]}]}
            """.Replace("MAXX", $"{maxX}").Replace("TOP", $"{top}").Replace("CUT", cut ? "\"cut\":true," : "").Replace("RECIPE", rows);
    }

    [Test]
    public async Task A_cut_bay_fills_a_wall_of_ten_to_its_end_and_leaves_the_back_rows_behind_it()
    {
        var map = Build(CutLayout(16, 9, true));

        foreach (var x in Enumerable.Range(8, 6))
        {
            var (face, back) = (map.World.GetBlock(x, Low, 6), map.World.GetBlock(x, Low, 7));
            await Assert.That((face.Id, (int)face.Data)).IsEqualTo((Wool, (x - 6) % 6 + 1));
            await Assert.That((back.Id, (int)back.Data)).IsEqualTo((Wool, 9));
        }
        await Assert.That(map.World.GetBlock(16, Low, 6).Id).IsNotEqualTo(Wool);
    }

    [Test]
    public async Task A_wall_lower_than_the_bay_takes_its_top_courses()
    {
        var map = Build(CutLayout(22, 5, true));

        for (var course = 0; course < 3; course++)
            await Assert.That((int)map.World.GetBlock(8, Low + course, 7).Data).IsEqualTo(9 + 4 + course);
        await Assert.That(map.World.GetBlock(8, Low + 3, 6).Id).IsNotEqualTo(Wool);
        await Assert.That(map.World.GetBlock(8, Low - 1, 6).Id).IsNotEqualTo(Wool);
    }

    [Test]
    public async Task A_cut_bay_is_the_same_on_both_halves()
    {
        var map = Build(CutLayout(16, 5, true));

        foreach (var x in Enumerable.Range(6, 10))
            foreach (var z in Enumerable.Range(6, 16))
                for (var y = Low; y < Low + 3; y++)
                {
                    var (block, copy) = (map.World.GetBlock(x, y, z), map.World.GetBlock(-x - 1, y, -z - 1));
                    await Assert.That((copy.Id, copy.Data)).IsEqualTo((block.Id, block.Data));
                }
    }

    [Test]
    public async Task Without_cut_the_end_of_a_wall_and_a_low_wall_stay_plain()
    {
        await Assert.That(Build(CutLayout(16, 9, false)).World.GetBlock(13, Low, 6).Id).IsNotEqualTo(Wool);
        await Assert.That(Build(CutLayout(22, 5, false)).World.GetBlock(8, Low, 6).Id).IsNotEqualTo(Wool);
    }

    [Test]
    public async Task A_stair_of_the_ground_beside_a_stair_is_no_wall_for_a_cut_bay()
    {
        const string Edge = """{"id":"edge","material":{"kind":"solid","id":53},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"},{"kind":"depth","to":1}]},""";
        var map = Build(CutLayout(22, 12, true).Replace("\"paint\":[", "\"paint\":[" + Edge));

        var along = Enumerable.Range(8, 12).Select(x => (int)map.World.GetBlock(x, 11, 6).Data).ToList();

        await Assert.That(along).IsEquivalentTo(Enumerable.Range(8, 12).Select(x => (x - 6) % 6 + 1).ToList(), TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task No_block_behind_the_face_of_a_cut_bay_stands_open_to_the_air()
    {
        var bay = "[" + string.Join(',', from j in Enumerable.Range(0, 3) from i in Enumerable.Range(0, 6)
            from k in Enumerable.Range(0, 2) where i > 0 || k == 0 select $"[{i},{j},{k},{Wool},{(k == 0 ? 1 : 2)}]") + "]";
        var map = Build(CutLayout(14, 12, true, bay).Replace("\"max_z\":22", "\"max_z\":12"));

        var shown = new List<(int, int, int)>();
        foreach (var x in Enumerable.Range(6, 8))
            foreach (var z in Enumerable.Range(6, 6))
                for (var y = 9; y < 12; y++)
                    if (map.World.GetBlock(x, y, z) is { Id: Wool, Data: 2 }
                        && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(step => map.World.GetBlock(x + step.Item1, y, z + step.Item2).Id == 0))
                        shown.Add((x, y, z));

        await Assert.That(shown).IsEmpty();
        await Assert.That(Enumerable.Range(6, 8).Any(x => map.World.GetBlock(x, 9, 7) is { Id: Wool, Data: 2 })).IsTrue();
    }

    [Test]
    public async Task Cut_without_a_recipe_is_said()
    {
        var wrong = SketchLayoutCheck.Check("""{"paint":[{"id":"plain","cut":true,"material":{"kind":"solid","id":1}}]}""");

        await Assert.That(wrong.Select(finding => finding.Field)).Contains("paint[0].cut");
    }

    [Test]
    public async Task A_recipe_that_fits_on_no_wall_is_said_with_its_size()
    {
        var none = Build("""
            {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
                {"id":"court","type":"rectangle","operation":"add","min_x":6,"min_z":6,"max_x":10,"max_z":10,"floor":0,"height":12}]}}],
             "paint":[{"id":"panel","recipe":{"parts":[{"name":"panel","blocks":RECIPE}]},
                "masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]}]}
            """.Replace("RECIPE", Recipe));

        await Assert.That(none.Declined!.Any(finding => finding.Rule == SketchRules.DrawsNothing && finding.Message.Contains("5 wide and 4 high"))).IsTrue();
        await Assert.That(Build(Layout(6, 22)).Declined?.Any(finding => finding.Rule == SketchRules.DrawsNothing) ?? false).IsFalse();
    }

    [Test]
    public async Task One_air_row_among_blocks_refuses_the_recipe()
    {
        var wrong = SketchLayoutCheck.Check("""{"paint":[{"id":"mixed","recipe":{"parts":[{"name":"p","blocks":[[0,0,0,35,1],[1,0,0,0,0]]}]}}]}""");

        await Assert.That(wrong.Select(finding => finding.Field)).Contains("paint[0].recipe");
    }

    [Test]
    public async Task A_recipe_with_air_a_material_beside_it_and_places_closer_than_it_is_wide_are_said()
    {
        var wrong = SketchLayoutCheck.Check("""
            {"paint":[
              {"id":"air","recipe":{"parts":[{"name":"p","blocks":[[0,0,0,0,0]]}]}},
              {"id":"both","material":{"kind":"solid","id":1},"recipe":{"parts":[{"name":"p","blocks":[[0,0,0,1,0]]}]}},
              {"id":"close","every":1,"recipe":{"parts":[{"name":"p","blocks":[[0,0,0,1,0],[1,0,0,1,0]]}]}}]}
            """);
        var said = wrong.Select(finding => finding.Field).ToList();

        await Assert.That(said).Contains("paint[0].recipe");
        await Assert.That(said).Contains("paint[1].recipe");
        await Assert.That(said).Contains("paint[2].every");
    }
}
