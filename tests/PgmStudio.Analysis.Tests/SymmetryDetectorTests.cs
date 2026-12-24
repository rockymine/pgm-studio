using PgmStudio.Analysis.Footprint;

namespace PgmStudio.Analysis.Tests;

/// <summary>
/// Symmetry-detection tests over synthetic islands: a controlled case of each mirror and rotation mode.
/// </summary>
public sealed class SymmetryDetectorTests
{
    // Two equal squares mirrored across x=5 → centre (5,1); mirror_x / mirror_z / rot_180 all hold.
    private static readonly SymmetryDetector.Island[] MirroredSquares =
    [
        new(1, 4, 1, 1, [(0, 0), (0, 2), (2, 2), (2, 0), (0, 0)], [0, 0, 2, 2]),
        new(2, 4, 9, 1, [(8, 0), (8, 2), (10, 2), (10, 0), (8, 0)], [8, 0, 10, 2]),
    ];

    [Test]
    public async Task Detects_mirror_and_rot180_on_mirrored_squares()
    {
        var r = SymmetryDetector.Detect(MirroredSquares);
        await Assert.That(r.Cx).IsEqualTo(5.0);
        await Assert.That(r.Cz).IsEqualTo(1.0);

        bool Det(string t) => r.Modes.First(m => m.Type == t).Detected;
        double Conf(string t) => r.Modes.First(m => m.Type == t).Confidence;

        await Assert.That(Det("mirror_x")).IsTrue();
        await Assert.That(Conf("mirror_x")).IsEqualTo(1.0);
        await Assert.That(Det("mirror_z")).IsTrue();
        await Assert.That(Det("rot_180")).IsTrue();
        await Assert.That(Det("rot_90")).IsFalse();
        await Assert.That(Det("mirror_d1")).IsFalse();
        await Assert.That(Conf("mirror_d1")).IsEqualTo(0.0);
    }

    // A quarter turn puts the 3 by 2 island half a block off the columns: 4 of the 8 columns' area is shared.
    [Test]
    public async Task An_image_that_lands_between_the_columns_is_shared_by_area()
    {
        var r = SymmetryDetector.Detect([new(1, 6, 1.5, 1, [(0, 0), (3, 0), (3, 2), (0, 2)], [0, 0, 3, 2])]);

        await Assert.That(r.Modes.First(m => m.Type == "rot_90").Confidence).IsEqualTo(0.5);
        await Assert.That(r.Modes.First(m => m.Type == "rot_180").Confidence).IsEqualTo(1.0);
    }

    [Test]
    public async Task No_islands_reports_all_modes_undetected()
    {
        var r = SymmetryDetector.Detect([]);
        await Assert.That(r.Modes.Count).IsEqualTo(6);
        await Assert.That(r.Modes.All(m => !m.Detected)).IsTrue();
        await Assert.That(r.Cx).IsEqualTo(0.0);
    }
}
