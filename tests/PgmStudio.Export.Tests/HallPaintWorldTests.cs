using PgmStudio.Geom;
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
}
