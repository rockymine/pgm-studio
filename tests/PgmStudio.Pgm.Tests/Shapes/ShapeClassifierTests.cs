using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>The lane width a compound is read at is the narrowest width at its seeds, held to the vocabulary's
/// range of lane widths.</summary>
public sealed class ShapeClassifierTests
{
    [Test]
    public async Task The_lane_width_is_the_narrowest_seed_width_clamped_to_two_through_six()
    {
        await Assert.That(ShapeClassifier.LaneWidth(Columns.Of(new ColumnRect(0, 0, 3, 3)), Columns.Of((Column[])[(1, 1)]))).IsEqualTo(3);
        await Assert.That(ShapeClassifier.LaneWidth(Columns.Of(new ColumnRect(0, 0, 1, 5)), Columns.Of((Column[])[(0, 2)]))).IsEqualTo(2);
        await Assert.That(ShapeClassifier.LaneWidth(Columns.Of(new ColumnRect(0, 0, 8, 8)), Columns.Of((Column[])[(4, 4)]))).IsEqualTo(6);
    }
}
