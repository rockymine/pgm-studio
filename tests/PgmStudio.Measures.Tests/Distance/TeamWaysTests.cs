using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>A strip 41 blocks long and 5 wide: red spawns at its west end, blue at its east end, each in a protected room 4 columns deep. Blue's wool room leaves the two southern rows free.</summary>
public sealed class TeamWaysTests
{
    private const int Length = 41;

    private static readonly SpawnIntent RedSpawn = new()
    {
        Team = "red", Stamp = new PieceId(PieceKinds.Spawn, "0", 0), X = 1.5, Z = 2.5, Height = new Height.Absolute(9), Protection = [new Rectangle(0, 0, 4, 5)],
    };

    private static readonly SpawnIntent BlueSpawn = new()
    {
        Team = "blue", Stamp = new PieceId(PieceKinds.Spawn, "1", 0), X = 39.5, Z = 2.5, Height = new Height.Absolute(9), Protection = [new Rectangle(37, 0, 41, 5)],
    };

    private static MapIntent Intent(double woolX = 30.5) => new()
    {
        Spawns = [RedSpawn, BlueSpawn],
        Wools =
        [
            new WoolIntent
            {
                Owner = "blue", Color = "blue", Stamp = new PieceId(PieceKinds.WoolRoom, "0", 0), Spawn = WoolSpawnIntent.At(new Pt(woolX, 9, 1.5)),
                Protection = [new Rectangle(woolX - 2.5, 0, woolX + 1.5, 3)],
            },
        ],
    };

    private static Space Over(MapIntent intent, Func<int, bool>? ground = null, Func<int, bool>? bridged = null, Func<int, int>? height = null)
    {
        var places = new HashSet<WalkPlace>();
        var bridges = new HashSet<WalkPlace>();
        for (var x = 0; x < Length; x++)
            for (var z = 0; z < 5; z++)
                if (ground?.Invoke(x) ?? true) places.Add(new WalkPlace(x, z, height?.Invoke(x) ?? 9));
                else if (bridged?.Invoke(x) ?? false) bridges.Add(new WalkPlace(x, z, 9));
        return new Space(new WorldProvenance(), Ground: new WalkGround(places, bridges, ColumnRect.FromSize(0, 0, Length, 5)), Standing: Standing.Stated(intent));
    }

    private static TeamWay Way(Space space, string team, string word) =>
        TeamWays.All(space, MeasureWay.FewestBlocksWalk).Single(way => way.Team == team && way.Word == word);

    [Test]
    public async Task An_open_strip_lets_every_team_reach_everything()
    {
        await Assert.That(TeamWays.All(Over(Intent()), MeasureWay.FewestBlocksWalk).Where(way => way.Cause is not null)).IsEmpty();
    }

    [Test]
    public async Task A_team_reaches_its_own_wool_and_an_enemy_spawn_at_the_edge_of_the_room()
    {
        var space = Over(Intent());

        // From x 39 to x 32, the first column past the room of columns 28 to 31.
        await Assert.That(Way(space, "blue", PieceKinds.WoolRoom).Cost?.Distance).IsEqualTo(7);
        await Assert.That(TeamWays.Ground(space, "red").Stand((38, 2))).IsNull();
        await Assert.That(TeamWays.Ground(space, "blue").Stand((38, 2))).IsNotNull();
    }

    [Test]
    public async Task A_way_to_a_teams_own_closed_room_ends_at_the_edge()
    {
        var space = Over(Intent());
        var own = WayStop.Named(space, "wool", Whose.Own, "blue").Single();

        await Assert.That(own.Ends.All(TeamWays.Ground(space, "blue").Passable.Contains)).IsTrue();
        await Assert.That(TeamWays.Closed(space, "blue").Any(area => area.Contains(own.Start.X, own.Start.Z))).IsFalse();
    }

