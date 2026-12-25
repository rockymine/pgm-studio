using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Right angles: the corners where two straight edges of a height line meet square.</summary>
public sealed class RightAnglesTests
{
    private static Dictionary<Column, int> Block(ColumnRect raised) =>
        new ColumnRect(0, 0, 12, 12).Cells().ToDictionary(cell => cell, cell => raised.Contains(cell) ? 11 : 10);

    [Test]
    public async Task A_corner_is_named_with_its_height_and_the_columns_beside_it()
    {
        var corners = RightAngles.InOrder(Block(new ColumnRect(3, 3, 9, 9))).ToList();
        var first = corners.Single(corner => corner.Cells[0] == (3, 3));
        await Assert.That(corners.Count).IsEqualTo(4);
        await Assert.That(first.Inside).IsTrue();
        await Assert.That(first.Level).IsEqualTo(11);
        await Assert.That(first.Cells).IsEquivalentTo(new Column[] { (3, 3), (4, 3), (3, 4) });
    }

    [Test]
    public async Task Corners_come_in_the_order_of_the_columns()
    {
        var tops = Block(new ColumnRect(3, 3, 9, 9));
        var forward = RightAngles.InOrder(tops).Select(corner => corner.Cells[0]).ToList();
        var backward = RightAngles.InOrder(new Dictionary<Column, int>(tops.Reverse())).Select(corner => corner.Cells[0]).ToList();
        await Assert.That(forward.SequenceEqual(tops.Keys.Where(forward.Contains))).IsTrue();
        await Assert.That(backward.SequenceEqual(Enumerable.Reverse(forward))).IsTrue();
    }

    [Test]
    public async Task The_lengths_asked_decide_what_is_a_corner()
    {
        var narrow = Block(new ColumnRect(3, 3, 5, 9));
        await Assert.That(RightAngles.InOrder(narrow)).IsEmpty();
        await Assert.That(RightAngles.InOrder(narrow, shortEdge: 2).Count()).IsEqualTo(4);
    }
}
