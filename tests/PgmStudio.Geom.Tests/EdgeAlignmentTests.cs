namespace PgmStudio.Geom.Tests;

/// <summary>An inner span's ends read as insets against the outer one's, and a whole shift reads at both
/// ends.</summary>
public sealed class EdgeAlignmentTests
{
    [Test]
    public async Task A_span_inside_reads_its_inset_and_one_past_reads_its_overhang()
    {
        await Assert.That(EdgeAlignment.Of((-11, 11), (-10, 10))).IsEqualTo(new EdgeAlignment(1, 1));
        await Assert.That(EdgeAlignment.Of((-30, 30), (-40, 40))).IsEqualTo(new EdgeAlignment(-10, -10));
        await Assert.That(EdgeAlignment.Of((0, 5), (0, 5)).Within(0)).IsTrue();
    }

    [Test]
    public async Task Every_side_of_a_rectangle_reads_inward_as_positive()
    {
        var outer = new ColumnRect(0, 0, 10, 10);
        var inner = new ColumnRect(1, 2, 7, 6);
        await Assert.That(EdgeAlignment.Of(outer, inner, Side.West)).IsEqualTo(1);
        await Assert.That(EdgeAlignment.Of(outer, inner, Side.North)).IsEqualTo(2);
        await Assert.That(EdgeAlignment.Of(outer, inner, Side.East)).IsEqualTo(3);
        await Assert.That(EdgeAlignment.Of(outer, inner, Side.South)).IsEqualTo(4);
    }

    [Test]
    public async Task A_span_moved_whole_reads_the_move_at_both_ends()
    {
        await Assert.That(EdgeAlignment.Shifted((-12, 12), (-16, 8))).IsEqualTo(new EdgeAlignment(-4, -4));
        await Assert.That(EdgeAlignment.Shifted((0, 10), (0, 12))).IsEqualTo(new EdgeAlignment(0, 2));
    }
}
