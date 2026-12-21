using PgmStudio.Build.Dressing;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class SpacingCriteriaTests
{
    private const int Length = 120;

    private static readonly StampId Red = new(ThingKinds.Destroyable, "middle", 0);
    private static readonly StampId Blue = new(ThingKinds.Destroyable, "middle", 1);

    private static IReadOnlyList<Judgement> Judge(int redX, IReadOnlyList<StrokeRoute>? routes = null, int moatX = int.MinValue)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var places = new HashSet<WalkPlace>();
        for (var x = 0; x <= Length; x++)
            for (var z = 0; z <= 4; z++)
            {
                if (x >= moatX && x < moatX + 4) continue;
                places.Add(new WalkPlace(x, z, 10));
                world.SetBlock(x, 0, z, Blocks.Bedrock);
            }
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(0, 0, Length + 1, 5),
            Clear: places.ToDictionary(place => place, _ => 3));
        record.Claim([(redX, 2)], RecordFixtures.Courses([(redX, 2)], 14, 16), Red, ObjectiveStamper.BodyPart);
        record.Claim([(Length - redX, 2)], RecordFixtures.Courses([(Length - redX, 2)], 14, 16), Blue, ObjectiveStamper.BodyPart);
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", Stamp = new StampId(ThingKinds.Spawn, "end", 0), Point = new Pt(0.5, 10, 2.5) },
                new SpawnIntent { Team = "blue", Stamp = new StampId(ThingKinds.Spawn, "end", 1), Point = new Pt(Length + 0.5, 10, 2.5) },
            ],
            Destroyables =
            [
                new DestroyableIntent { Owner = "red", Stamp = Red },
                new DestroyableIntent { Owner = "blue", Stamp = Blue },
            ],
        };
        return SpacingCriteria.Judge(world, record, intent, ground, routes ?? []);
    }

    [Test]
    public async Task Monuments_by_the_middle_stand_too_near_each_other_and_in_front_of_their_land()
    {
        var faults = Judge(redX: 55).Where(fault => fault.Subject == Red.ToString()).Select(fault => fault.Criterion.Name).ToList();

        await Assert.That(faults).Contains("opposingGoalsApart");
        await Assert.That(faults).Contains(SpacingCriteria.GoalBehindFront.Name);
    }

    [Test]
    public async Task Monuments_well_back_keep_the_front_clear_and_the_teams_apart()
    {
        var faults = Judge(redX: 15).Select(fault => fault.Criterion.Name).ToList();

        await Assert.That(faults).DoesNotContain("opposingGoalsApart");
        await Assert.That(faults).DoesNotContain(SpacingCriteria.GoalBehindFront.Name);
    }

    [Test]
    public async Task A_goal_no_laid_path_comes_near_is_off_the_paths()
    {
        var path = new StrokeRoute(new StampId(ThingKinds.Stroke, "lane", 0), ClaimsGround: true, [.. Enumerable.Range(0, 20).Select(x => (x, 2))]);

        var faults = Judge(redX: 15, [path]).Where(fault => fault.Criterion == SpacingCriteria.GoalOnAPath).Select(fault => fault.Subject).ToList();

        await Assert.That(faults).IsEquivalentTo([Blue.ToString()]);
    }

    [Test]
    public async Task A_goal_its_own_team_cannot_walk_to_is_not_walked_to()
    {
        var faults = Judge(redX: 15, moatX: 108).Where(fault => fault.Criterion == SpacingCriteria.GoalWalkedTo).Select(fault => fault.Subject).ToList();

        await Assert.That(faults).IsEquivalentTo([Blue.ToString(), Red.ToString()]);
    }
}
