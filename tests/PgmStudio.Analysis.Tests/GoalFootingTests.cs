using PgmStudio.Criteria;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Tests;

/// <summary>The ground round a goal against its seat, and the ground across a way to it.</summary>
public sealed class GoalFootingTests
{
    private const int Floor = 64;

    private static WalkGround GroundOf(IEnumerable<WalkPlace> places)
    {
        var set = places.ToHashSet();
        return new WalkGround(set, new HashSet<WalkPlace>(), ColumnRect.Around(set.Select(p => p.Cell).ToHashSet()));
    }

    /// <summary>A plain at y64 with a pillar 5 by 5 rising 12 blocks out of it and a goal on its top: the ground
    /// round the box lies under the seat wherever the pillar's top does not reach.</summary>
    [Test]
    public async Task A_goal_on_a_pillar_stands_high_over_the_ground_round_it()
    {
        const int top = Floor + 12;
        var places = from x in Enumerable.Range(-20, 41) from z in Enumerable.Range(-20, 41)
            select new WalkPlace(x, z, Math.Abs(x) <= 2 && Math.Abs(z) <= 2 ? top : Floor);
        var ground = GroundOf(places);
        var goal = new GoalTarget("monument", "pillar", "blue", BlockCuboid.FromLast(0, top + 2, 0, 0, top + 3, 0));
        var red = new NavPoint("spawn", "red", "red", -20, 0, Floor);
        var raised = GoalSight.Read(goal, ground, (_, _, _) => false, (_, _, _) => false, [red]).Rise!;
        await Assert.That(raised.Columns).IsEqualTo(9 * 9 - 1);
        await Assert.That(raised.Rise).IsEqualTo(12);
        await Assert.That(raised.FallenShare).IsEqualTo(56.0 / 80);
        await Assert.That(raised.VoidShare).IsEqualTo(0.0);
        await Assert.That(raised.Platform).IsEqualTo(24).Because("the pillar's top is 5 by 5, the box's column left out");

        var flat = GroundOf(from x in Enumerable.Range(-20, 41) from z in Enumerable.Range(-20, 41)
            select new WalkPlace(x, z, Floor));
        var onGround = new GoalTarget("monument", "plain", "blue", BlockCuboid.FromLast(0, Floor + 2, 0, 0, Floor + 3, 0));
        var level = GoalSight.Read(onGround, flat, (_, _, _) => false, (_, _, _) => false, [red]).Rise!;
        await Assert.That(level.Rise).IsEqualTo(0);
        await Assert.That(level.FallenShare).IsEqualTo(0.0);
    }

    /// <summary>A goal on a pillar 5 by 5 rising 12 blocks is raised and names the step that laid the pillar;
    /// the same goal on a plateau 11 by 11 just as high stands on a platform wide enough, and one on the plain is
    /// not raised at all.</summary>
    [Test]
    public async Task A_goal_high_on_a_small_platform_is_raised_and_one_on_a_wide_plateau_is_not()
    {
        const int top = Floor + 12;
        WalkGround Hill(int half) => GroundOf(from x in Enumerable.Range(-20, 41) from z in Enumerable.Range(-20, 41)
            select new WalkPlace(x, z, Math.Abs(x) <= half && Math.Abs(z) <= half ? top : Floor));
        static string? Pillar(int x, int y, int z) => y >= Floor ? "box solids (tower)" : null;
        var goal = new GoalTarget("monument", "pillar", "blue", BlockCuboid.FromLast(0, top + 2, 0, 0, top + 3, 0));
        var red = new NavPoint("spawn", "red", "red", -20, 0, Floor);
        IEnumerable<string> Rules(WalkGround ground, GoalTarget target) =>
            GoalSightCriteria.Faults(GoalSight.Read(target, ground, (_, _, _) => false, (_, _, _) => false, [red]), ground,
                    PgmStudio.Measures.Subject.Region(target.Name), [.. target.Box.Blocks()], causeAt: Pillar)
                .Where(fault => fault.Criterion.Alias == ObjectiveRules.GoalRaised).Select(fault => $"{fault.Says}, laid by {fault.Step}");

        var pillar = Hill(2);
        var raised = Rules(pillar, goal).ToList();
        await Assert.That(raised).Count().IsEqualTo(1);
        await Assert.That(raised[0]).Contains("12 blocks").And.Contains("24 level columns").And.Contains("box solids (tower)");
        await Assert.That(Rules(Hill(5), goal)).IsEmpty().Because("a plateau 11 by 11 leaves 80 columns level with the seat");
        var onGround = new GoalTarget("monument", "plain", "blue", BlockCuboid.FromLast(0, Floor + 2, 0, 0, Floor + 3, 0));
        await Assert.That(Rules(Hill(-1), onGround)).IsEmpty();
    }

    /// <summary>A way along a ridge one block wide, with the ground two blocks under it on either side, is one
    /// block across; the same way over a plain is as broad as the reach either side, and a hillside rising a
    /// block a column beside it still counts.</summary>
    [Test]
    public async Task A_ridge_one_block_wide_is_one_block_across_and_a_plain_or_a_hillside_is_broad()
    {
        var way = Enumerable.Range(0, 20).Select(x => new WalkPlace(x, 0, Floor)).ToList();
        var ridge = GroundOf(from x in Enumerable.Range(0, 20) from z in Enumerable.Range(-6, 13)
            select new WalkPlace(x, z, z == 0 ? Floor : Floor - 2));
        var plain = GroundOf(from x in Enumerable.Range(0, 20) from z in Enumerable.Range(-6, 13)
            select new WalkPlace(x, z, Floor));
        var hillside = GroundOf(from x in Enumerable.Range(0, 20) from z in Enumerable.Range(-6, 13)
            select new WalkPlace(x, z, Floor + z));

        var breadths = way.Select((_, i) => GoalFooting.Breadth(way, i, ridge)).ToList();
        await Assert.That(WalkGrade.Narrowest(way, breadths, 1)!.Value.Breadth).IsEqualTo(1);
        await Assert.That(GoalFooting.Breadth(way, 10, plain)).IsEqualTo(2 * Crowding.Radius + 1);
        await Assert.That(GoalFooting.Breadth(way, 10, hillside)).IsEqualTo(2 * Crowding.Radius + 1);
    }

    /// <summary>A way running diagonally over a plain reaches no further either side than one running straight:
    /// its breadth is the blocks of distance it covers, not the columns it counts.</summary>
    [Test]
    public async Task A_diagonal_way_is_no_broader_than_the_reach_either_side()
    {
        var way = Enumerable.Range(0, 20).Select(i => new WalkPlace(i, i, Floor)).ToList();
        var plain = GroundOf(from x in Enumerable.Range(-10, 40) from z in Enumerable.Range(-10, 40)
            select new WalkPlace(x, z, Floor));
        var breadth = GoalFooting.Breadth(way, 10, plain);
        await Assert.That(breadth).IsLessThanOrEqualTo(2 * Crowding.Radius + 1);
        await Assert.That(breadth).IsEqualTo(7);
    }
}
