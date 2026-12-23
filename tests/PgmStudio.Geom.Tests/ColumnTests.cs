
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

    [Test]
    public async Task A_point_lands_on_the_nearest_half_block_and_a_tie_goes_away_from_zero()
    {
        await Assert.That(Column.OnHalves(3.2, -3.2)).IsEqualTo((3.0, -3.0));
        await Assert.That(Column.OnHalves(3.4, -3.4)).IsEqualTo((3.5, -3.5));
        await Assert.That(Column.OnHalves(3.25, -3.25)).IsEqualTo((3.5, -3.5));
    }

    [Test]
    public async Task A_point_in_cells_and_in_blocks_lie_in_the_same_cell()
    {
        var (x, z) = Column.InBlocks(-1.5, 2.25, 4);

        await Assert.That((x, z)).IsEqualTo((-6d, 9d));
        await Assert.That(Column.CellHolding(x, z, 4)).IsEqualTo(Column.Holding(-1.5, 2.25));
    }
}
