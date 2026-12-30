using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Layout;

/// <summary>The walks between the goals, wools and spawns of a drawn board, held to the limits the built map is held to.</summary>
public sealed class GoalWalkTests
{
    /// <summary>One lane 10 blocks wide down +z from <paramref name="fromZ"/> to <paramref name="length"/> with a spawn room at its end; the half turn is the enemy's.</summary>
    private static TestBoard Lane(int fromZ = -10, int length = 40) => new TestBoard()
        .Land(-5, fromZ, 5, length, 9)
        .Land(-5, length, 5, length + 10, 13)
        .Spawn(new Rectangle(-5, length, 5, length + 10), new Pt(0, 13, length + 5), 180, Side.North);

    private static DestroyableIntent Pillar(double z, double x = 0) => new() { Anchor = new Pt(x, 9, z), Recipe = "pillar-3", Materials = "obsidian" };

    private static readonly TestBoard CloseWools = new TestBoard("none").Land(0, 0, 10, 30, 9)
        .Spawn(new Rectangle(0, 0, 10, 5), new Pt(5, 9, 0), 180, Side.North)
        .Wool(new Rectangle(0, 5, 10, 10), new Pt(5, 9, 10), "red")
        .Wool(new Rectangle(0, 20, 10, 25), new Pt(5, 9, 25), "orange");

    private static Judgement? Broken(TestBoard board, Criterion criterion) =>
        SketchMeasures.Failed(BoardTestSupport.DrawnSpace(board, 1), [criterion]).SingleOrDefault();

    [Test]
    [Arguments(10, false)]
    [Arguments(25, true)]
    [Arguments(35, false)]
    public async Task The_enemy_walks_three_to_four_times_as_far_to_a_goal_as_its_own_team(int z, bool met)
    {
        var broken = Broken(Lane().Monument(Pillar(z)), SpacingCriteria.GoalSpawnRatio);
        await Assert.That(broken is null).IsEqualTo(met);
        if (!met) await Assert.That(broken!.Raised().Rule).IsEqualTo(LayoutRules.ObjectiveSpawnRatio);
    }

    [Test]
    [Arguments(140, false)]
    [Arguments(75, true)]
    [Arguments(10, false)]
    public async Task A_goal_stands_forty_to_ninety_blocks_from_its_own_spawn(int z, bool met)
    {
        var broken = Broken(Lane(length: 150).Monument(Pillar(z)), SpacingCriteria.GoalNearOwnSpawn);
        await Assert.That(broken is null).IsEqualTo(met);
        if (!met) await Assert.That(broken!.Raised().Rule).IsEqualTo(LayoutRules.ObjectiveSpawnDistance);
    }

    [Test]
    [Arguments(30, false)]
    [Arguments(70, true)]
    [Arguments(90, false)]
    public async Task Two_goals_of_a_team_stand_thirty_five_to_sixty_five_blocks_apart(int far, bool met)
    {
        var broken = Broken(Lane(length: 100).Monument(Pillar(20)).Monument(Pillar(far)), SpacingCriteria.OwnGoalsApart);
        await Assert.That(broken is null).IsEqualTo(met);
        if (!met) await Assert.That(broken!.Raised().Rule).IsEqualTo(LayoutRules.OwnObjectiveSpacing);
    }

    [Test]
    [Arguments(10, 40, false)]
    [Arguments(50, 70, true)]
    [Arguments(80, 100, false)]
    public async Task The_goals_of_two_teams_stand_eighty_five_to_a_hundred_and_fifty_blocks_apart(int z, int length, bool met)
    {
        var board = Lane(length: length).Monument(Pillar(z));
        var broken = Broken(board, SpacingCriteria.OpposingGoalsApart);
        await Assert.That(broken is null).IsEqualTo(met);
        if (!met) await Assert.That(broken!.Raised().Rule).IsEqualTo(LayoutRules.OpposingObjectiveSpacing);
        await Assert.That(Broken(board, SpacingCriteria.OwnGoalsApart)).IsNull().Because("the team has one goal");
    }

    [Test]
    public async Task A_goal_no_walk_reaches_is_not_measured_through_the_air()
    {
        var space = BoardTestSupport.DrawnSpace(Lane(fromZ: 20).Land(30, 20, 40, 30, 9).Monument(Pillar(25, 35))
            .Wool(new Rectangle(30, 20, 40, 30), new Pt(35, 9, 25)));
        await Assert.That(SketchMeasures.Failed(space, SpacingCriteria.Walks).Select(judgement => judgement.Measured).OfType<double>()).IsEmpty();
    }

    [Test]
    public async Task A_board_without_goals_is_asked_none_of_the_walks()
    {
        var space = BoardTestSupport.DrawnSpace(Lane(fromZ: 0));
        await Assert.That(SpacingCriteria.Walks.SelectMany(criterion => Judge.Ask(space, criterion))).IsEmpty();
    }

    [Test]
    public async Task Wools_of_one_team_too_near_each_other_or_its_spawn_are_complaints_that_name_the_walk()
    {
        var apart = Broken(CloseWools, SpacingCriteria.WoolsApart)!;
        await Assert.That(apart.Measured).IsEqualTo(15);
        await Assert.That(apart.Raised().Rule).IsEqualTo(LayoutRules.WoolWoolDistance);
        await Assert.That(Broken(CloseWools, SpacingCriteria.WoolFromSpawn)!.Measured).IsEqualTo(10);

        var one = BoardTestSupport.DrawnSpace(new TestBoard("none").Land(0, 0, 10, 10, 9).Wool(new Rectangle(0, 0, 10, 10), new Pt(5, 9, 5)));
        await Assert.That(Judge.Ask(one, SpacingCriteria.WoolsApart).All(judgement => judgement.Met)).IsTrue();
    }

    [Test]
    [Arguments("four-team-wool-two-sided")]
    [Arguments("isolated-spawn")]
    [Arguments("rotate-wide-frontline")]
    public async Task A_teaching_board_meets_the_walks(string fixture)
    {
        await Assert.That(SketchMeasures.Failed(BoardTestSupport.FixtureSpace(fixture), SpacingCriteria.Walks)).IsEmpty();
    }
}
