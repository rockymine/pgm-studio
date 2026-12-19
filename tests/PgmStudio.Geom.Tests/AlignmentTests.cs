namespace PgmStudio.Geom.Tests;

/// <summary>An inner run's ends read as insets against the outer one's, and a whole shift reads at both ends.</summary>
public sealed class AlignmentTests
{
    [Test]
    public async Task A_run_inside_reads_its_inset_and_one_past_reads_its_overhang()
    {
        await Assert.That(Alignment.Of(new Span(-11, 11), new Span(-10, 10))).IsEqualTo(new Alignment(1, 1));
        await Assert.That(Alignment.Of(new Span(-30, 30), new Span(-40, 40))).IsEqualTo(new Alignment(-10, -10));
        await Assert.That(Alignment.Of(new Span(0, 5), new Span(0, 5)).Within(0)).IsTrue();
    }

    [Test]
    public async Task Every_side_of_a_rectangle_reads_inward_as_positive()
    {
        var outer = new ColumnRect(0, 0, 10, 10);
        var inner = new ColumnRect(1, 2, 7, 6);
        await Assert.That(Alignment.Of(outer, inner, Side.West)).IsEqualTo(1);
        await Assert.That(Alignment.Of(outer, inner, Side.North)).IsEqualTo(2);
        await Assert.That(Alignment.Of(outer, inner, Side.East)).IsEqualTo(3);
        await Assert.That(Alignment.Of(outer, inner, Side.South)).IsEqualTo(4);
    }

    [Test]
    public async Task A_run_moved_whole_reads_the_move_at_both_ends()
    {
        await Assert.That(Alignment.Shifted(new Span(-12, 12), new Span(-16, 8))).IsEqualTo(new Alignment(-4, -4));
        await Assert.That(Alignment.Shifted(new Span(0, 10), new Span(0, 12))).IsEqualTo(new Alignment(0, 2));
    }

    [Test]
    public async Task Off_centre_is_zero_when_centred_and_odd_when_no_place_centres_it()
    {
        await Assert.That(Alignment.Of(new Span(0, 10), new Span(3, 7)).OffCentre).IsEqualTo(0);
        await Assert.That(Alignment.Of(new Span(0, 10), new Span(4, 7)).OffCentre).IsEqualTo(1);
        await Assert.That(Alignment.Of(new Span(0, 10), new Span(5, 9)).OffCentre).IsEqualTo(4);
    }
}
