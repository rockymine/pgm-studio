namespace PgmStudio.Geom.Tests;

public sealed class ColumnRectTests
{
    /// <summary>A rect's box holds exactly the rect's columns: the max of a rect is one past its last block.</summary>
    [Test]
    public async Task A_box_holds_the_columns_of_its_rect_and_no_more()
    {
        var rect = new ColumnRect(-2, 5, 4, 8);
        var box = rect.Box(10, 12);
        await Assert.That(box.Width).IsEqualTo(rect.Width);
        await Assert.That(box.Depth).IsEqualTo(rect.Depth);
        await Assert.That(box.Contains(3, 10, 7)).IsTrue();
        await Assert.That(box.Contains(4, 10, 7)).IsFalse();
        await Assert.That(box.Contains(3, 10, 8)).IsFalse();
    }

    /// <summary>The last column on each axis is one before the half-open end.</summary>
    [Test]
    public async Task The_last_column_is_one_before_the_end()
    {
        var rect = ColumnRect.Around([(3, -4), (7, 2)]);

        await Assert.That((rect.LastX, rect.LastZ)).IsEqualTo((7, 2));
        await Assert.That((rect.MaxX, rect.MaxZ)).IsEqualTo((8, 3));
    }

    /// <summary>The short and long side count blocks either way round.</summary>
    [Test]
    public async Task The_short_side_is_the_narrower_span_in_either_orientation()
    {
        var wide = new ColumnRect(0, 0, 12, 5);
        var deep = new ColumnRect(0, 0, 5, 12);

        await Assert.That((wide.ShortSide, wide.LongSide)).IsEqualTo((5, 12));
        await Assert.That((deep.ShortSide, deep.LongSide)).IsEqualTo((5, 12));
    }
}
