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

    [Test]
    public async Task The_cells_run_row_by_row_or_one_line_along_z_after_the_other()
    {
        var rect = ColumnRect.FromSize(-1, 4, 2, 2);

        await Assert.That(rect.Cells()).IsEquivalentTo(new Column[] { new(-1, 4), new(0, 4), new(-1, 5), new(0, 5) }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(rect.CellsAlongZ()).IsEquivalentTo(new Column[] { new(-1, 4), new(-1, 5), new(0, 4), new(0, 5) }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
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

    [Test]
    public async Task A_strip_lies_just_outside_its_side_and_a_negative_depth_just_inside()
    {
        var room = new ColumnRect(0, 0, 5, 3);
        await Assert.That(room.Strip(Side.North, 2)).IsEqualTo(new ColumnRect(0, -2, 5, 0));
        await Assert.That(room.Strip(Side.South, 1)).IsEqualTo(new ColumnRect(0, 3, 5, 4));
        await Assert.That(room.Strip(Side.West, 1)).IsEqualTo(new ColumnRect(-1, 0, 0, 3));
        await Assert.That(room.Strip(Side.East, -1)).IsEqualTo(new ColumnRect(4, 0, 5, 3));
        await Assert.That(room.Strip(Side.North, -1)).IsEqualTo(new ColumnRect(0, 0, 5, 1));
        await Assert.That(room.Along(Side.North)).IsEqualTo(new Span(0, 5));
        await Assert.That(room.Across(Side.East)).IsEqualTo(new Span(0, 5));
    }

    [Test]
    public async Task Stretches_join_equal_neighbours_in_a_row_and_leave_out_columns_with_no_value()
    {
        var found = new ColumnRect(0, 0, 5, 2).Stretches(column => column switch
        {
            { Z: 0, X: < 2 } => "a",
            { Z: 0, X: 3 } => "b",
            { Z: 1 } => "a",
            _ => null,
        }).ToList();

        await Assert.That(found).IsEquivalentTo(
            [(new ColumnRect(0, 0, 2, 1), "a"), (new ColumnRect(3, 0, 4, 1), "b"), (new ColumnRect(0, 1, 5, 2), "a")]);
    }

    [Test]
    public async Task The_clear_columns_between_two_rectangles_run_from_the_first_empty_one_to_the_last()
    {
        var room = new ColumnRect(0, 0, 4, 4);
        await Assert.That(room.ClearTo(new ColumnRect(7, 0, 10, 4))).IsEqualTo((new Column(4, 1), new Column(6, 1)));
        await Assert.That(room.ClearTo(new ColumnRect(-5, 6, -2, 9))).IsEqualTo((new Column(-1, 4), new Column(-2, 5)));
        await Assert.That(room.ClearTo(new ColumnRect(4, 0, 8, 4))).IsNull();
    }

    [Test]
    public async Task The_margin_round_a_rectangle_is_its_narrowest_side_and_negative_past_an_edge()
    {
        var room = new ColumnRect(0, 0, 10, 8);

        await Assert.That(room.MarginRound(new ColumnRect(2, 3, 5, 7))).IsEqualTo(1);
        await Assert.That(room.MarginRound(room)).IsEqualTo(0);
        await Assert.That(room.MarginRound(new ColumnRect(4, 2, 12, 5))).IsEqualTo(-2);
        await Assert.That(new Rectangle(0, 1, 5, 4).Centre).IsEqualTo((2.5, 2.5));
    }

    [Test]
    [Arguments(Side.North)]
    [Arguments(Side.South)]
    [Arguments(Side.West)]
    [Arguments(Side.East)]
    public async Task In_from_a_side_counts_its_own_row_as_none_and_goes_negative_outside(Side side)
    {
        var rect = ColumnRect.FromSize(3, 5, 7, 4);

        foreach (var inside in rect.Strip(side, -1).Cells()) await Assert.That(rect.InFrom(side, inside)).IsEqualTo(0);
        foreach (var outside in rect.Strip(side, 2).Cells().Except(rect.Strip(side, 1).Cells())) await Assert.That(rect.InFrom(side, outside)).IsEqualTo(-2);
        foreach (var far in rect.Strip(side.Opposite(), -1).Cells())
            await Assert.That(rect.InFrom(side, far)).IsEqualTo(rect.Across(side).Length - 1);
    }

    [Test]
    public async Task The_middle_leaves_the_odd_column_on_the_high_side()
    {
        await Assert.That(ColumnRect.FromSize(0, 0, 9, 6).Middle(3, 2)).IsEqualTo(ColumnRect.FromSize(3, 2, 3, 2));
        await Assert.That(ColumnRect.FromSize(0, 0, 8, 8).Middle(3, 5)).IsEqualTo(ColumnRect.FromSize(2, 1, 3, 5));
    }

    [Test]
    public async Task Between_two_rectangles_lies_what_parts_them_over_the_run_they_share()
    {
        var low = new ColumnRect(0, 0, 4, 10);

        await Assert.That(low.Between(new ColumnRect(6, 3, 9, 14))).IsEqualTo(new ColumnRect(4, 3, 6, 10));
        await Assert.That(new ColumnRect(6, 3, 9, 14).Between(low)).IsEqualTo(new ColumnRect(4, 3, 6, 10));
        await Assert.That(low.Between(new ColumnRect(1, 13, 9, 15))).IsEqualTo(new ColumnRect(1, 10, 4, 13));
        await Assert.That(low.Between(new ColumnRect(4, 0, 6, 10))).IsNull();
        await Assert.That(low.Between(new ColumnRect(6, 12, 9, 14))).IsNull();
    }

    [Test]
    public async Task The_side_of_a_square_covers_its_area()
    {
        await Assert.That(ColumnRect.SquareSide(49)).IsEqualTo(7);
    }

    [Test]
    [Arguments(Side.North, 1, 0, 5, 7)]
    [Arguments(Side.South, 1, 2, 5, 9)]
    [Arguments(Side.West, -1, 2, 5, 7)]
    [Arguments(Side.East, 1, 2, 7, 7)]
    public async Task A_side_grows_alone(Side side, int minX, int minZ, int maxX, int maxZ)
        => await Assert.That(new ColumnRect(1, 2, 5, 7).Grown(side, 2)).IsEqualTo(new ColumnRect(minX, minZ, maxX, maxZ));
}
