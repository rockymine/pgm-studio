using PgmStudio.Build.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>Which of two wings is the hall, at which end of the wing it lies, and what a plan is complained of.</summary>
public class WingJointsTests
{
    private static readonly Wing Hall = new(ColumnRect.FromLast(0, 5, 9, 9));          // 10 x 5, ridge along x

    private static Wing AlongZ(int minX, int minZ, int maxX, int maxZ) => new(ColumnRect.FromLast(minX, minZ, maxX, maxZ), new WingSpec(Ridge: RidgeAxis.AlongZ));

    private static IReadOnlyList<WingJoint> Joints(params Wing[] wings) => WingJoints.Of(new BuildingPlan(wings));

    private static Findings Check(params Wing[] wings) => WingJoints.Check(new BuildingPlan(wings));

    [Test]
    public async Task The_hall_is_the_wing_whose_ridge_runs_along_the_shared_edge()
    {
        var wing = AlongZ(2, 0, 6, 4);

        await Assert.That(Joints(Hall, wing)).IsEquivalentTo([new WingJoint(0, 1, new EdgeSpan(Side.South, new Span(2, 7)))]);
        await Assert.That(Joints(wing, Hall)).IsEquivalentTo([new WingJoint(1, 0, new EdgeSpan(Side.South, new Span(2, 7)))]);
    }

    [Test]
    public async Task Equal_squares_join_where_their_ridges_cross() =>
        await Assert.That(Joints(new Wing(ColumnRect.FromLast(0, 5, 4, 9)), AlongZ(0, 0, 4, 4)).Single().Hall).IsEqualTo(0);

    [Test]
    public async Task A_hall_lies_past_the_one_gable_end_that_faces_it()
    {
        var north = Joints(Hall, AlongZ(2, 0, 6, 4));
        var south = Joints(Hall, AlongZ(2, 10, 6, 14));

        await Assert.That((WingJoints.Past(north, 1, Side.North), WingJoints.Past(north, 1, Side.South)?.Hall)).IsEqualTo((null, 0));
        await Assert.That((WingJoints.Past(south, 1, Side.North)?.Hall, WingJoints.Past(south, 1, Side.South))).IsEqualTo((0, null));
        await Assert.That(WingJoints.Past(north, 0, Side.South)).IsNull();
    }

    [Test]
    [Arguments(WingJointRules.Overlapping, 2, 0, 6, 5, RidgeAxis.AlongZ)]
    [Arguments(WingJointRules.PartialEdge, 7, 0, 11, 4, RidgeAxis.AlongZ)]
    [Arguments(WingJointRules.SideBySide, 0, 0, 9, 4, RidgeAxis.AlongX)]
    [Arguments(WingJointRules.EndToEnd, 10, 5, 14, 9, RidgeAxis.AlongX)]
    [Arguments(WingJointRules.WingOvertops, 0, -1, 6, 4, RidgeAxis.AlongZ)]
    public async Task A_pair_that_meets_badly_is_one_complaint_naming_both_wings(string rule, int minX, int minZ, int maxX, int maxZ, RidgeAxis ridge)
    {
        var wing = new Wing(ColumnRect.FromLast(minX, minZ, maxX, maxZ), new WingSpec(Ridge: ridge));
        var complaint = Check(Hall, wing).Single();

        await Assert.That((complaint.Rule, complaint.Severity, complaint.Field)).IsEqualTo((rule, Severity.Complaint, "wings"));
        await Assert.That(string.Join(' ', complaint.SubjectIds)).IsEqualTo("0 1");
        await Assert.That(Joints(Hall, wing).Count).IsEqualTo(rule == WingJointRules.WingOvertops ? 1 : 0);
    }

    [Test]
    public async Task A_wing_longer_than_its_hall_is_named_by_the_role_its_ridge_gives_it()
    {
        var message = Check(AlongZ(0, -1, 6, 4), Hall).Single().Message;

        await Assert.That(message).Contains("fails wing 0");
        await Assert.That(message).Contains("hall 1");
    }

    [Test]
    public async Task Wings_apart_or_meeting_at_a_corner_are_no_joint_and_no_complaint()
    {
        foreach (var clear in new[] { AlongZ(0, 0, 4, 3), AlongZ(10, 0, 14, 4) })
        {
            await Assert.That(Joints(Hall, clear)).IsEmpty();
            await Assert.That(Check(Hall, clear)).IsEmpty();
        }
    }

    [Test]
    public async Task Complaints_follow_the_order_of_the_wings()
    {
        var findings = Check(Hall, new Wing(ColumnRect.FromLast(0, 0, 9, 4)), AlongZ(2, 9, 6, 13));

        await Assert.That(string.Join(' ', findings.Select(finding => finding.Rule))).IsEqualTo($"{WingJointRules.SideBySide} {WingJointRules.Overlapping}");
    }
}
