using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class RelationsTests
{
    private static readonly PieceId Marker = new("marker", "red", 0);
    private static readonly PieceId Pad = new("schematic", "lily-pads", 0);

    // Flat ground 0..9 over a 21 by 21 board.
    private static WorldProvenance Board()
    {
        var record = new WorldProvenance();
        record.LayRect(-10, -10, 10, 10, 0, 9);
        return record;
    }

    [Test]
    public async Task A_marker_in_the_sky_floats_and_neither_stands_nor_touches()
    {
        var record = Board();
        record.LayRect(0, 0, 2, 2, 30, 32, Marker);

        await Assert.That(Relations.Floats(new Space(record), Marker).Holds).IsTrue();
        await Assert.That(Relations.StandsOnGround(new Space(record), Marker).Holds).IsFalse();
        await Assert.That(Relations.MeetsNothingAtCornersAlone(new Space(record), Marker).Holds).IsTrue();
    }

    [Test]
    public async Task A_marker_resting_on_the_ground_stands_and_does_not_float()
    {
        var record = Board();
        record.LayRect(0, 0, 2, 2, 10, 12, Marker);

        await Assert.That(Relations.StandsOnGround(new Space(record), Marker).Holds).IsTrue();
        await Assert.That(Relations.Floats(new Space(record), Marker).Holds).IsFalse();
        await Assert.That(Relations.MeetsNothingAtCornersAlone(new Space(record), Marker).Holds).IsTrue();
    }

    [Test]
    public async Task A_pad_meeting_a_bank_only_at_its_corner_touches_only_at_corners()
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 12);
        record.Lay(1, 1, 13, 13, Pad);

        await Assert.That(Relations.MeetsNothingAtCornersAlone(new Space(record), Pad).Holds).IsFalse();
        await Assert.That(Relations.Floats(new Space(record), Pad).Holds).IsFalse();
    }

    [Test]
    public async Task A_pad_inlaid_in_an_island_lies_level_and_floats_with_it()
    {
        var island = new PieceId("schematic", "island", 0);
        var record = Board();
        record.LayRect(-3, -3, 3, 3, 30, 32, island);
        record.LayRect(0, 0, 1, 1, 32, 32, Marker);

        await Assert.That(Relations.LiesLevel(new Space(record), Marker).Holds).IsTrue();
        await Assert.That(Relations.FloatsWithWhatItTouches(new Space(record), Marker).Holds).IsTrue();
        await Assert.That(Relations.Floats(new Space(record), Marker).Holds).IsFalse();
    }

    [Test]
    public async Task A_bare_pad_in_the_sky_floats_and_does_not_lie_level()
    {
        var record = Board();
        record.LayRect(0, 0, 1, 1, 32, 32, Marker);

        await Assert.That(Relations.LiesLevel(new Space(record), Marker).Holds).IsFalse();
        await Assert.That(Relations.FloatsWithWhatItTouches(new Space(record), Marker).Holds).IsTrue();
    }

    [Test]
    public async Task A_pad_inlaid_in_an_island_on_the_ground_does_not_float_with_it()
    {
        var island = new PieceId("schematic", "island", 0);
        var record = Board();
        record.LayRect(-3, -3, 3, 3, 10, 12, island);
        record.LayRect(0, 0, 1, 1, 12, 12, Marker);

        await Assert.That(Relations.LiesLevel(new Space(record), Marker).Holds).IsTrue();
        await Assert.That(Relations.FloatsWithWhatItTouches(new Space(record), Marker).Holds).IsFalse();
    }
}
