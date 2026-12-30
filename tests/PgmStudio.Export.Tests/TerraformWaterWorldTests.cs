using PgmStudio.World;
using PgmStudio.Build.Builder;
using PgmStudio.Analysis.Playability;
using PgmStudio.Pgm;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The water a river or a coast of the modifier stack makes reaches the built world: it stands in the blocks over
/// the bed the stack cut, up to the surface the modifier states, and every read of the world and the walk over it
/// see it.
/// </summary>
public sealed class TerraformWaterWorldTests
{
    private static string Board(string modifiers, string paint = "") =>
        $$$"""
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],
         "groups":[]} }],
         "modifiers": [ {{{modifiers}}} ], "paint": [ {{{paint}}} ]}
        """;

    /// <summary>A river across the plate at z 25, four wide, its bed two under the ground with a block of water in it.</summary>
    private const string River =
        """
        { "id": "river", "op": "river", "depth": 2, "water": 1, "bank": 3,
          "mask": { "areas": [ { "type": "polyline", "vertices": [[-39.5, 25.5], [39.5, 25.5]], "radius": 2 } ], "mirror": false } }
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = 0, Z = 0, Height = new Height.Absolute(11), Turn = 0 }],
        Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(20, 11, 0)) }],
    };

    private static int Water(BuiltWorld built, int x, int y, int z) =>
        built.World.GetBlock(x, y, z).Id == Blocks.StationaryWater ? 1 : 0;

    [Test]
    public async Task A_river_fills_the_bed_the_stack_cut_to_its_surface_and_no_higher()
    {
        var built = BuiltWorlds.Of(Board(River), Intent());

        // Ground ten thick, so its top block is y9; the bed is cut two down and holds a block of water.
        await Assert.That(built.World.GetBlock(0, 7, 25).Id).IsNotEqualTo(Blocks.StationaryWater);
        await Assert.That(built.World.GetBlock(0, 7, 25).Id).IsNotEqualTo(Blocks.Air).Because("the bed is solid");
        await Assert.That(Water(built, 0, 8, 25)).IsEqualTo(1);
        await Assert.That(built.World.GetBlock(0, 9, 25).Id).IsEqualTo(Blocks.Air).Because("the water stops at the surface");
        await Assert.That(Water(built, 0, 8, 23)).IsEqualTo(1).Because("the channel is two blocks either side of the line");
        await Assert.That(Water(built, 0, 8, 28)).IsEqualTo(0).Because("a bank stands beside it");
    }

    [Test]
    public async Task A_river_run_with_the_stack_switched_off_leaves_the_world_dry()
    {
        var off = Board(River.Replace("\"op\": \"river\",", "\"op\": \"river\", \"off\": true,"));
        var built = BuiltWorlds.Of(off, Intent());

        await Assert.That(Water(built, 0, 8, 25)).IsEqualTo(0);
        var columns = PgmStudio.Minecraft.Anvil.WorldColumns.Of(built.World);
        await Assert.That(columns.Any(column => column.Runs.Any(run => run.BlockId == Blocks.StationaryWater))).IsFalse();
    }

    [Test]
    public async Task Ground_a_later_modifier_raises_over_the_surface_holds_no_water()
    {
        const string plateau = """{ "id": "plateau", "op": "level", "top": 14, "mask": { "areas": [ { "type": "ellipse", "center_x": 0.5, "center_z": 25.5, "radius": 6 } ], "mirror": false } }""";
        var built = BuiltWorlds.Of(Board(River + "," + plateau), Intent());

        await Assert.That(Water(built, 0, 8, 25)).IsEqualTo(0);
        await Assert.That(Water(built, 0, 13, 25)).IsEqualTo(0);
        await Assert.That(Water(built, 30, 8, 25)).IsEqualTo(1).Because("the river runs on past the plateau");
    }

    [Test]
    public async Task The_water_a_walk_swims_includes_the_water_the_stack_made()
    {
        var built = BuiltWorlds.Of(Board(River), Intent());
        var water = BuiltWalk.Ground(built, new Dictionary<string, object?> { ["name"] = "m", ["version"] = "1.0.0" }).Water!;

        await Assert.That(water.Contains((0, 25))).IsTrue();
        await Assert.That(water.Contains((0, 5))).IsFalse();
    }

    private static string Shore(string water, int block) => $$"""
        {"id":"{{water}}-shore","material":{"kind":"solid","id":{{block}}},
         "masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["water"],"of":"{{water}}","side":"around","within":2}]}
        """;

    [Test]
    public async Task A_river_lies_on_its_ground_until_a_rule_lays_its_bed_and_shore()
    {
        var stated = BuiltWorlds.Of(Board(River, Shore("river", Blocks.Clay)), Intent());
        var plain = BuiltWorlds.Of(Board(River), Intent());

        foreach (var x in new[] { -20, 0, 20 })
        {
            await Assert.That(stated.World.GetBlock(x, 7, 25).Id).IsEqualTo(Blocks.Clay);
            await Assert.That(plain.World.GetBlock(x, 7, 25).Id).IsEqualTo(Blocks.Stone);
        }
        await Assert.That(TopSolid(stated, 0, 28)).IsEqualTo(Blocks.Clay);
    }

    [Test]
    public async Task Two_waters_each_lie_on_their_own_bed()
    {
        const string sea =
            """
            { "id": "sea", "op": "coast", "level": 9, "depth": 3, "shelf": 3,
              "mask": { "areas": [ { "type": "ellipse", "center_x": -20.5, "center_z": -20.5, "radius": 8 } ], "mirror": false } }
            """;
        var built = BuiltWorlds.Of(Board(River + "," + sea, Shore("river", Blocks.Clay) + "," + Shore("sea", Blocks.Sand)), Intent());

        await Assert.That(built.World.GetBlock(0, 7, 25).Id).IsEqualTo(Blocks.Clay);
        await Assert.That(built.World.GetBlock(-21, 5, -21).Id).IsEqualTo(Blocks.Sand);
    }

    [Test]
    public async Task A_river_run_to_the_edge_of_the_ground_falls_off_it()
    {
        var built = BuiltWorlds.Of(Board(River), Intent());

        foreach (var past in new[] { -41, 40 })
        {
            for (var y = 0; y <= 8; y++)
                await Assert.That(built.World.GetBlock(past, y, 25)).IsEqualTo((Blocks.Water, 8)).Because($"y{y} past the end of the river");
            await Assert.That(built.World.GetBlock(past, 9, 25).Id).IsEqualTo(Blocks.Air);
        }
    }

    [Test]
    public async Task A_river_that_stops_short_of_the_edge_pours_nothing()
    {
        var short_ = River.Replace("[[-39.5, 25.5], [39.5, 25.5]]", "[[-30.5, 25.5], [30.5, 25.5]]");
        var built = BuiltWorlds.Of(Board(short_), Intent());

        var flowing = 0;
        for (var x = -45; x <= 45; x++)
        for (var z = 15; z <= 35; z++)
        for (var y = 0; y <= 12; y++)
            if (built.World.GetBlock(x, y, z).Id == Blocks.Water) flowing++;
        await Assert.That(flowing).IsEqualTo(0);
        await Assert.That(Water(built, 0, 8, 25)).IsEqualTo(1);
    }

    /// <summary>The highest block that is neither air nor water in a column, from the top of the plate down.</summary>
    private static int TopSolid(BuiltWorld built, int x, int z)
    {
        for (var y = 30; y >= 0; y--)
        {
            var id = built.World.GetBlock(x, y, z).Id;
            if (id != Blocks.Air && id != Blocks.StationaryWater) return id;
        }
        return Blocks.Air;
    }

    [Test]
    public async Task A_paint_rule_near_a_river_lays_its_bank_and_leaves_the_rest_of_the_board_to_its_theme()
    {
        var built = BuiltWorlds.Of(Board(River, Shore("river", Blocks.Sand).Replace("\"within\":2", "\"within\":6")), Intent());
        var plain = BuiltWorlds.Of(Board(River), Intent());

        foreach (var z in new[] { 28, 31, 32 })
            await Assert.That((z, TopSolid(built, 0, z))).IsEqualTo((z, Blocks.Sand)).Because("the bank lies within six of the band");
        await Assert.That(TopSolid(built, 0, 36)).IsNotEqualTo(Blocks.Sand).Because("past the width the theme paints");
        await Assert.That(TopSolid(built, 0, 0)).IsEqualTo(TopSolid(plain, 0, 0)).Because("far from the river the theme paints");
        await Assert.That(TopSolid(plain, 0, 32)).IsNotEqualTo(Blocks.Sand);
    }
}
