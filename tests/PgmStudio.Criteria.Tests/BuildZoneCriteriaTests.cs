using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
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

    private static HashSet<(int X, int Z)> Box(int minX, int minZ, int lastX, int lastZ) =>
        [.. Enumerable.Range(minX, lastX - minX + 1).SelectMany(x => Enumerable.Range(minZ, lastZ - minZ + 1).Select(z => (x, z)))];

    private static ZoneStatements Zone(HashSet<(int X, int Z)> zone, bool overVoid = true) =>
        new(zone, [(2, 10)], [(31, 10)], overVoid);

    private static List<Judgement> Failing(VoxelWorld world, ZoneStatements statements) =>
        [.. BuildZoneCriteria.Judge(world, new WorldProvenance(), statements).Judgements.Where(judgement => !judgement.Met)];

    [Test]
    public async Task A_zone_across_the_whole_front_meets_every_criterion()
    {
        var failing = Failing(Coasts(), Zone(Box(10, 0, 23, 19)));
        await Assert.That(failing).IsEmpty();
    }

    [Test]
    public async Task A_zone_stopping_short_at_one_end_does_not_close_the_front()
    {
        var failing = Failing(Coasts(), Zone(Box(10, 0, 23, 13)));
        await Assert.That(failing.Select(judgement => judgement.Criterion)).Contains(BuildZoneCriteria.ZoneClosesFront);
        await Assert.That(At(failing.Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneClosesFront))).IsEqualTo((16, 13));
    }

    [Test]
    public async Task A_zone_wholly_over_ground_lies_over_no_void()
    {
        var zone = Box(10, 0, 23, 19);
        zone.UnionWith(Box(0, 0, 3, 3));
        var failing = Failing(Coasts(), Zone(zone));
        await Assert.That(failing.Select(judgement => (judgement.Criterion, At(judgement))))
            .IsEquivalentTo(new[] { (BuildZoneCriteria.ZoneOverVoid, (0, 0)) });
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
        var (judgements, front) = BuildZoneCriteria.Judge(Coasts(), new WorldProvenance(), Zone(Box(0, 0, 3, 3), overVoid: false));
        await Assert.That(judgements).IsEmpty();
        await Assert.That(front).IsNull();
    }

    private static VoxelWorld Strait()
    {
        var world = new VoxelWorld();
        for (var x = -30; x <= 30; x++)
            for (var z = -30; z <= 30; z++)
                if (Math.Abs(x + z) > 10) world.SetBlock(x, 0, z, Blocks.Bedrock);
        return world;
    }

    private static HashSet<(int X, int Z)> StraitZone(int reach) =>
        [.. Enumerable.Range(-30, 61).SelectMany(x => Enumerable.Range(-30, 61).Select(z => (x, z)))
            .Where(cell => Math.Abs(cell.x + cell.z) <= 10 && Math.Abs(cell.x - cell.z) <= reach)];

    [Test]
    public async Task A_strait_on_a_slant_is_read_across_the_line_between_the_teams()
    {
        var whole = BuildZoneCriteria.Judge(Strait(), new WorldProvenance(), new ZoneStatements(StraitZone(60), [(-20, -20)], [(20, 20)], true));
        var shortZone = BuildZoneCriteria.Judge(Strait(), new WorldProvenance(), new ZoneStatements(StraitZone(30), [(-20, -20)], [(20, 20)], true));

        await Assert.That(whole.Front!.Axis).IsEqualTo("slant");
        await Assert.That(whole.Judgements.Where(judgement => !judgement.Met)).IsEmpty();
        await Assert.That(shortZone.Judgements.Where(judgement => !judgement.Met).Select(judgement => judgement.Criterion))
            .Contains(BuildZoneCriteria.ZoneClosesFront);
    }

    private static WalkGround CoastGround() =>
        WalkGround.Over(new HashSet<(int X, int Z)>([.. Box(0, 0, 9, 19), .. Box(24, 0, 33, 19)]));

    private static ZoneStatements WithSpawns(HashSet<(int X, int Z)> zone) =>
        new(zone, [(2, 10)], [(31, 10)], true, [new Pt(2, 0, 10), new Pt(31, 0, 10)]);

    private static WorldProvenance Rooms(string kind, int minX, int minZ, int maxX, int maxZ)
    {
        var record = new WorldProvenance();
        record.ClaimRect(minX, minZ, maxX, maxZ, 10, 14, new StampId(kind, "red", 0));
        return record;
    }

    [Test]
    public async Task A_zone_piece_no_spawn_walks_to_is_not_reachable()
    {
        var zone = Box(10, 0, 23, 19);
        zone.UnionWith(Box(15, 30, 18, 33));
        var failing = BuildZoneCriteria.Judge(Coasts(), new WorldProvenance(), WithSpawns(zone), CoastGround()).Judgements
            .Where(judgement => !judgement.Met && judgement.Criterion == BuildZoneCriteria.ZoneReachable).ToList();
        await Assert.That(failing.Select(judgement => At(judgement))).IsEquivalentTo(new[] { (15, 30) });
    }

    [Test]
    public async Task A_zone_touching_a_spawn_room_or_near_a_wool_room_is_not_off_the_objectives()
    {
        var touching = BuildZoneCriteria.Judge(Coasts(), Rooms(ThingKinds.Spawn, 6, 0, 9, 3), WithSpawns(Box(10, 0, 23, 19))).Judgements
            .Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneOffObjectives);
        var near = BuildZoneCriteria.Judge(Coasts(), Rooms(ThingKinds.WoolRoom, 0, 15, 3, 19), WithSpawns(Box(10, 0, 23, 19))).Judgements
            .Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneOffObjectives);
        var clear = BuildZoneCriteria.Judge(Coasts(), Rooms(ThingKinds.Spawn, 0, 0, 3, 3), WithSpawns(Box(10, 0, 23, 19))).Judgements
            .Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneOffObjectives);

        await Assert.That(touching.Met).IsFalse();
        await Assert.That(near.Met).IsFalse();
        await Assert.That(clear.Met).IsTrue();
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

        var pits = BuildZoneCriteria.Judge(world, new WorldProvenance(), Zone(zone)).Judgements
            .Where(judgement => judgement.Criterion == BuildZoneCriteria.PitWhollyZoned).ToList();

        await Assert.That(pits.Select(pit => (At(pit), pit.Met))).IsEquivalentTo([((3, 3), false), ((20, 3), true)]);
    }

    [Test]
    public async Task Void_ringing_an_island_is_no_pit()
    {
        var world = new VoxelWorld();
        foreach (var (x, z) in Box(0, 0, 19, 19)) world.SetBlock(x, 0, z, Blocks.Stone);
        foreach (var (x, z) in Box(3, 3, 16, 16)) world.SetBlock(x, 0, z, Blocks.Air);
        foreach (var (x, z) in Box(8, 8, 11, 11)) world.SetBlock(x, 0, z, Blocks.Stone);

        var pits = BuildZoneCriteria.Judge(world, new WorldProvenance(), Zone(Box(3, 8, 7, 11))).Judgements
            .Where(judgement => judgement.Criterion == BuildZoneCriteria.PitWhollyZoned);

        await Assert.That(pits).IsEmpty();
    }

    private static (int X, int Z) At(Judgement judgement) => (judgement.Blocks[0].X, judgement.Blocks[0].Z);
}
