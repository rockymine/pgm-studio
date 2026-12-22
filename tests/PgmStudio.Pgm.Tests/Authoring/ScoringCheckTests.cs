using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Authoring;

/// <summary>The rules of what a match is scored with: a clean board of a hill pair and a box pair, and each rule
/// made to fire by one change, once, on the piece its author stated.</summary>
public sealed class ScoringCheckTests
{
    private static readonly ControlPointIntent Hill = new() { Id = "hill", Name = "Side", Anchor = new Pt(0, 0, 30) };

    private static readonly ScoreBoxIntent Box = new() { Team = "red", Box = BlockCuboid.FromLast(30, 10, 0, 32, 12, 2) };

    private static MapIntent Clean() => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Name = "Red" }, new TeamDef { Id = "blue", Name = "Blue" }],
        ControlPoints = [Hill],
        ScoreBoxes = [Box],
    };

    private static async Task Raises(MapIntent intent, string rule, Severity severity)
    {
        var found = IntentCheck.Check(intent).Where(finding => finding.Rule != ExportRules.NoSpawn).ToList();
        await Assert.That(found.Select(finding => (finding.Rule, finding.Severity))).IsEquivalentTo([(rule, (Severity?)severity)]);
    }

    [Test]
    public async Task A_clean_board_breaks_nothing() => await Assert.That(ScoringCheck.Check(Clean())).IsEmpty();

    [Test]
    public async Task A_box_for_a_team_the_map_does_not_have_is_refused() =>
        await Raises(Clean() with { ScoreBoxes = [Box with { Team = "green" }] }, ObjectiveRules.ScoreBoxTeam, Severity.Refusal);

    [Test]
    public async Task A_box_that_holds_no_block_is_refused() =>
        await Raises(Clean() with { ScoreBoxes = [new ScoreBoxIntent { Team = "red" }] }, ObjectiveRules.ScoreBoxWithoutBlocks, Severity.Refusal);

    [Test]
    public async Task A_map_whose_score_ends_nothing_is_refused_until_it_states_a_limit()
    {
        var endless = Clean() with { ScoreLimit = 0, TimeLimit = new TimeLimitIntent() };
        await Raises(endless, ObjectiveRules.NothingEndsTheMatch, Severity.Refusal);
        await Assert.That(ScoringCheck.Check(endless with { TimeLimit = new TimeLimitIntent { Duration = "5m" } })).IsEmpty();
        await Assert.That(ScoringCheck.Check(endless with { ScoreLimit = 500 })).IsEmpty();
        await Assert.That(ScoringCheck.Check(endless with { TimeLimit = null })).IsEmpty();
    }

    [Test]
    public async Task Kills_that_pay_are_an_objective()
    {
        await Assert.That(IntentCheck.Check(new MapIntent { KillPoints = 1 }).Select(finding => finding.Rule))
            .DoesNotContain(ObjectiveRules.NoObjective);
        await Assert.That(IntentCheck.Check(new MapIntent { KillPoints = 0 }).Select(finding => finding.Rule))
            .Contains(ObjectiveRules.NoObjective);
    }

    // The clean board holds two hills at one point a second each, so the limit is twice the seconds.
    [Test]
    public async Task Holding_every_hill_wins_no_sooner_than_the_shortest_hold()
    {
        var least = 2 * ObjectiveDefaults.ShortestControlPointHoldSeconds;
        await Raises(Clean() with { ScoreLimit = least - 1 }, ObjectiveRules.HeldTooSoon, Severity.Complaint);
        await Assert.That(ScoringCheck.Check(Clean() with { ScoreLimit = least })).IsEmpty();
    }

    [Test]
    public async Task A_box_on_a_hill_or_on_the_copy_of_one_is_complained_of()
    {
        await Raises(Clean() with { ScoreBoxes = [Box with { Box = BlockCuboid.FromLast(3, 10, 30, 5, 12, 32) }] },
            ObjectiveRules.ScoreBoxOnPoint, Severity.Complaint);
        await Raises(Clean() with { ScoreBoxes = [Box with { Box = BlockCuboid.FromLast(-1, 10, -32, 1, 12, -30) }] },
            ObjectiveRules.ScoreBoxOnPoint, Severity.Complaint);
        await Assert.That(ScoringCheck.Check(Clean() with { ScoreBoxes = [Box with { Box = BlockCuboid.FromLast(4, 10, 30, 6, 12, 32) }] })).IsEmpty();
    }

    [Test]
    public async Task Two_hills_that_overlap_are_complained_of()
    {
        await Raises(Clean() with { ControlPoints = [Hill, Hill with { Id = "near", Anchor = new Pt(6, 0, 30) }] },
            ObjectiveRules.PointsShareGround, Severity.Complaint);
        await Assert.That(ScoringCheck.Check(Clean() with { ControlPoints = [Hill, Hill with { Id = "beside", Anchor = new Pt(7, 0, 30) }] })).IsEmpty();
    }

    [Test]
    public async Task Points_below_zero_are_complained_of()
    {
        await Raises(Clean() with { ScoreBoxes = [Box with { Points = -1 }] }, ObjectiveRules.NegativePoints, Severity.Complaint);
        await Raises(Clean() with { ControlPoints = [Hill with { Points = -0.5 }] }, ObjectiveRules.NegativePoints, Severity.Complaint);
        await Raises(Clean() with { KillPoints = -1 }, ObjectiveRules.NegativePoints, Severity.Complaint);
    }

    [Test]
    public async Task A_hill_built_smaller_than_stated_is_complained_of()
    {
        await Raises(Clean() with { ControlPoints = [Hill with { Anchor = new Pt(0, 0, 60), Size = 40 }] }, ObjectiveRules.PointSize, Severity.Complaint);
        await Assert.That(ScoringCheck.Check(Clean() with { ControlPoints = [Hill with { Size = ObjectiveDefaults.MaxControlPointSize }] })).IsEmpty();
    }
}
