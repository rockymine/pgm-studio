using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Criteria.Tests;

public sealed class BuildZoneCriteriaTests
{
    private static VoxelWorld Coasts()
    {
        var world = new VoxelWorld();
        for (var z = 0; z < 20; z++)
            for (var x = 0; x < 34; x++)
                if (x < 10 || x >= 24) world.SetBlock(x, 0, z, Blocks.Bedrock);
        return world;
    }

    private static HashSet<Column> Box(int minX, int minZ, int lastX, int lastZ) =>
        [.. Enumerable.Range(minX, lastX - minX + 1).SelectMany(x => Enumerable.Range(minZ, lastZ - minZ + 1).Select(z => (x, z)))];

    private static MapIntent Zone(HashSet<Column> zone, string mode = BuildModes.Void, int redX = 2, int redZ = 10, int blueX = 31, int blueZ = 10) => new()
    {
        Teams = [new TeamDef { Id = "red" }, new TeamDef { Id = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", X = redX, Z = redZ }, new SpawnIntent { Team = "blue", X = blueX, Z = blueZ },
        ],
        Build = new BuildIntent { Mode = mode, Areas = [.. zone.Select(cell => PieceArea.Rectangle(cell.X, cell.Z, cell.X + 1, cell.Z + 1))] },
    };

    private static IReadOnlyList<Judgement> Judge(VoxelWorld world, MapIntent intent, WorldProvenance? record = null, WalkGround? ground = null) =>
        CriteriaCatalogue.Judge(new Space(record ?? new WorldProvenance(), world, ground, Standing: Standing.Stated(intent)), BuildZoneCriteria.All);

    private static List<Judgement> Failing(VoxelWorld world, MapIntent intent) => [.. Judge(world, intent).Where(judgement => !judgement.Met)];

    [Test]
    public async Task A_zone_across_the_whole_front_meets_every_criterion()
    {
        var failing = Failing(Coasts(), Zone(Box(10, 0, 23, 19)));
        await Assert.That(failing).IsEmpty();
    }

    [Test]
    [Arguments(12, true)]
    [Arguments(11, false)]
    public async Task A_zone_crosses_the_front_from_three_fifths_of_it_up(int rows, bool met)
    {
        var failing = Failing(Coasts(), Zone(Box(10, 0, 23, rows - 1)));
        await Assert.That(failing.All(judgement => judgement.Criterion != BuildZoneCriteria.FrontIsCrossed)).IsEqualTo(met);
        if (!met) await Assert.That(At(failing.Single(judgement => judgement.Criterion == BuildZoneCriteria.FrontIsCrossed))).IsEqualTo((16, rows));
    }

    [Test]
    [Arguments(0, 0, false)]
    [Arguments(8, 0, false)]
    [Arguments(8, 5, true)]
    [Arguments(14, 0, true)]
    public async Task Land_and_zone_cross_the_front_together_and_wide_land_needs_no_zone(int land, int zone, bool met)
    {
        var world = Coasts();
        foreach (var (x, z) in Box(10, 0, 23, land - 1)) world.SetBlock(x, 0, z, Blocks.Bedrock);
        var asked = Failing(world, Zone(zone == 0 ? [] : Box(10, land, 23, land + zone - 1)));

        await Assert.That(asked.All(judgement => judgement.Criterion != BuildZoneCriteria.FrontIsCrossed)).IsEqualTo(met);
    }

    [Test]
    public async Task Two_zones_at_the_ends_of_the_front_cross_it_with_void_between_them()
    {
        var zone = Box(10, 0, 23, 4);
        zone.UnionWith(Box(10, 15, 23, 19));
        await Assert.That(Failing(Coasts(), Zone(zone)).Select(judgement => judgement.Criterion)).DoesNotContain(BuildZoneCriteria.FrontIsCrossed);
    }

    [Test]
    [Arguments(17, true)]
    [Arguments(16, false)]
    public async Task A_straight_front_lies_along_its_zone_save_three_blocks(int rows, bool met)
    {
        var asked = Judge(Coasts(), Zone(Box(10, 0, 23, rows - 1))).Where(judgement => judgement.Criterion == BuildZoneCriteria.StraightFrontCovered).ToList();

        await Assert.That(asked.Count).IsEqualTo(2);
        await Assert.That(asked.All(judgement => judgement.Met == met)).IsTrue();
        if (!met) await Assert.That(asked.All(judgement => judgement.Measured == 20 - rows)).IsTrue();
    }

    [Test]
    public async Task A_zone_may_end_where_the_land_steps_back()
    {
        var world = Coasts();
        foreach (var (x, z) in Box(8, 5, 9, 14).Concat(Box(24, 5, 25, 14))) world.SetBlock(x, 0, z, Blocks.Air);
        var arms = Box(10, 0, 23, 4).Concat(Box(10, 15, 23, 19)).ToHashSet();

        await Assert.That(Failing(world, Zone(arms)).Select(judgement => judgement.Criterion)).DoesNotContain(BuildZoneCriteria.StraightFrontCovered);
        await Assert.That(Failing(Coasts(), Zone(arms)).Select(judgement => judgement.Criterion)).Contains(BuildZoneCriteria.StraightFrontCovered);
    }

    [Test]
    public async Task A_straight_coast_facing_only_void_needs_no_zone()
    {
        var world = Coasts();
        foreach (var (x, z) in Box(24, 10, 33, 19)) world.SetBlock(x, 0, z, Blocks.Air);

        await Assert.That(Failing(world, Zone(Box(10, 0, 23, 9), blueZ: 5)).Select(judgement => judgement.Criterion)).DoesNotContain(BuildZoneCriteria.StraightFrontCovered);
    }

    [Test]
    public async Task A_straight_coast_beside_the_front_needs_no_zone()
    {
        var world = Coasts();
        foreach (var (x, z) in Box(0, 6, 9, 12)) world.SetBlock(x, 0, z, Blocks.Air);
        var zone = Box(10, 0, 23, 19).Concat(Box(8, 6, 9, 12)).ToHashSet();

        await Assert.That(Failing(world, Zone(zone, redZ: 2)).Select(judgement => judgement.Criterion)).DoesNotContain(BuildZoneCriteria.StraightFrontCovered);
    }

    [Test]
    public async Task Halves_joined_by_ground_need_no_zone_along_a_straight_front()
    {
        var world = Coasts();
        foreach (var (x, z) in Box(10, 0, 23, 11)) world.SetBlock(x, 0, z, Blocks.Bedrock);

        await Assert.That(Judge(world, Zone(Box(10, 12, 23, 14))).Select(judgement => judgement.Criterion)).DoesNotContain(BuildZoneCriteria.StraightFrontCovered);
    }

    [Test]
    public async Task Land_stopping_short_of_a_wool_room_leaves_a_void_slit()
    {
        var walled = Zone(Box(10, 0, 23, 19)) with
        {
            Wools = [new WoolIntent { Id = "red-wool", Owner = "red", Spawn = WoolSpawnIntent.At(new Pt(5, 0, 26)), Protection = [new RegionRing([[2, 23], [9, 23], [9, 30], [2, 30]])] }],
        };
        var slit = Failing(Coasts(), walled).Single(judgement => judgement.Criterion == BuildZoneCriteria.NoVoidSlit);

        await Assert.That(At(slit)).IsEqualTo((2, 20));
        await Assert.That(slit.Measured).IsEqualTo(3);
    }

    [Test]
    public async Task A_zone_wholly_over_ground_lies_over_no_void()
    {
        var zone = Box(10, 0, 23, 19);
        zone.UnionWith(Box(0, 0, 3, 3));
        var failing = Failing(Coasts(), Zone(zone));
        await Assert.That(failing.Select(judgement => (judgement.Criterion, At(judgement))))
            .IsEquivalentTo(new (Criterion, Column)[] { (BuildZoneCriteria.ZoneOverVoid, (0, 0)) });
    }

    [Test]
    public async Task Two_zone_pieces_meeting_at_a_corner_share_no_face()
    {
        var zone = Box(10, 0, 23, 19);
        zone.UnionWith(Box(24, 20, 27, 23));
        var failing = Failing(Coasts(), Zone(zone));
        await Assert.That(failing.Select(judgement => judgement.Criterion)).Contains(BuildZoneCriteria.ZonesShareAFace);
    }

    [Test]
    public async Task A_map_built_anywhere_judges_no_zone()
    {
        var space = new Space(new WorldProvenance(), Coasts(), Standing: Standing.Stated(Zone(Box(0, 0, 3, 3), BuildModes.Never)));
        await Assert.That(CriteriaCatalogue.Judge(space, BuildZoneCriteria.All)).IsEmpty();
        await Assert.That(BuildZones.Front(space)).IsNull();
    }

    private static VoxelWorld Strait()
    {
        var world = new VoxelWorld();
        for (var x = -30; x <= 30; x++)
            for (var z = -30; z <= 30; z++)
                if (Math.Abs(x + z) > 10) world.SetBlock(x, 0, z, Blocks.Bedrock);
        return world;
    }

    private static HashSet<Column> StraitZone(int reach) =>
        [.. Enumerable.Range(-30, 61).SelectMany(x => Enumerable.Range(-30, 61).Select(z => (x, z)))
            .Where(cell => Math.Abs(cell.x + cell.z) <= 10 && Math.Abs(cell.x - cell.z) <= reach)];

    [Test]
    public async Task A_strait_on_a_slant_is_read_across_the_line_between_the_teams()
    {
        var whole = Zone(StraitZone(60), redX: -20, redZ: -20, blueX: 20, blueZ: 20);
        var shortZone = Failing(Strait(), Zone(StraitZone(20), redX: -20, redZ: -20, blueX: 20, blueZ: 20));

        await Assert.That(BuildZones.Front(new Space(new WorldProvenance(), Strait(), Standing: Standing.Stated(whole)))!.Axis).IsEqualTo("slant");
        await Assert.That(Failing(Strait(), whole)).IsEmpty();
        await Assert.That(shortZone.Select(judgement => judgement.Criterion))
            .Contains(BuildZoneCriteria.FrontIsCrossed);
    }

    private static WalkGround CoastGround() =>
        WalkGround.Over(new HashSet<Column>([.. Box(0, 0, 9, 19), .. Box(24, 0, 33, 19)]));

    private static WorldProvenance Rooms(string kind, int minX, int minZ, int maxX, int maxZ)
    {
        var record = new WorldProvenance();
        record.LayRect(minX, minZ, maxX, maxZ, 10, 14, new PieceId(kind, "red", 0));
        return record;
    }

    [Test]
    public async Task A_zone_piece_no_spawn_walks_to_is_not_reachable()
    {
        var zone = Box(10, 0, 23, 19);
        zone.UnionWith(Box(15, 30, 18, 33));
        var failing = Judge(Coasts(), Zone(zone), ground: CoastGround())
            .Where(judgement => !judgement.Met && judgement.Criterion == BuildZoneCriteria.ZoneReachable).ToList();
        await Assert.That(failing.Select(judgement => At(judgement))).IsEquivalentTo(new Column[] { (15, 30) });
    }

    [Test]
    public async Task A_zone_touching_a_spawn_room_is_not_off_the_spawn_rooms_and_a_wool_room_is_another_rules()
    {
        var touching = Judge(Coasts(), Zone(Box(10, 0, 23, 19)), Rooms(PieceKinds.Spawn, 6, 0, 9, 3))
            .Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneOffSpawnRooms);
        var walled = Zone(Box(10, 0, 23, 19)) with { Wools = [new WoolIntent { Id = "red-wool", Owner = "red", Spawn = WoolSpawnIntent.At(new Pt(2, 0, 17)) }] };
        var near = Judge(Coasts(), walled, Rooms(PieceKinds.WoolRoom, 0, 15, 3, 19))
            .Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneOffSpawnRooms);
        var clear = Judge(Coasts(), Zone(Box(10, 0, 23, 19)), Rooms(PieceKinds.Spawn, 0, 0, 3, 3))
            .Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneOffSpawnRooms);

        await Assert.That(touching.Met).IsFalse();
        await Assert.That(near.Met).IsTrue();
        await Assert.That(clear.Met).IsTrue();
    }

    [Test]
    [Arguments(PieceKinds.Spawn, false)]
    [Arguments(PieceKinds.WoolRoom, true)]
    public async Task A_zone_is_held_off_the_rooms_its_criterion_names_and_no_other(string named, bool met)
    {
        var space = new Space(Rooms(PieceKinds.Spawn, 6, 0, 9, 3), Coasts(), Standing: Standing.Stated(Zone(Box(10, 0, 23, 19))));
        var asked = BuildZoneCriteria.ZoneOffSpawnRooms with { Against = named };

        await Assert.That(PgmStudio.Criteria.Judge.Ask(space, asked).Single().Met).IsEqualTo(met);
    }

    [Test]
    public async Task A_zone_stopping_blocks_short_of_a_coast_leaves_a_void_slit()
    {
        var slit = Failing(Coasts(), Zone(Box(12, 0, 23, 19)));
        var whole = Failing(Coasts(), Zone(Box(10, 0, 23, 19)));
        await Assert.That(At(slit.Single(judgement => judgement.Criterion == BuildZoneCriteria.NoVoidSlit))).IsEqualTo((10, 0));
        await Assert.That(whole.Select(judgement => judgement.Criterion)).DoesNotContain(BuildZoneCriteria.NoVoidSlit);
    }

    [Test]
    public async Task A_pit_half_in_the_build_zone_is_not_wholly_zoned_and_one_wholly_in_it_is()
    {
        var world = new VoxelWorld();
        foreach (var (x, z) in Box(0, 0, 29, 9)) world.SetBlock(x, 0, z, Blocks.Stone);
        foreach (var (x, z) in Box(3, 3, 6, 6).Concat(Box(20, 3, 23, 6))) world.SetBlock(x, 0, z, Blocks.Air);
        var zone = Box(2, 2, 4, 7).Concat(Box(19, 2, 24, 7)).ToHashSet();

        var pits = Judge(world, Zone(zone))
            .Where(judgement => judgement.Criterion == BuildZoneCriteria.PitWhollyZoned).ToList();

        await Assert.That(pits.Select(pit => (At(pit), pit.Met))).IsEquivalentTo(new (Column, bool)[] { ((3, 3), false), ((20, 3), true) });
    }

    [Test]
    public async Task Void_ringing_an_island_is_no_pit()
    {
        var world = new VoxelWorld();
        foreach (var (x, z) in Box(0, 0, 19, 19)) world.SetBlock(x, 0, z, Blocks.Stone);
        foreach (var (x, z) in Box(3, 3, 16, 16)) world.SetBlock(x, 0, z, Blocks.Air);
        foreach (var (x, z) in Box(8, 8, 11, 11)) world.SetBlock(x, 0, z, Blocks.Stone);

        var pits = Judge(world, Zone(Box(3, 8, 7, 11)))
            .Where(judgement => judgement.Criterion == BuildZoneCriteria.PitWhollyZoned);

        await Assert.That(pits).IsEmpty();
    }

    private static Column At(Judgement judgement) => (judgement.Where[0].X, judgement.Where[0].Z);
}
