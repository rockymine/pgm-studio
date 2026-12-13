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
}
