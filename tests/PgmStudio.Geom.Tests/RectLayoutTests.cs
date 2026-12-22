namespace PgmStudio.Geom.Tests;

/// <summary>A layout joins each pair that abuts along an edge, skips a gap, a bare corner and an overlap, and tells a whole
/// side from part of one.</summary>
public sealed class RectLayoutTests
{
    [Test]
    public async Task Abutting_pairs_are_joints_on_the_first_rects_side()
    {
        var layout = RectLayout.Read([ColumnRect.FromSize(0, 0, 4, 4), ColumnRect.FromSize(4, 1, 3, 2), ColumnRect.FromSize(0, 4, 4, 2)]);
        await Assert.That(layout.Joints).IsEquivalentTo(new[]
        {
            new RectJoint(0, 1, new EdgeSpan(Side.East, new Span(1, 3))),
            new RectJoint(0, 2, new EdgeSpan(Side.South, new Span(0, 4))),
        });
        await Assert.That(layout.JointsOf(0).Count).IsEqualTo(2);
        await Assert.That(layout.JointsOf(1).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_gap_a_corner_and_an_overlap_are_no_joint()
    {
        await Assert.That(RectLayout.Read([ColumnRect.FromSize(0, 0, 4, 4), ColumnRect.FromSize(5, 0, 4, 4)]).Joints).IsEmpty();
        await Assert.That(RectLayout.Read([ColumnRect.FromSize(0, 0, 4, 4), ColumnRect.FromSize(4, 4, 4, 4)]).Joints).IsEmpty();
        await Assert.That(RectLayout.Read([ColumnRect.FromSize(0, 0, 4, 4), ColumnRect.FromSize(2, 0, 4, 4)]).Joints).IsEmpty();
    }

    [Test]
    public async Task A_rectangle_laid_on_a_stretch_reads_back_as_a_joint_on_that_stretch()
    {
        var host = ColumnRect.FromSize(-3, 5, 9, 7);
        foreach (var side in Sides.All)
        {
            var stretch = new EdgeSpan(side, new Span(2, 6));
            var laid = RectLayout.Lay(host, stretch, 4);
            await Assert.That(RectLayout.Read([host, laid]).Joints.Single().Shared.LocalTo(host)).IsEqualTo(stretch);
            await Assert.That(laid.Across(side).Length).IsEqualTo(4);
        }
    }

    [Test]
    public async Task A_joint_is_whole_where_it_covers_one_rects_side()
    {
        var within = RectLayout.Read([ColumnRect.FromSize(0, 0, 4, 6), ColumnRect.FromSize(4, 1, 3, 2)]);
        var partial = RectLayout.Read([ColumnRect.FromSize(0, 0, 4, 4), ColumnRect.FromSize(4, 2, 3, 4)]);
        await Assert.That(within.Whole(within.Joints[0])).IsTrue();
        await Assert.That(partial.Whole(partial.Joints[0])).IsFalse();
    }
}
