using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The carves of the modifier stack reach the built world: a tunnel runs through a hill on its level floor under
/// the ground that stays over it, its floor dressed, and a shaft opens to the sky with a ladder up its wall.
/// </summary>
public sealed class CarveWorldTests
{
    /// <summary>A plate ten thick with a hill raised twenty over x −10 to 10, and the carves given.</summary>
    private static string Board(string carves) =>
        $$$"""
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],
         "groups":[]} }],
         "modifiers": [
           { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "type": "polygon", "vertices": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } },
           {{{carves}}} ]}
        """;

    private const string Tunnel =
        """
        { "id": "tunnel", "op": "tunnel", "seed": 3,
          "mask": { "areas": [ { "type": "polyline", "vertices": [[-20.5, 0.5], [20.5, 0.5]], "radius": 2.5 } ], "mirror": false } }
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", Point = new Pt(-30, 11, -30), Yaw = 0 }],
        Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = new Pt(30, 11, 30) }],
    };

    [Test]
    public async Task A_tunnel_runs_through_the_hill_under_the_ground_that_stays_over_it()
    {
        var built = BuiltWorlds.Of(Board(Tunnel), Intent());
        var plain = BuiltWorlds.Of(Board(Tunnel.Replace("\"op\": \"tunnel\",", "\"op\": \"tunnel\", \"off\": true,")), Intent());

        await Assert.That(built.World.GetBlock(0, 11, 0).Id).IsEqualTo(Blocks.Air).Because("the tube runs through the middle of the hill");
        await Assert.That(plain.World.GetBlock(0, 11, 0).Id).IsNotEqualTo(Blocks.Air);
        await Assert.That(built.World.GetBlock(0, 29, 0).Id).IsNotEqualTo(Blocks.Air).Because("the hill's top stays over it");
        await Assert.That(built.World.GetBlock(0, 26, 0).Id).IsNotEqualTo(Blocks.Air);
        await Assert.That(built.World.GetBlock(0, 9, 0).Id).IsNotEqualTo(Blocks.Air).Because("the floor is solid, and dressed");
        await Assert.That(built.World.GetBlock(-9, 11, 0).Id).IsEqualTo(Blocks.Air).Because("it is open a block inside the hill's foot");
    }

    [Test]
    public async Task A_boulder_tunnel_into_a_steep_hill_leaves_every_column_with_a_thick_roof_its_top()
    {
        var built = BuiltWorlds.Of(Board(Tunnel), Intent());

        for (var x = -8; x < 8; x++)
            for (var z = -5; z < 6; z++)
                await Assert.That(built.World.GetBlock(x, 29, z).Id).IsNotEqualTo(Blocks.Air).Because($"{x},{z} stands twenty over the floor");
    }

    [Test]
    public async Task A_thin_roof_beside_a_boulder_whose_middle_is_covered_stays_closed()
    {
        const string strip = """[[-10, 2], [10, 2], [10, 4], [-10, 4]]""";
        var trenched = Board(Tunnel)
            .Replace("[[-10, -20], [10, -20], [10, 20], [-10, 20]]", "[[-10, -20], [10, -20], [10, 2], [-10, 2]]")
            .Replace("\"modifiers\": [", "\"modifiers\": [ { \"id\": \"strip\", \"op\": \"level\", \"top\": 15, \"inner\": 1, \"outer\": 1, \"mask\": { \"areas\": [ { \"type\": \"polygon\", \"vertices\": " + strip + " } ], \"mirror\": false } },");
        var built = BuiltWorlds.Of(trenched, Intent());
        var plain = BuiltWorlds.Of(trenched.Replace("\"op\": \"tunnel\",", "\"op\": \"tunnel\", \"off\": true,"), Intent());

        var top = Enumerable.Range(0, 40).Last(y => plain.World.GetBlock(0, y, 2).Id != Blocks.Air);

        await Assert.That(top).IsLessThan(20).Because("the trench leaves a thin roof");
        await Assert.That(built.World.GetBlock(0, 11, 2).Id).IsEqualTo(Blocks.Air).Because("the tunnel reaches under the trench");
        await Assert.That(built.World.GetBlock(0, top, 2).Id).IsNotEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_tunnel_that_ends_under_a_hill_leaves_its_top_closed()
    {
        var built = BuiltWorlds.Of(Board(Tunnel.Replace("[20.5, 0.5]", "[0.5, 0.5, 10]")), Intent());

        await Assert.That(built.World.GetBlock(-2, 11, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(built.World.GetBlock(-2, 29, 0).Id).IsNotEqualTo(Blocks.Air);
        await Assert.That(built.World.GetBlock(0, 29, 0).Id).IsNotEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_tunnel_runs_under_a_monument_on_the_hill_which_holds_only_its_own_courses()
    {
        var intent = Intent() with
        {
            Destroyables = [new DestroyableIntent { Owner = "blue", Name = "Monument", Anchor = new Pt(0, 0, 0) }],
        };
        var built = BuiltWorlds.Of(Board(Tunnel), intent);

        await Assert.That(built.Standing.BoxOf(built.Intent.Destroyables!.Single())).IsNotNull();
        await Assert.That(built.World.GetBlock(0, 11, 0).Id).IsEqualTo(Blocks.Air).Because("the monument holds the courses it stands in, not the column");
    }

    [Test]
    public async Task A_tunnel_stops_at_a_wool_rooms_protection_which_holds_its_whole_column()
    {
        var intent = Intent() with { Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = new Pt(0, 31, 0) }] };
        var built = BuiltWorlds.Of(Board(Tunnel), intent);
        var plain = BuiltWorlds.Of(Board(Tunnel), Intent());

        await Assert.That(plain.World.GetBlock(0, 11, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(built.World.GetBlock(0, 11, 0).Id).IsNotEqualTo(Blocks.Air)
            .Because("a wool room's region runs from the world's bottom to its top");
    }

    [Test]
    public async Task Each_carve_is_a_step_of_its_own_named_by_its_id_or_its_place()
    {
        const string unnamed = """
            { "id": "", "op": "shaft", "floor": 4,
              "mask": { "areas": [ { "type": "ellipse", "center_x": -24.5, "center_z": 24.5, "radius": 2 } ], "mirror": false } }
            """;
        var layout = Board(Tunnel + "," + unnamed);
        var built = BuiltWorlds.Of(layout, Intent());
        var steps = built.Provenance.Steps;
        var carves = steps.Where(step => step.Stage == BuildStages.Caves).ToList();
        var (tunnel, shaft) = (carves[0].Columns.ToHashSet(), carves[2].Columns.ToHashSet());

        await Assert.That(carves.Select(step => step.Piece.ToString())).IsEquivalentTo(new[] { "carve:tunnel#0", "caveDressing:tunnel#0", "carve:2#0", "caveDressing:2#0" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(steps.Last(step => step.Stage == BuildStages.Paint).Index).IsLessThan(carves[0].Index);
        await Assert.That(tunnel.Contains((0, 0))).IsTrue().Because("the tunnel's step holds the hill it cut");
        await Assert.That(tunnel.Contains((-25, 24))).IsFalse();
        await Assert.That(shaft.Contains((-25, 24))).IsTrue().Because("the shaft's step holds its own well");
        await Assert.That(shaft.Contains((0, 0))).IsFalse();
        await Assert.That(StagedWorld.BuildStagesOf(layout).SkipWhile(name => name != "carve:tunnel").TakeWhile(name => name != BuildStages.Caves))
            .IsEquivalentTo(new[] { "carve:tunnel", "caveDressing:tunnel", "carve:2", "caveDressing:2" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        foreach (var (at, stage) in new[] { "carve:tunnel", "caveDressing:tunnel", "carve:2", "caveDressing:2" }.Index())
            await Assert.That(StagedWorld.At(built, layout, stage).Provenance.Steps.Count).IsEqualTo(carves[at].Index + 1).Because(stage);
    }

    [Test]
    public async Task A_shaft_opens_to_the_sky_with_a_ladder_up_its_wall()
    {
        var built = BuiltWorlds.Of(Board("""
            { "id": "shaft", "op": "shaft", "floor": 14,
              "mask": { "areas": [ { "type": "ellipse", "center_x": 0.5, "center_z": 0.5, "radius": 2 } ], "mirror": false } }
            """), Intent());

        await Assert.That(built.World.GetBlock(0, 29, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(built.World.GetBlock(0, 14, 0).Id).IsEqualTo(Blocks.Air);
        var ladders = Enumerable.Range(14, 16).Count(y => Enumerable.Range(-3, 7).Any(z => built.World.GetBlock(0, y, z).Id == Blocks.Ladder));
        await Assert.That(ladders).IsGreaterThan(12).Because("a ladder climbs from its floor to the sky");
    }

    [Test]
    public async Task The_walk_goes_through_a_tunnel_where_the_hill_is_a_wall_across_the_board()
    {
        var wall = """
            { "id": "wall", "op": "level", "top": 30, "inner": 1, "outer": 1,
              "mask": { "areas": [ { "type": "polygon", "vertices": [[-10, -41], [10, -41], [10, 41], [-10, 41]] } ], "mirror": false } }
            """;
        WalkPath? Across(string carves)
        {
            var built = BuiltWorlds.Of(Board(wall + "," + carves), Intent());
            var ground = BuiltWalk.Ground(built, null);
            WalkPlace At(int x) => ground.Stacks[(x, 0)].OrderBy(place => place.Y).First();
            return Walk.Between(At(-30), At(30), ground);
        }

        var through = Across(Tunnel);
        var over = Across(Tunnel.Replace("\"op\": \"tunnel\",", "\"op\": \"tunnel\", \"off\": true,"));

        await Assert.That(over!.Cost.Blocks).IsGreaterThan(10).Because("without the tunnel the wall is pillared over");
        await Assert.That(through!.Cost.Blocks).IsEqualTo(0).Because("the tunnel is walked, no block placed");
        await Assert.That(through.Places.Any(place => place.X == 0 && place.Y <= 12)).IsTrue()
            .Because("the route passes under the hill on the tunnel's floor");
    }

    [Test]
    public async Task A_dressed_tunnel_keeps_two_blocks_of_headroom_along_its_whole_run()
    {
        var shut = new List<(int Seed, int X, int Z)>();
        for (var seed = 1; seed <= 12; seed++)
        {
            var built = BuiltWorlds.Of(Board(Tunnel.Replace("\"seed\": 3", $"\"seed\": {seed}")), Intent());
            for (var x = -9; x <= 9; x++)
                for (var z = -1; z <= 1; z++)
                    if (Enumerable.Range(9, 6).Count(y => built.World.GetBlock(x, y, z).Id == Blocks.Air) < 2) shut.Add((seed, x, z));
        }

        await Assert.That(shut).IsEmpty().Because("no stalactite hangs a passage shut");
    }

    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.MirrorZ)]
    [Arguments(FoldMode.Rot90)]
    public async Task Every_copy_of_a_tunnel_and_a_shaft_is_the_image_of_the_drawn_one(FoldMode mode)
    {
        const string carves = """
            { "id": "tunnel", "op": "tunnel", "seed": 3, "dress": false,
              "mask": { "areas": [ { "type": "polyline", "vertices": [[-30, -10], [-20, -10]], "radius": 2.5 } ], "mirror": true } },
            { "id": "shaft", "op": "shaft", "floor": 4, "dress": false,
              "mask": { "areas": [ { "type": "polygon", "vertices": [[-5, -34], [0, -34], [0, -29], [-5, -29]] } ], "mirror": true } }
            """;
        var hill = Board(carves).Replace("[[-10, -20], [10, -20], [10, 20], [-10, 20]]", "[[-30, -20], [-20, -20], [-20, -4], [-30, -4]]")
            .Replace("\"mirror\": false", "\"mirror\": true");
        var built = BuiltWorlds.Of(hill, Intent() with { Symmetry = new Fold(mode) });
        var fold = new Fold(mode);

        HashSet<BlockPlace> Of(string piece, int id) =>
            [.. built.Provenance.Steps.Where(step => step.Piece.ToString() == piece)
                .SelectMany(step => step.Columns.SelectMany(at => step.CoursesAt(at).Courses().Select(y => new BlockPlace(at.X, y, at.Z))))
                .Where(at => built.World.GetBlock(at.X, at.Y, at.Z).Id == id)];
        foreach (var (name, id) in new[] { ("tunnel", Blocks.Air), ("shaft", Blocks.Air), ("shaft", Blocks.Ladder) })
        {
            var drawn = Of($"carve:{name}#0", id);
            await Assert.That(drawn).IsNotEmpty();
            for (var image = 1; image < fold.Order; image++)
                await Assert.That(Of($"carve:{name}#{image}", id)
                    .SetEquals(drawn.Select(at => fold.ImageCell(at.X, at.Z, image) is var (x, z) ? new BlockPlace(x, at.Y, z) : at)))
                    .IsTrue().Because($"copy {image} of the {name} holds the image of block {id}");
        }
    }

    [Test]
    [Arguments("0.5", 6)]
    [Arguments("5.5", 0)]
    public async Task A_ladder_that_hangs_over_a_chamber_is_named(string z, int air)
    {
        var carves = """
            { "id": "room", "op": "chamber", "floor": 10, "height": 6, "dress": false,
              "mask": { "areas": [ { "type": "ellipse", "center_x": 0.5, "center_z": 0.5, "radius": 7 } ], "mirror": false } },
            { "id": "shaft", "op": "shaft", "floor": 10, "dress": false,
              "mask": { "areas": [ { "type": "ellipse", "center_x": 0.5, "center_z": Z, "radius": 2 } ], "mirror": false } }
            """.Replace("Z", z);
        var built = BuiltWorlds.Of(Board(carves), Intent());

        var judged = CriteriaCatalogue.Judge(new Measures.Space(built.Provenance, built.World, Surface: built.Surface), PieceCriteria.LadderReached)
            .Where(judgement => !judgement.Met).ToList();

        await Assert.That(judged.Count).IsEqualTo(air == 0 ? 0 : 1);
        if (air > 0) await Assert.That(judged[0].Measured).IsEqualTo(air);
    }

}
