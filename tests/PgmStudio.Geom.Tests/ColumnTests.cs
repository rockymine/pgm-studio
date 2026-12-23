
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

    [Test]
    [Arguments(Side.North, 5, 4)]
    [Arguments(Side.South, 5, 10)]
    [Arguments(Side.West, 2, 7)]
    [Arguments(Side.East, 8, 7)]
    public async Task Toward_a_side_steps_the_way_it_faces(Side side, int x, int z) =>
        await Assert.That(new Column(5, 7).Toward(side, 3)).IsEqualTo(new Column(x, z));
}
