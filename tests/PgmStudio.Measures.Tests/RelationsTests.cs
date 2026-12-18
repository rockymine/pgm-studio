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

        await Assert.That(Relations.Floats(record, Marker)).IsTrue();
        await Assert.That(Relations.StandsOnGround(record, Marker)).IsFalse();
        await Assert.That(Relations.TouchesOnlyAtCorners(record, Marker)).IsFalse();
    }

    [Test]
    public async Task A_marker_resting_on_the_ground_stands_and_does_not_float()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 10, 12, Marker);

        await Assert.That(Relations.StandsOnGround(record, Marker)).IsTrue();
        await Assert.That(Relations.Floats(record, Marker)).IsFalse();
        await Assert.That(Relations.TouchesOnlyAtCorners(record, Marker)).IsFalse();
    }

    [Test]
    public async Task A_pad_meeting_a_bank_only_at_its_corner_touches_only_at_corners()
    {
        var record = new WorldProvenance();
        record.Claim(0, 0, 0, 12);
        record.Claim(1, 1, 13, 13, Pad);

        await Assert.That(Relations.TouchesOnlyAtCorners(record, Pad)).IsTrue();
        await Assert.That(Relations.Floats(record, Pad)).IsFalse();
    }
}
