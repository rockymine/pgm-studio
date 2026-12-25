using PgmStudio.Analysis.Scan;

namespace PgmStudio.Analysis.Tests;

public sealed class SegmentIndexTests
{
    /// <summary><b>A floor mark answers the void question and nothing else.</b> A block-36 marker at y=0 makes the
    /// column not void to PGM, so it is a Y=0 column and no solid block stands in it.</summary>
    [Test]
    public async Task A_floor_mark_is_y0_and_holds_no_solid_block()
    {
        var index = new SegmentIndex([(0, 0, 0, 18)], [(5, 5)]);

        await Assert.That(index.Y0Columns()).Contains((5, 5));
        await Assert.That(index.OccupiedColumns()).DoesNotContain((5, 5));
    }
}
