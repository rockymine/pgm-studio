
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
    public async Task The_square_round_a_column_holds_what_lies_within_its_steps()
    {
        var column = new Column(4, -2);
        await Assert.That(column.Within(0).Cells()).IsEquivalentTo(new[] { column });
        await Assert.That(column.Within(2).Area).IsEqualTo(25);
        await Assert.That(column.Within(2).Cells().Max(column.StepsTo)).IsEqualTo(2);
    }

    [Test]
    public async Task The_offset_to_a_column_shifts_onto_it()
    {
        var (from, to) = (new Column(4, -2), new Column(-1, 5));
        var (dx, dz) = from.OffsetTo(to);
        await Assert.That((dx, dz)).IsEqualTo((-5, 7));
        await Assert.That(from.Shifted(dx, dz)).IsEqualTo(to);
    }

    [Test]
    public async Task A_line_between_two_columns_passes_the_ones_between_and_neither_end()
    {
        var from = new Column(10, 10);
        await Assert.That(from.PassedTo(new Column(13, 10))).IsEquivalentTo(new[] { new Column(11, 10), new Column(12, 10) });
        await Assert.That(from.PassedTo(new Column(13, 13))).IsEquivalentTo(new[] { new Column(11, 11), new Column(12, 12) });
        await Assert.That(from.PassedTo(new Column(11, 10))).IsEmpty();
        await Assert.That(from.PassedTo(from)).IsEmpty();
    }

    [Test]
    public async Task A_point_in_cells_and_in_blocks_lie_in_the_same_cell()
    {
        var (x, z) = Column.InBlocks(-1.5, 2.25, 4);

        await Assert.That((x, z)).IsEqualTo((-6d, 9d));
        await Assert.That(Column.CellHolding(x, z, 4)).IsEqualTo(Column.Holding(-1.5, 2.25));
    }

    [Test]
    public async Task A_height_half_way_between_two_courses_goes_up()
    {
        await Assert.That(new[] { 3.49, 3.5, 4.0, -2.5, -2.51 }.Select(Column.CourseNearest)).IsEquivalentTo([3, 4, 4, -2, -3]);
    }

    [Test]
    public async Task The_columns_square_to_a_way_stand_on_both_its_sides_within_reach()
    {
        var (right, left) = new Column(5, 5).SquareTo((3, 0), 2);
        await Assert.That(right.SequenceEqual([new Column(5, 6), new Column(5, 7)])).IsTrue();
        await Assert.That(left.SequenceEqual([new Column(5, 4), new Column(5, 3)])).IsTrue();

        var slanted = new Column(5, 5).SquareTo((1, 4), 4);
        await Assert.That(slanted.Right.SequenceEqual([new Column(4, 6), new Column(3, 7)])).IsTrue();
        await Assert.That(slanted.Left.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_way_that_leads_nowhere_has_no_columns_square_to_it()
    {
        var (right, left) = new Column(5, 5).SquareTo((0, 0), 4);
        await Assert.That(right.Concat(left)).IsEmpty();
    }
}
