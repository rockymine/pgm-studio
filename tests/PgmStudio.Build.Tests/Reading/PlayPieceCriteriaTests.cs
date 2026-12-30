using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>The criteria on control points and score boxes, each at its limit and one step past it.</summary>
public sealed class PlayPieceCriteriaTests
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

    private static List<(string Rule, string Subjects)> Found(MapIntent intent) =>
        [.. StatedPieces.Check(intent).Select(finding => (finding.Key, string.Join(", ", finding.Subjects!)))];

    [Test]
    public async Task A_clean_board_breaks_nothing() => await Assert.That(Found(Clean())).IsEmpty();

    [Test]
    [Arguments(3, 5, 30, 32, "score box 1, hill")]
    [Arguments(-1, 1, -32, -30, "score box 1, hill-2")]
    public async Task A_box_on_a_hill_or_on_the_copy_of_one_is_complained_of(int minX, int lastX, int minZ, int lastZ, string named)
    {
        var intent = Clean() with { ScoreBoxes = [Box with { Box = BlockCuboid.FromLast(minX, 10, minZ, lastX, 12, lastZ) }] };

        await Assert.That(Found(intent)).IsEquivalentTo([(ObjectiveRules.ScoreBoxOnPoint, named)]);
    }

    [Test]
    public async Task A_box_beside_a_hill_breaks_nothing() =>
        await Assert.That(Found(Clean() with { ScoreBoxes = [Box with { Box = BlockCuboid.FromLast(4, 10, 30, 6, 12, 32) }] })).IsEmpty();

    [Test]
    public async Task A_finding_between_two_pieces_names_the_other_by_its_id_and_keeps_its_measurement()
    {
        var boxed = StatedPieces.Check(Clean() with { ScoreBoxes = [Box with { Box = BlockCuboid.FromLast(3, 10, 30, 5, 12, 32) }] }).Single();
        var near = StatedPieces.Check(Clean() with { ControlPoints = [Hill, Hill with { Id = "near", Anchor = new Pt(6, 0, 30) }] }).Single();

        await Assert.That((boxed.Against, boxed.Measured!.Value)).IsEqualTo(("hill", 3.0));
        await Assert.That((near.Against, near.Measured!.Value)).IsEqualTo(("near", 7.0));
    }

    [Test]
    public async Task Two_hills_that_overlap_are_complained_of_once()
    {
        var near = Clean() with { ControlPoints = [Hill, Hill with { Id = "near", Anchor = new Pt(6, 0, 30) }] };
        var beside = Clean() with { ControlPoints = [Hill, Hill with { Id = "beside", Anchor = new Pt(7, 0, 30) }] };

        await Assert.That(Found(near)).IsEquivalentTo([(ObjectiveRules.PointsShareGround, "hill, near")]);
        await Assert.That(Found(beside)).IsEmpty();
    }

    [Test]
    [Arguments(ObjectiveDefaults.MinControlPointSize, false)]
    [Arguments(ObjectiveDefaults.MinControlPointSize - 1, true)]
    [Arguments(ObjectiveDefaults.MaxControlPointSize, false)]
    [Arguments(ObjectiveDefaults.MaxControlPointSize + 1, true)]
    public async Task A_hill_stated_past_the_size_it_is_built_at_is_complained_of(int size, bool broken)
    {
        var found = Found(Clean() with { ControlPoints = [Hill with { Anchor = new Pt(0, 0, 60), Size = size }] });

        await Assert.That(found).IsEquivalentTo(broken ? new[] { (ObjectiveRules.PointSize, "hill") } : []);
    }
}
