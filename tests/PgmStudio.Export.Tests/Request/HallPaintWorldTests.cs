using PgmStudio.Geom;
using PgmStudio.Build.Builder;
using PgmStudio.Intent;

namespace PgmStudio.Export.Tests;

/// <summary>A paint rule on a hall's floor and one on the modifier that raised it, on the same floor.</summary>
public sealed class HallPaintWorldTests
{
    private const int Gravel = 13, Quartz = 155, Floor = 8, Top = 11;

    private const string Board = """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "paint":[{"id":"floor","material":{"kind":"solid","id":13},"masks":[{"kind":"blocks","of":"hall","parts":["floor"]}]},
                  {"id":"lane","material":{"kind":"solid","id":155},"masks":[{"kind":"blocks","of":"lane"},{"kind":"blocks","blocks":["air"],"side":"above","within":1}]}],
         "modifiers":[{"id":"lane","op":"level","top":11,"inner":1,"outer":1,
                       "mask":{"areas":[{"type":"rectangle","min_x":74,"min_z":70,"max_x":86,"max_z":90}]},
                       "masks":[{"kind":"blocks","of":"hall","parts":["floor"]}]}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"land","type":"polygon","operation":"add","floor":0,"height":16,"vertices":[[40,40],[130,40],[130,130],[40,130]]},
           {"id":"hall","type":"polygon","operation":"enclose","floor":0,"height":8,"clearance":6,
            "vertices":[[70,60],[90,60],[90,100],[70,100]],"entries":[{"edge":0,"width":5}]}],"groups":[]}}]}
        """;

    [Test]
    public async Task The_hall_floor_rule_reaches_the_raised_floor_and_the_modifier_rule_only_what_it_raised()
    {
        var map = BuiltWorlds.Of(Board, new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

        await Assert.That(map.World.GetBlock(72, Floor - 1, 63).Id).IsEqualTo(Gravel);
        await Assert.That(map.World.GetBlock(80, Top - 1, 80).Id).IsEqualTo(Quartz);
        await Assert.That(map.World.GetBlock(-81, Top - 1, -81).Id).IsEqualTo(Quartz);
        await Assert.That(map.World.GetBlock(72, Floor - 1, 63).Id).IsNotEqualTo(Quartz);
    }

    private const string Stated = """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "paint":[{"id":"both","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","of":"hall","parts":["floor","roof"]}]}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"land","type":"polygon","operation":"add","floor":0,"height":16,"vertices":[[40,40],[130,40],[130,130],[40,130]]},
           {"id":"hall","type":"polygon","operation":"enclose","floor":0,"height":8,"clearance":6,"material":{"kind":"solid","id":98},
            "vertices":[[70,60],[90,60],[90,100],[70,100]],"entries":[{"edge":0,"width":5}]}],"groups":[]}}]}
        """;

    [Test]
    public async Task A_rule_on_floor_and_roof_paints_both_over_a_hall_with_a_material_of_its_own()
    {
        var map = BuiltWorlds.Of(Stated, new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

        await Assert.That(map.World.GetBlock(80, Floor - 1, 80).Id).IsEqualTo(24);
        await Assert.That(map.World.GetBlock(80, 16, 80).Id).IsEqualTo(24);
    }

    private static string Climbing(int land, string paint) => $$$"""
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "paint":[{{{paint}}}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"land","type":"polygon","operation":"add","floor":0,"height":{{{land}}},"vertices":[[40,40],[130,40],[130,130],[40,130]]},
           {"id":"hall","type":"polygon","operation":"enclose","floor":0,"height":8,"clearance":6,
            "vertices":[[70,60],[90,60],[90,100],[70,100]],"entries":[{"edge":0,"width":5,"rise":4}]}],"groups":[]}}]}
        """;

    private static int Sandstone(PgmStudio.Minecraft.Anvil.VoxelWorld world)
    {
        var count = 0;
        for (var x = 40; x < 130; x++)
            for (var z = 40; z < 130; z++)
                for (var y = 0; y < 48; y++)
                    if (world.GetBlock(x, y, z).Id == 24) count++;
        return count;
    }

    [Test]
    [Arguments(8)]
    [Arguments(16)]
    [Arguments(22)]
    public async Task Each_part_of_a_hall_takes_paint_on_open_cut_and_high_land(int land)
    {
        foreach (var part in new[] { "treads", "plates", "floor", "roof", "cheeks" })
        {
            var rule = $$"""{"id":"p","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","of":"hall","parts":["{{part}}"]},{"kind":"depth","to":1}]}""";
            var map = BuiltWorlds.Of(Climbing(land, rule), new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);
            var entry = map.Enclosures![0].Entries[0];
            var cells = part switch
            {
                "treads" => entry.Flight.Count,
                "plates" => entry.Place.Count,
                "cheeks" => entry.Cheeks.Count,
                "floor" => map.Enclosures![0].Floor.Count,
                _ => map.Enclosures![0].Roofed.Count(),
            };

            await Assert.That(cells).IsGreaterThan(0);
            await Assert.That(Sandstone(map.World)).IsEqualTo(cells);
        }
    }

    [Test]
    public async Task A_rule_that_leaves_a_hall_out_leaves_the_high_ground_over_it()
    {
        const string rule = """{"id":"p","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","of":"hall","not":true},{"kind":"depth","to":1}]}""";
        var map = BuiltWorlds.Of(Climbing(22, rule), new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

        await Assert.That(map.World.GetBlock(80, 21, 80).Id).IsNotEqualTo(24);
        await Assert.That(map.World.GetBlock(50, 21, 50).Id).IsEqualTo(24);
    }

    [Test]
    public async Task A_rule_on_a_hall_without_parts_paints_its_floor_and_its_roof()
    {
        const string rule = """{"id":"p","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","of":"hall"}]}""";
        var map = BuiltWorlds.Of(Climbing(16, rule), new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

        await Assert.That(map.World.GetBlock(80, Floor - 1, 80).Id).IsEqualTo(24);
        await Assert.That(map.World.GetBlock(80, 16, 80).Id).IsEqualTo(24);
    }

    [Test]
    public async Task A_rule_on_a_halls_roof_paints_one_course_without_a_depth_and_as_many_as_one_states()
    {
        static BuiltWorld Roofed(string extra) => BuiltWorlds.Of(
            Climbing(16, $$"""{"id":"p","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","of":"hall","parts":["roof"]}{{extra}}]}"""),
            new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

        var (top, deep) = (Roofed(""), Roofed(",{\"kind\":\"depth\",\"to\":2}"));

        await Assert.That(Sandstone(top.World)).IsEqualTo(top.Enclosures![0].Roofed.Count());
        await Assert.That(Sandstone(deep.World)).IsGreaterThan(Sandstone(top.World));
    }
}
