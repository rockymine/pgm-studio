namespace PgmStudio.Geom.Tests;

/// <summary>A <see cref="Turn"/> keeps a box, its cells and its directions, is undone by its inverse, and is one of eight.</summary>
public sealed class TurnTests
{
    private const int Width = 7, Height = 4;

    private static readonly Turn[] All = Enum.GetValues<Turn>();

    [Test]
    public async Task The_box_lands_on_its_turned_extent()
    {
        foreach (var turn in All)
        {
            var (width, height) = turn.Extent(Width, Height);
            await Assert.That(turn.Rect(ColumnRect.FromSize(0, 0, Width, Height), Width, Height))
                .IsEqualTo(ColumnRect.FromSize(0, 0, width, height)).Because(turn.ToString());
        }
    }

    [Test]
    public async Task A_rectangle_keeps_its_cells_and_lands_inside_the_box()
    {
        var rect = ColumnRect.FromSize(1, 2, 3, 1);
        foreach (var turn in All)
        {
            var turned = turn.Rect(rect, Width, Height);
            var (width, height) = turn.Extent(Width, Height);
            await Assert.That(turned.Width * turned.Depth).IsEqualTo(rect.Width * rect.Depth).Because(turn.ToString());
            await Assert.That(turned.MinX >= 0 && turned.MinZ >= 0 && turned.MaxX <= width && turned.MaxZ <= height)
                .IsTrue().Because(turn.ToString());
        }
    }

    [Test]
    public async Task A_direction_is_the_difference_of_two_turned_points()
    {
        foreach (var turn in All)
            foreach (var (dx, dz) in new[] { (1, 0), (0, 1), (-1, 0), (0, -1) })
            {
                var (fromX, fromZ) = turn.Point(2, 1, Width, Height);
                var (toX, toZ) = turn.Point(2 + dx, 1 + dz, Width, Height);
                await Assert.That(turn.Direction(dx, dz)).IsEqualTo(((int)(toX - fromX), (int)(toZ - fromZ)))
                    .Because(turn.ToString());
            }
    }

    [Test]
    public async Task Each_turn_is_undone_by_its_inverse()
    {
        var rect = ColumnRect.FromSize(1, 2, 3, 1);
        foreach (var turn in All)
        {
            var (width, height) = turn.Extent(Width, Height);
            await Assert.That(turn.Inverse().Rect(turn.Rect(rect, Width, Height), width, height)).IsEqualTo(rect)
                .Because(turn.ToString());
        }
    }

    [Test]
    public async Task The_eight_turns_are_the_eight_signed_axis_swaps()
    {
        var images = All.Select(turn => turn.Direction(1, 2)).ToHashSet();
        await Assert.That(images.Count).IsEqualTo(8);
        foreach (var turn in All)
        {
            var (ax, az) = turn.Direction(1, 0);
            var (bx, bz) = turn.Direction(0, 1);
            await Assert.That(ax * bz - az * bx < 0).IsEqualTo(turn.Reflects()).Because(turn.ToString());
        }
    }

    [Test]
    public async Task Quarters_count_clockwise_and_wrap()
    {
        await Assert.That(Turns.Quarters(1)).IsEqualTo(Turn.Clockwise);
        await Assert.That(Turns.Quarters(2)).IsEqualTo(Turn.HalfTurn);
        await Assert.That(Turns.Quarters(-1)).IsEqualTo(Turn.Anticlockwise);
        await Assert.That(Turns.Quarters(4)).IsEqualTo(Turn.None);
    }

    [Test]
    public async Task One_turn_then_another_is_the_turn_that_does_both()
    {
        foreach (var first in All)
            foreach (var next in All)
            {
                var (dx, dz) = first.Direction(3, 5);
                await Assert.That(first.Then(next).Direction(3, 5)).IsEqualTo(next.Direction(dx, dz)).Because($"{first} then {next}");
            }
    }
}
