
namespace PgmStudio.Geom.Tests;

public sealed class ColumnTests
{
    [Test]
    public async Task A_point_is_held_by_the_block_from_its_corner_to_one_past_it()
    {
        await Assert.That(Column.BlockHolding(-0.5, 64.0, 3.999)).IsEqualTo((-1, 64, 3));
        await Assert.That(Column.Holding(-3.0, 2.5)).IsEqualTo(new Column(-3, 2));
        await Assert.That(Column.AxisHolding(-0.0001)).IsEqualTo(-1);
    }
}
