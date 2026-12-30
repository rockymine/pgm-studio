using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class SpacingCriteriaTests
{
    private const int Length = 120;

    private static readonly PieceId Red = new(PieceKinds.Destroyable, "middle", 0);
    private static readonly PieceId Blue = new(PieceKinds.Destroyable, "middle", 1);

    private static IReadOnlyList<Judgement> Judge(int redX, IReadOnlyList<Column>? path = null, int step = int.MaxValue) =>
        Failing.Of(Board(redX, path, step), SpacingCriteria.All);

    private static Space Board(int redX, IReadOnlyList<Column>? path = null, int step = int.MaxValue, int missing = -1)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var places = new HashSet<WalkPlace>();
        for (var x = 0; x <= Length; x++)
            for (var z = 0; z <= 4 && x != missing; z++)
            {
                places.Add(new WalkPlace(x, z, x < step ? 10 : 13));
                world.SetBlock(x, 0, z, Blocks.Bedrock);
            }
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(0, 0, Length + 1, 5),
            Clear: places.ToDictionary(place => place, _ => 8));
        record.Lay([(redX, 2)], 14, 16, Red, StampParts.Body);
        record.Lay([(Length - redX, 2)], 14, 16, Blue, StampParts.Body);
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", Stamp = new PieceId(PieceKinds.Spawn, "end", 0), X = 0.5, Z = 2.5, Height = new Height.Absolute(10) },
                new SpawnIntent { Team = "blue", Stamp = new PieceId(PieceKinds.Spawn, "end", 1), X = Length + 0.5, Z = 2.5, Height = new Height.Absolute(10) },
            ],
            Destroyables =
            [
                new DestroyableIntent { Owner = "red", Stamp = Red },
                new DestroyableIntent { Owner = "blue", Stamp = Blue },
            ],
        };
        if (path is not null) record.Road(new PieceId(PieceKinds.Path, "lane", 0), path, 0);
        return new Space(record, world, ground, Standing: Standing.Stated(intent));
    }

    [Test]
    public async Task Monuments_by_the_middle_stand_too_near_each_other_and_in_front_of_their_land()
    {
        var faults = Judge(redX: 55).Where(fault => fault.Subject.ToString() == Red.ToString()).Select(fault => fault.Criterion.Name).ToList();

        await Assert.That(faults).Contains("opposing goals apart");
        await Assert.That(faults).Contains(SpacingCriteria.GoalBehindFront.Name);
    }

    [Test]
    public async Task Monuments_well_back_keep_the_front_clear_and_the_teams_apart()
    {
        var faults = Judge(redX: 15).Select(fault => fault.Criterion.Name).ToList();

        await Assert.That(faults).DoesNotContain("opposing goals apart");
        await Assert.That(faults).DoesNotContain(SpacingCriteria.GoalBehindFront.Name);
    }

    [Test]
    public async Task A_goal_no_laid_path_comes_near_is_off_the_paths()
    {
        var faults = Judge(redX: 15, [.. Enumerable.Range(0, 20).Select(x => (x, 2))]).Where(fault => fault.Criterion == SpacingCriteria.GoalOnAPath).Select(fault => fault.Subject.ToString()).ToList();

        await Assert.That(faults).IsEquivalentTo([Blue.ToString()]);
    }

    [Test]
    public async Task A_goal_its_own_team_climbs_to_on_placed_blocks_is_not_walked_to()
    {
        var faults = Judge(redX: 15, step: 12).Where(fault => fault.Criterion == SpacingCriteria.GoalWalkedTo).Select(fault => fault.Subject.ToString()).ToList();

        await Assert.That(faults).IsEquivalentTo([Red.ToString()]);
    }

    [Test]
    [Arguments(-1, true)]
    [Arguments(12, false)]
    public async Task A_goal_no_walk_reaches_is_judged_by_no_walk(int missing, bool judged)
    {
        string[] own = [SpacingCriteria.GoalNearOwnSpawn.Name, SpacingCriteria.GoalSpawnRatio.Name];

        var names = CriteriaCatalogue.Judge(Board(redX: 15, missing: missing), SpacingCriteria.Walks)
            .Where(judgement => judgement.Subject.ToString() == Red.ToString()).Select(judgement => judgement.Criterion.Name).ToList();

        await Assert.That(own.Count(names.Contains)).IsEqualTo(judged ? own.Length : 0);
    }
}
