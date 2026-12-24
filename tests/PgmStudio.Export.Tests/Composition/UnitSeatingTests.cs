using PgmStudio.Export.Authors.Composition;
using PgmStudio.Geom;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>The limits a box keeps along the side of its hub.</summary>
public sealed class UnitSeatingTests
{
    private static FrontLineSeat Seat(int from, int to, params Span[] ground) => new(new Span(from, to), ground, Length: 12);

    [Test]
    public async Task A_front_line_shares_a_whole_lane_with_each_stretch_it_meets()
    {
        await Assert.That(Seat(0, 12, new(0, 4), new(8, 12)).Meets(4)).IsTrue();
        await Assert.That(Seat(0, 10, new(0, 4), new(8, 12)).Meets(4)).IsFalse().Because("two of the four cells on the second stretch are too few");
        await Assert.That(Seat(4, 8, new(0, 4), new(8, 12)).Meets(4)).IsFalse().Because("it lies over the bay alone");
    }

    [Test]
    public async Task A_front_line_closes_a_bay_it_reaches_across()
    {
        await Assert.That(Seat(0, 12, new(0, 4), new(8, 12)).ClosesBays).IsTrue();
        await Assert.That(Seat(4, 8, new(0, 4), new(8, 12)).ClosesBays).IsTrue();
        await Assert.That(Seat(0, 7, new(0, 4), new(8, 12)).ClosesBays).IsFalse();
        await Assert.That(Seat(0, 7, new Span(0, 12)).ClosesBays).IsTrue();
    }

    [Test]
    public async Task A_front_line_that_ends_at_a_bay_touches_its_corner()
    {
        await Assert.That(Seat(0, 8, new(0, 4), new(8, 12)).TouchesACorner).IsTrue();
        await Assert.That(Seat(0, 7, new(0, 4), new(8, 12)).TouchesACorner).IsFalse();
        await Assert.That(Seat(-2, 14, new Span(0, 12)).TouchesACorner).IsFalse();
    }

    [Test]
    public async Task Both_ends_past_the_hub_count_together()
    {
        await Assert.That(Seat(-1, 13, new Span(0, 12)).PastHub).IsEqualTo(2);
        await Assert.That(Seat(2, 14, new Span(0, 12)).PastHub).IsEqualTo(2);
        await Assert.That(Seat(2, 14, new Span(0, 12)).OffMiddle).IsEqualTo(2);
    }

    /// <summary>Four cells on a side of twelve with the middle at 6 start at 3 to 5.</summary>
    [Test]
    public async Task Near_keeps_the_seats_with_their_middle_within_the_slack()
    {
        await Assert.That(UnitSeating.Near([new(0, 12)], 4, 6, 1)).IsEquivalentTo(new[] { new Span(3, 9) });
        await Assert.That(UnitSeating.Near([new(0, 5), new(10, 12)], 4, 6, 1)).IsEquivalentTo(new[] { new Span(3, 5) });
    }

    [Test]
    public async Task Free_ground_keeps_the_gap_on_both_sides_of_a_seated_box()
    {
        await Assert.That(UnitSeating.Free([new(0, 20)], [new(8, 10)], along: 4, gap: 3)).IsEquivalentTo(new Span[] { new(0, 5), new(13, 20) });
        await Assert.That(UnitSeating.Free([new(0, 20)], [new(8, 10)], along: 6, gap: 3)).IsEquivalentTo(new Span[] { new(13, 20) });
    }

    [Test]
    public async Task A_bay_hands_the_front_line_the_width_that_closes_it() =>
        await Assert.That(UnitRequests.WidthToClose([new(0, 4), new(8, 12)], lane: 3)).IsEqualTo(10);
}