    [Test]
    public async Task The_edge_of_a_closed_room_is_on_the_rooms_own_storey()
    {
        var places = (from x in Enumerable.Range(0, Length) from z in Enumerable.Range(0, 5) from y in new[] { 9, 30 } select new WalkPlace(x, z, y)).ToHashSet();
        var intent = Intent() with { Wools = [Intent().Wools![0] with { Spawn = WoolSpawnIntent.At(new Pt(30.5, 30, 1.5)) }] };
        var space = new Space(new WorldProvenance(), Ground: new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, Length, 5)), Standing: Standing.Stated(intent));

        var own = WayStop.Named(space, "wool", Whose.Own, "blue").Single();

        await Assert.That(own.Ends.Select(end => end.Y).Distinct().Single()).IsEqualTo(30);
    }

    [Test]
    public async Task A_wool_behind_the_enemy_spawn_is_closed_to_the_team_that_captures_it()
    {
        var spawn = BlueSpawn with { X = 20.5, Z = 2.5, Height = new Height.Absolute(9), Protection = [new Rectangle(18, 0, 22, 5)] };
        var space = Over(Intent() with { Spawns = [RedSpawn, spawn] });

        await Assert.That(Way(space, "red", PieceKinds.WoolRoom).Cause).IsEqualTo(WalkCauses.Closed);
        await Assert.That(Way(space, "blue", PieceKinds.WoolRoom).Cause).IsNull();
    }

    [Test]
    [Arguments(ZoneEntries.Nobody, "", WalkCauses.Closed)]
    [Arguments(ZoneEntries.Team, "blue", WalkCauses.Closed)]
    [Arguments(ZoneEntries.Team, "red", null)]
    [Arguments(ZoneEntries.Anyone, "", null)]
    public async Task A_zone_across_the_strip_closes_it_to_the_teams_it_names(string enter, string team, string? cause)
    {
        var space = Over(Intent() with { Zones = [new ZoneIntent { Id = "bar", Area = [new Rectangle(12, 0, 14, 5)], Enter = enter, Team = team }] });

        await Assert.That(Way(space, "red", PieceKinds.WoolRoom).Cause).IsEqualTo(cause);
    }

    [Test]
    public async Task A_gap_nobody_bridges_is_no_ground()
    {
        var space = Over(Intent(), ground: x => x is < 10 or > 15);

        await Assert.That(Way(space, "red", PieceKinds.WoolRoom)).IsEqualTo(Way(space, "red", PieceKinds.WoolRoom) with { Cost = null, Cause = WalkCauses.NoGround });
    }

    [Test]
    [Arguments(2, null)]
    [Arguments(16, null)]
    [Arguments(25, WalkCauses.NoGround)]
    [Arguments(39, WalkCauses.Closed)]
    public async Task A_team_walks_to_the_place_it_brings_a_wool_to(int x, string? cause)
    {
        var intent = Intent();
        var wool = intent.Wools![0] with { Monuments = [new MonumentIntent { Team = "red", Location = new Pt(x, 9, 2) }] };
        var space = Over(intent with { Wools = [wool] }, ground: column => cause != WalkCauses.NoGround || column is < 12 or (> 18 and < 32) or > 35);

        await Assert.That(Way(space, "red", PieceKinds.WoolMonument).Cause).IsEqualTo(cause);
        await Assert.That(TeamWays.All(space, MeasureWay.FewestBlocksWalk).Any(way => way.Team == "blue" && way.Word == PieceKinds.WoolMonument)).IsFalse();
    }

    [Test]
    public async Task A_spawn_dropped_into_a_pit_too_deep_to_climb_out_of_has_no_ground_to_walk()
    {
        var space = Over(Intent(), height: x => x < 6 ? 9 : 20);
        var roofed = space with { Ground = space.Ground! with { Clear = space.Ground.Ground.Where(place => place.X < 6).ToDictionary(place => place, _ => 5) } };

        await Assert.That(Way(roofed, "red", PieceKinds.WoolRoom).Cause).IsEqualTo(WalkCauses.NoGround);
    }

    [Test]
    public async Task A_climb_higher_than_the_kit_costs_more_than_it_pays()
    {
        var kit = SpawnKit.Blocks(Intent(), new BuildIntent()).Sum(stack => stack.Amount);

        await Assert.That(Way(Over(Intent(), height: x => x < 20 ? 9 : 9 + kit), "red", PieceKinds.WoolRoom).Cause).IsNull();
        await Assert.That(Way(Over(Intent(), height: x => x < 20 ? 9 : 11 + kit), "red", PieceKinds.WoolRoom).Cause).IsEqualTo(WalkCauses.BeyondTheKit);
    }

    [Test]
    public async Task On_a_map_nobody_builds_on_a_way_that_needs_a_block_is_no_way()
    {
        var flag = new FlagIntent { Name = "middle", Posts = [new FlagPostIntent { Stamp = new PieceId(PieceKinds.FlagPost, "0", 0), X = 20.5, Z = 2.5, Height = new Height.Absolute(11) }] };
        var intent = new MapIntent { Spawns = [RedSpawn, BlueSpawn], Flags = [flag], Build = new BuildIntent() };

        await Assert.That(Way(Over(intent, height: x => x is < 18 or > 22 ? 9 : 10), "red", PieceKinds.FlagPost).Cause).IsNull();
        var raised = Way(Over(intent, height: x => x is < 18 or > 22 ? 9 : 11), "red", PieceKinds.FlagPost);
        await Assert.That(raised.Cost).IsNull();
        await Assert.That(raised.Cause).IsEqualTo(WalkCauses.BeyondTheKit);
    }

    [Test]
    [Arguments(9, WalkCauses.Closed)]
    [Arguments(12, WalkCauses.NoGround)]
    public async Task On_a_map_nobody_builds_on_a_closed_zone_is_the_cause_only_where_players_could_walk_through_it(int step, string cause)
    {
        var flag = new FlagIntent { Name = "middle", Posts = [new FlagPostIntent { Stamp = new PieceId(PieceKinds.FlagPost, "0", 0), X = 25.5, Z = 2.5, Height = new Height.Absolute((int)(step)) }] };
        var zone = new ZoneIntent { Id = "bar", Area = [new Rectangle(12, 0, 14, 5)], Enter = ZoneEntries.Nobody };
        var intent = new MapIntent { Spawns = [RedSpawn, BlueSpawn], Flags = [flag], Zones = [zone], Build = new BuildIntent() };

        await Assert.That(Way(Over(intent, height: x => x is < 18 or > 32 ? 9 : step), "red", PieceKinds.FlagPost).Cause).IsEqualTo(cause);
    }

    [Test]
    public async Task A_score_box_is_asked_of_its_own_team_and_is_spare_where_kills_score()
    {
        var box = new ScoreBoxIntent { Team = "red", Box = new BlockCuboid(12, 9, 1, 14, 11, 3) };
        var intent = new MapIntent { Spawns = [RedSpawn, BlueSpawn], ScoreBoxes = [box], Build = new BuildIntent() };

        await Assert.That(TeamWays.All(Over(intent), MeasureWay.FewestBlocksWalk).Where(way => way.Word == PieceKinds.ScoreBox).Select(way => way.Team)).IsEquivalentTo(["red"]);
        await Assert.That(Way(Over(intent), "red", PieceKinds.ScoreBox).Spare).IsFalse();
        await Assert.That(Way(Over(intent with { KillPoints = 1 }, ground: x => x is < 8 or > 9), "red", PieceKinds.ScoreBox).Spare).IsTrue();
    }

    [Test]
    [Arguments(MeasureWay.ShortestWalk)]
    [Arguments(MeasureWay.FewestBlocksWalk)]
    [Arguments(MeasureWay.WalkOnFoot)]
    [Arguments(MeasureWay.CarefulWalk)]
    public async Task Every_walk_type_is_taken_over_the_ground_of_the_team(MeasureWay walk)
    {
        await Assert.That(TeamWays.All(Over(Intent()), walk).All(way => way.Cost is not null)).IsTrue();
    }

    [Test]
    public async Task Ground_nobody_may_edit_is_named_outside_the_closed_areas_and_only_where_players_build()
    {
        var uneditable = Columns.Of(ColumnRect.FromSize(0, 0, 10, 5));

        var patches = Uneditable.Patches(Over(Intent()) with { Uneditable = uneditable });
        await Assert.That(patches!.Single()).IsEqualTo(Columns.Of(ColumnRect.FromSize(4, 0, 6, 5)));
        await Assert.That(Uneditable.Patches(Over(new MapIntent { Spawns = [RedSpawn], Build = new BuildIntent() }) with { Uneditable = uneditable })).IsNull();
        await Assert.That(Uneditable.Patches(Over(Intent()))).IsNull();
    }
}
