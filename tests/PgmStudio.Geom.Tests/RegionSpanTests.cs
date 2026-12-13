namespace PgmStudio.Geom.Tests;

/// <summary>
/// <see cref="RegionSpan"/> holds a block when PGM's region holds its centre: bounds in either order, both
/// edges included.
/// </summary>
public sealed class RegionSpanTests
{
    [Test]
    public async Task Integer_bounds_hold_min_through_one_short_of_max()
    {
        await Assert.That(RegionSpan.Blocks(-10, 15)).IsEqualTo((-10, 14));
        await Assert.That(RegionSpan.Blocks(4, 5)).IsEqualTo((4, 4));
    }

    [Test]
    public async Task The_corners_may_come_in_either_order()
    {
        await Assert.That(RegionSpan.Blocks(15, -10)).IsEqualTo(RegionSpan.Blocks(-10, 15));
        await Assert.That(RegionSpan.HoldsPoint(15, -10, -10)).IsTrue();
        await Assert.That(RegionSpan.HoldsPoint(15, -10, 15.5)).IsFalse();
    }

    /// <summary>Every block the span names has its centre inside, and the blocks either side of it do not.</summary>
    [Test]
    public async Task Fractional_bounds_hold_the_blocks_whose_centres_they_hold()
    {
        double[] bounds = [-3.7, -3.5, -3.2, -0.5, 0, 0.3, 0.5, 0.7, 2.5, 3.3, 3.5, 4];
        foreach (var min in bounds)
            foreach (var max in bounds.Where(bound => bound > min))
            {
                var (first, last) = RegionSpan.Blocks(min, max);
                for (var block = first - 2; block <= last + 2; block++)
                {
                    var centre = block + 0.5;
                    await Assert.That(block >= first && block <= last).IsEqualTo(min <= centre && centre <= max)
                        .Because($"block {block} of [{min}, {max}]");
                    await Assert.That(RegionSpan.HoldsBlock(min, max, block)).IsEqualTo(block >= first && block <= last);
                }
            }
        await Assert.That(RegionSpan.Blocks(0, 3.3)).IsEqualTo((0, 2));
        await Assert.That(RegionSpan.Blocks(0.5, 8.5)).IsEqualTo((0, 8));
    }

    [Test]
    public async Task A_point_on_either_edge_is_inside()
    {
        await Assert.That(RegionSpan.HoldsPoint(0, 5, 0)).IsTrue();
        await Assert.That(RegionSpan.HoldsPoint(0, 5, 4.999)).IsTrue();
        await Assert.That(RegionSpan.HoldsPoint(0, 5, 5)).IsTrue();
        await Assert.That(RegionSpan.HoldsPoint(0, 5, 5.001)).IsFalse();
    }

    [Test]
    public async Task A_span_narrower_than_a_blocks_centre_holds_no_block()
    {
        var (first, last) = RegionSpan.Blocks(0.6, 1.4);
        await Assert.That(last < first).IsTrue();
        await Assert.That(RegionSpan.Cells(new PgmRectangle(0.6, 0, 1.4, 3)).Any()).IsFalse();
    }

    [Test]
    public async Task A_rectangle_holds_its_cells_max_exclusive()
    {
        var rect = new PgmRectangle(-10, -10, 15, 10);

        await Assert.That(RegionSpan.Blocks(rect)).IsEqualTo(new ColumnRect(-10, -10, 15, 10));
        await Assert.That(RegionSpan.Cells(rect).Count()).IsEqualTo(25 * 20);
        await Assert.That(RegionSpan.HoldsBlock(rect, 14, 9)).IsTrue();
        await Assert.That(RegionSpan.HoldsBlock(rect, 15, 9)).IsFalse();
        await Assert.That(RegionSpan.Around([rect, new PgmRectangle(20, 0, 22, 30)])).IsEqualTo(new ColumnRect(-10, -10, 22, 30));
    }

    [Test]
    public async Task A_region_of_two_rectangles_holds_their_columns_once_and_stops_one_short_of_each_max()
    {
        var columns = RegionSpan.Columns([new PgmRectangle(0, 0, 4, 2), new PgmRectangle(2, 0, 6, 2)]);
        await Assert.That(columns.Count).IsEqualTo(12);
        await Assert.That(columns.Bounds).IsEqualTo(new ColumnRect(0, 0, 6, 2));
        await Assert.That(columns.Contains(6, 0)).IsFalse();
    }
}
