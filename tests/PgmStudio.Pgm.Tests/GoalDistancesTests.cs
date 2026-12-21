using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Tests;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// The destroy-goal walk read: own-spawn and enemy-spawn distances in blocks over the fanned closure, the
/// enemy÷own ratio, and the walk between one goal and another. A measurement surface — the judging is the
/// goal terms' (GO1–GO4) — so what is asserted here is the geometry: the walk is the rectilinear traversal,
/// the enemy leg crosses the axis onto the fanned image, a goal the closure cannot reach answers null rather
/// than a straight-line invention, and both readings are laid over one closure.
/// </summary>
public sealed class GoalDistancesTests
{
    /// <summary>One lane 10 blocks wide down +z from <paramref name="fromZ"/> to <paramref name="length"/>, and
    /// a spawn room 10 deep at its far end; the rot_180 image is the enemy's half, joined over the axis when the
    /// lane starts behind it.</summary>
    internal static TestBoard Lane(int fromZ = -10, int length = 40) => new TestBoard()
        .Land(-5, fromZ, 5, length, 9)
        .Land(-5, length, 5, length + 10, 13)
        .Spawn(new Rectangle(-5, length, 5, length + 10), new Pt(0, 13, length + 5), 180, Side.North);

    /// <summary>A pillar-3 of obsidian on the lane at <paramref name="x"/>, <paramref name="z"/>.</summary>
    internal static DestroyableIntent Pillar(double x, double z) =>
        new() { Anchor = new Pt(x, 9, z), Style = "pillar-3", Materials = "obsidian" };

    [Test]
    public async Task A_lane_board_reads_a_ratio_above_one_over_the_walk()
    {
        // One lane down +z: spawn at the back, monument forward of it — the destroy topology. The enemy
        // spawn is the rot_180 image at the far end, so its walk to this goal is the lane's whole length.
        var plan = Lane().Monument(Pillar(0, 10));

        var walks = GoalDistances.Read(BoardTestSupport.SketchContext(plan).GoalGround);

        await Assert.That(walks.Count).IsEqualTo(1);
        var walk = walks[0];
        await Assert.That(walk.Kind).IsEqualTo("destroyable");
        await Assert.That(walk.OwnSpawnBlocks!.Value).IsGreaterThan(0);
        await Assert.That(walk.EnemySpawnBlocks!.Value).IsGreaterThan(walk.OwnSpawnBlocks.Value);
        await Assert.That(walk.Ratio!.Value).IsGreaterThan(1);
    }

    [Test]
    public async Task A_goal_the_closure_cannot_reach_answers_null_not_a_straight_line()
    {
        // The goal stands on its own island, no zone bridges it: the walk does not exist, and the read says
        // so instead of measuring through the air.
        var plan = Lane(fromZ: 20).Land(30, 20, 40, 30, 9).Monument(Pillar(35, 25));

        var walks = GoalDistances.Read(BoardTestSupport.SketchContext(plan).GoalGround);

        await Assert.That(walks.Count).IsEqualTo(1);
        await Assert.That(walks[0].OwnSpawnBlocks).IsNull();
        await Assert.That(walks[0].Ratio).IsNull();
    }

    [Test]
    public async Task A_board_with_no_goal_reads_empty()
    {
        var plan = new TestBoard().Land(-5, 40, 5, 50, 9)
            .Spawn(new Rectangle(-5, 40, 5, 50), new Pt(0, 9, 45), 180, Side.North);

        await Assert.That(GoalDistances.Read(BoardTestSupport.SketchContext(plan).GoalGround)).IsEmpty();
    }

    // ── the goal-to-goal walk (GO2, GO3) ──────────────────────────────────────────────────────────────

    /// <summary>A lane with two goals on it, the second forward of the first. Their own pair and both
    /// against the images are what `Pairs` answers.</summary>
    private static TestBoard TwoGoalLane() => Lane().Monument(Pillar(0, 30)).Monument(Pillar(0, 5));

    [Test]
    public async Task Each_pair_of_goals_is_stated_once_and_the_images_are_the_opposing_ones()
    {
        // Two authored goals: one own pair, and three opposing ones — each against the other's image and
        // each against its own. Stating a pair twice would double-count it in the term that reads the list.
        var pairs = GoalDistances.Pairs(BoardTestSupport.SketchContext(TwoGoalLane()).GoalGround);

        await Assert.That(pairs.Count(pair => !pair.Opposing)).IsEqualTo(1);
        await Assert.That(pairs.Count(pair => pair.Opposing)).IsEqualTo(3);
        var own = pairs.Single(pair => !pair.Opposing);
        await Assert.That(new[] { own.From, own.To }.Order().ToList()).IsEquivalentTo(["destroyable-red", "destroyable-red-2"]);
    }

    [Test]
    public async Task A_goal_stands_further_from_its_own_image_than_from_the_goal_beside_it()
    {
        // The geometry the two bands rest on: a team's own goals share a lane and the opposing pair spans
        // the board. Reading them off one closure is what stops the two rules disagreeing about a board.
        var pairs = GoalDistances.Pairs(BoardTestSupport.SketchContext(TwoGoalLane()).GoalGround);

        var beside = pairs.Single(pair => !pair.Opposing).Blocks!.Value;
        var across = pairs.Single(pair => pair.Opposing && pair.From == "destroyable-red" && pair.To == "destroyable-red")
                          .Blocks!.Value;
        await Assert.That(beside).IsGreaterThan(0);
        await Assert.That(across).IsGreaterThan(beside);
    }

    [Test]
    public async Task A_goal_the_closure_cannot_reach_keeps_its_pairs_and_loses_only_their_distance()
    {
        // A pair is a fact about the board and its walk is the thing that is unknown, so an unreachable goal
        // answers the same pairs with no number rather than dropping them and shrinking the set a term reads.
        var plan = Lane(fromZ: 0).Monument(Pillar(0, 20)).Monument(Pillar(400, 400));

        var pairs = GoalDistances.Pairs(BoardTestSupport.SketchContext(plan).GoalGround);

        await Assert.That(pairs.Count(pair => !pair.Opposing)).IsEqualTo(1);
        await Assert.That(pairs.Count(pair => pair.Opposing)).IsEqualTo(3);
        foreach (var pair in pairs.Where(pair => pair.From == "destroyable-red-2" || pair.To == "destroyable-red-2"))
            await Assert.That(pair.Blocks).IsNull();
    }

    [Test]
    public async Task A_board_with_one_goal_a_team_still_states_the_pair_across_the_axis()
    {
        // One goal per team is the ordinary destroy board: it has no own pair for GO2 to read, and exactly
        // one opposing pair — the monument against its own mirror — for GO3.
        var plan = Lane().Monument(Pillar(0, 10));

        var pairs = GoalDistances.Pairs(BoardTestSupport.SketchContext(plan).GoalGround);

        await Assert.That(pairs.Any(pair => !pair.Opposing)).IsFalse();
        var across = pairs.Single();
        await Assert.That(across.Opposing).IsTrue();
        await Assert.That(across.From).IsEqualTo("destroyable-red");
        await Assert.That(across.To).IsEqualTo("destroyable-red");
        await Assert.That(across.Blocks!.Value).IsGreaterThan(0);
    }
}
