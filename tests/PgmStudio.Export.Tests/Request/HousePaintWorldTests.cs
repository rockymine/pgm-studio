using PgmStudio.Build.Builder;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>What the rules of a house paint colour on the houses built from it.</summary>
public sealed class HousePaintWorldTests
{
    private const int Sandstone = 24, Gravel = 13;

    private const string Board = """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "dressing":{"recipes":{"cottage":{"kind":"house","shell":{}}},"paints":{"clay":[PAINT]},
                     "pieces":[{"kind":"house","id":"low","recipe":"cottage","paint":"clay","wings":[{"corners":[[8,4],[16,12]]}]},
                              {"kind":"house","id":"high","recipe":"cottage","paint":"clay","wings":[{"corners":[[24,4],[32,12]]}]}]},
         "paint":[MAP],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":20,"max_z":40,"height":6},
            {"id":"shelf","type":"rectangle","operation":"add","min_x":20,"min_z":-40,"max_x":40,"max_z":40,"height":11}],"groups":[]}}]}
        """;

    private const string Moss = """
        {"id":"moss","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","parts":["wall"]},{"kind":"height","from":1,"to":2}]}
        """;

    private static BuiltWorld Built(string paint, string map = "") =>
        BuiltWorlds.Of(Board.Replace("PAINT", paint).Replace("MAP", map),
            new MapIntent { Symmetry = new Geom.Fold(Geom.FoldMode.Rot180) }, pastRefusals: true);

    private static List<(int X, int Y, int Z)> Of(BuiltWorld map, string house, string part) =>
        [.. map.Provenance.Every.Where(held => held.Held.Piece.Kind == PieceKinds.House && held.Held.Piece.Unit == house
                && StampParts.Within(held.Held.Part, $"house/{part}"))
            .SelectMany(held => held.Held.Courses.Courses().Select(y => (held.Cell.X, y, held.Cell.Z)))];

    private static List<int> Courses(BuiltWorld map, string house, int block) =>
        [.. Of(map, house, "wall").Where(at => map.World.GetBlock(at.X, at.Y, at.Z).Id == block)
            .Select(at => at.Y - Of(map, house, "floor").Min(floor => floor.Y)).Distinct().Order()];

    [Test]
    public async Task A_height_in_a_paint_counts_from_the_floor_of_each_house()
    {
        var map = Built(Moss);

        await Assert.That(Of(map, "high", "floor").Min(at => at.Y)).IsGreaterThan(Of(map, "low", "floor").Min(at => at.Y));
        await Assert.That(string.Join(",", Courses(map, "low", Sandstone))).IsEqualTo("1,2");
        await Assert.That(string.Join(",", Courses(map, "high", Sandstone))).IsEqualTo("1,2");
    }

    [Test]
    public async Task A_paint_rule_paints_the_named_part_alone_and_both_copies()
    {
        var (plain, painted) = (Built(""), Built("""{"id":"gravel","material":{"kind":"solid","id":13},"masks":[{"kind":"blocks","parts":["wall"]}]}"""));
        var wall = Of(plain, "low", "wall");

        await Assert.That(wall.Count).IsGreaterThan(0);
        await Assert.That(wall.Select(at => painted.World.GetBlock(at.X, at.Y, at.Z).Id).Distinct().Single()).IsEqualTo(Gravel);
        await Assert.That(wall.Select(at => painted.World.GetBlock(-at.X - 1, at.Y, -at.Z - 1).Id).Distinct().Single()).IsEqualTo(Gravel);
        await Assert.That(Of(plain, "low", "roof").Where(at => painted.World.GetBlock(at.X, at.Y, at.Z).Id == Gravel)).IsEmpty();
    }

    [Test]
    public async Task A_paint_rule_on_the_roof_keeps_every_stair_and_slab_its_form()
    {
        var (plain, painted) = (Built(""), Built("""{"id":"roof","material":{"kind":"solid","id":45},"masks":[{"kind":"blocks","parts":["roof"]}]}"""));

        foreach (var at in Of(plain, "low", "roof"))
        {
            var (was, now) = (plain.World.GetBlock(at.X, at.Y, at.Z), painted.World.GetBlock(at.X, at.Y, at.Z));
            await Assert.That(Minecraft.Palette.Blocks.Is(now.Id, now.Data, Minecraft.Palette.BlockTag.Stair))
                .IsEqualTo(Minecraft.Palette.Blocks.Is(was.Id, was.Data, Minecraft.Palette.BlockTag.Stair));
        }
    }

    [Test]
    public async Task A_map_rule_on_the_house_lies_over_the_paint()
    {
        var map = Built("""{"id":"gravel","material":{"kind":"solid","id":13},"masks":[{"kind":"blocks","parts":["wall"]}]}""",
            """{"id":"over","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","of":"low","parts":["wall"]}]}""");

        await Assert.That(Of(map, "low", "wall").Select(at => map.World.GetBlock(at.X, at.Y, at.Z).Id).Distinct().Single()).IsEqualTo(Sandstone);
        await Assert.That(Of(map, "high", "wall").Select(at => map.World.GetBlock(at.X, at.Y, at.Z).Id).Distinct().Single()).IsEqualTo(Gravel);
    }
}
