using PgmStudio.Minecraft.Anvil;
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

    private static List<ZoneJudgement> Failing(VoxelWorld world, ZoneStatements statements) =>
        [.. BuildZoneCriteria.Judge(world, statements).Judgements.Where(judgement => !judgement.Met)];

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
        await Assert.That(failing.Single(judgement => judgement.Criterion == BuildZoneCriteria.ZoneClosesFront).At).IsEqualTo((16, 13));
    }

    [Test]
    public async Task A_zone_wholly_over_ground_lies_over_no_void()
    {
        var zone = Box(10, 0, 23, 19);
        zone.UnionWith(Box(0, 0, 3, 3));
        var failing = Failing(Coasts(), Zone(zone));
        await Assert.That(failing.Select(judgement => (judgement.Criterion, judgement.At)))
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
        var (judgements, front) = BuildZoneCriteria.Judge(Coasts(), Zone(Box(0, 0, 3, 3), overVoid: false));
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
        var whole = BuildZoneCriteria.Judge(Strait(), new ZoneStatements(StraitZone(60), [(-20, -20)], [(20, 20)], true));
        var shortZone = BuildZoneCriteria.Judge(Strait(), new ZoneStatements(StraitZone(30), [(-20, -20)], [(20, 20)], true));

        await Assert.That(whole.Front!.Axis).IsEqualTo("slant");
        await Assert.That(whole.Judgements.Where(judgement => !judgement.Met)).IsEmpty();
        await Assert.That(shortZone.Judgements.Where(judgement => !judgement.Met).Select(judgement => judgement.Criterion))
            .Contains(BuildZoneCriteria.ZoneClosesFront);
    }
}
