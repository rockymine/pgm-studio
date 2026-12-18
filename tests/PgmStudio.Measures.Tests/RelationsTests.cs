using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class RelationsTests
{
    private static readonly StampId Marker = new("marker", "red", 0);
    private static readonly StampId Pad = new("schematic", "lily-pads", 0);

    // Flat ground 0..9 over a 21 by 21 board.
    private static WorldProvenance Board()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-10, -10, 10, 10, 0, 9);
        return record;
    }

    [Test]
    public async Task A_marker_in_the_sky_floats_and_neither_stands_nor_touches()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 30, 32, Marker);

        await Assert.That(Relations.Floats(new Space(record), Marker)).IsTrue();
        await Assert.That(Relations.StandsOnGround(new Space(record), Marker)).IsFalse();
        await Assert.That(Relations.TouchesOnlyAtCorners(new Space(record), Marker)).IsFalse();
    }

    [Test]
    public async Task A_marker_resting_on_the_ground_stands_and_does_not_float()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 10, 12, Marker);

        await Assert.That(Relations.StandsOnGround(new Space(record), Marker)).IsTrue();
        await Assert.That(Relations.Floats(new Space(record), Marker)).IsFalse();
        await Assert.That(Relations.TouchesOnlyAtCorners(new Space(record), Marker)).IsFalse();
    }

    [Test]
    public async Task A_pad_meeting_a_bank_only_at_its_corner_touches_only_at_corners()
    {
        var record = new WorldProvenance();
        record.Claim(0, 0, 0, 12);
        record.Claim(1, 1, 13, 13, Pad);

        await Assert.That(Relations.TouchesOnlyAtCorners(new Space(record), Pad)).IsTrue();
        await Assert.That(Relations.Floats(new Space(record), Pad)).IsFalse();
    }

    [Test]
    public async Task A_pad_inlaid_in_an_island_lies_level_and_floats_with_it()
    {
        var island = new StampId("schematic", "island", 0);
        var record = Board();
        record.ClaimRect(-3, -3, 3, 3, 30, 32, island);
        record.ClaimRect(0, 0, 1, 1, 32, 32, Marker);

        await Assert.That(Relations.LiesLevel(new Space(record), Marker)).IsTrue();
        await Assert.That(Relations.FloatsWithWhatItTouches(new Space(record), Marker)).IsTrue();
        await Assert.That(Relations.Floats(new Space(record), Marker)).IsFalse();
    }

    [Test]
    public async Task A_bare_pad_in_the_sky_floats_and_does_not_lie_level()
    {
        var record = Board();
        record.ClaimRect(0, 0, 1, 1, 32, 32, Marker);

        await Assert.That(Relations.LiesLevel(new Space(record), Marker)).IsFalse();
        await Assert.That(Relations.FloatsWithWhatItTouches(new Space(record), Marker)).IsTrue();
    }

    [Test]
    public async Task A_pad_inlaid_in_an_island_on_the_ground_does_not_float_with_it()
    {
        var island = new StampId("schematic", "island", 0);
        var record = Board();
        record.ClaimRect(-3, -3, 3, 3, 10, 12, island);
        record.ClaimRect(0, 0, 1, 1, 12, 12, Marker);

        await Assert.That(Relations.LiesLevel(new Space(record), Marker)).IsTrue();
        await Assert.That(Relations.FloatsWithWhatItTouches(new Space(record), Marker)).IsFalse();
    }
}
