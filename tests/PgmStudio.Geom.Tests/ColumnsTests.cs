namespace PgmStudio.Geom.Tests;

public sealed class ColumnsTests
{
    /// <summary>A plan drawn as rows of text: <c>#</c> is a held column, anything else is not; row 0 is z 0.</summary>
    private static Columns Drawn(params string[] rows) =>
        Columns.Of(rows.SelectMany((row, z) => row.Select((mark, x) => (mark, x)).Where(cell => cell.mark == '#')
            .Select(cell => new Column(cell.x, z))));

    [Test]
    public async Task A_column_named_twice_is_held_once_and_the_bounds_end_one_past_the_last()
    {
        var set = Columns.Of([new Column(2, 3), new Column(2, 3), new Column(4, 5)]);
        await Assert.That(set.Count).IsEqualTo(2);
        await Assert.That(set.Bounds).IsEqualTo(new ColumnRect(2, 3, 5, 6));
        await Assert.That(set.Contains(4, 5)).IsTrue();
        await Assert.That(set.Contains(3, 4)).IsFalse();
    }

    [Test]
    public async Task Two_sets_built_in_different_orders_are_equal()
    {
        var one = Columns.Of([new Column(0, 0), new Column(5, 1), new Column(-3, 2)]);
        var other = Columns.Of([new Column(-3, 2), new Column(0, 0), new Column(5, 1)]);
        await Assert.That(one).IsEqualTo(other);
        await Assert.That(one.GetHashCode()).IsEqualTo(other.GetHashCode());
    }

    [Test]
    public async Task A_rectangle_holds_exactly_its_width_times_its_depth()
    {
        var rect = new ColumnRect(-2, 5, 4, 8);
        var set = Columns.Of(rect);
        await Assert.That(set.Count).IsEqualTo(rect.Width * rect.Depth);
        await Assert.That(set.Bounds).IsEqualTo(rect);
        await Assert.That(set.Contains(4, 6)).IsFalse();
    }

    [Test]
    public async Task Union_intersect_and_except_agree_with_the_columns_counted_one_by_one()
    {
        var left = Columns.Of(new ColumnRect(0, 0, 4, 4));
        var right = Columns.Of(new ColumnRect(2, 2, 6, 6));
        await Assert.That(left.Union(right).Count).IsEqualTo(16 + 16 - 4);
        await Assert.That(left.Intersect(right)).IsEqualTo(Columns.Of(new ColumnRect(2, 2, 4, 4)));
        await Assert.That(left.Except(right).Count).IsEqualTo(12);
        await Assert.That(left.Overlaps(Columns.Of(new ColumnRect(4, 0, 5, 1)))).IsFalse();
    }

    [Test]
    public async Task Ground_touching_only_at_a_corner_is_two_parts_by_edge_and_one_by_corner()
    {
        var set = Drawn(
            "##..",
            "##..",
            "..##",
            "..##");
        await Assert.That(set.Components(Neighbours.Four).Count).IsEqualTo(2);
        await Assert.That(set.Components(Neighbours.Eight).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_join_rule_splits_a_part_where_it_refuses_the_step()
    {
        var strip = Columns.Of(new ColumnRect(0, 0, 4, 1));
        var parts = strip.Components(Neighbours.Four, (from, to) => Math.Min(from.X, to.X) != 1);
        await Assert.That(parts.Count).IsEqualTo(2);
        await Assert.That(parts.Select(part => part.Count).Order().ToList()).IsEquivalentTo([2, 2]);
    }

    [Test]
    public async Task Reached_holds_the_part_of_each_seed_and_ignores_a_seed_outside()
    {
        var set = Drawn(
            "##..",
            "....",
            "..##");
        var reached = set.Reached([new Column(0, 0), new Column(3, 1)]);
        await Assert.That(reached).IsEqualTo(Columns.Of(new ColumnRect(0, 0, 2, 1)));
    }

    [Test]
    public async Task Ring_k_holds_the_columns_k_corner_steps_out()
    {
        var rings = Columns.Of([new Column(0, 0)]).Rings(2);
        await Assert.That(rings.Select(ring => ring.Count).ToList()).IsEquivalentTo([1, 8, 16]);
        await Assert.That(rings[2].Contains(2, -2)).IsTrue();
        await Assert.That(rings[2].Contains(1, 1)).IsFalse();
    }

    [Test]
    public async Task A_set_of_rectangles_holds_every_column_of_each_and_none_between()
    {
        var set = Columns.Of([new ColumnRect(0, 0, 2, 2), new ColumnRect(5, 0, 6, 1)]);
        await Assert.That(set.Count).IsEqualTo(5);
        await Assert.That(set.Contains(3, 0)).IsFalse();
        await Assert.That(set.Bounds).IsEqualTo(new ColumnRect(0, 0, 6, 2));
    }

    [Test]
    public async Task The_nearest_held_column_is_found_ring_by_ring_with_ties_in_z_then_x_order()
    {
        var held = Columns.Of([new Column(2, 0), new Column(0, -2), new Column(1, 1)]);
        await Assert.That(new Column(0, 0).NearestWithin(2, held.Contains)).IsEqualTo(new Column(1, 1));
        await Assert.That(new Column(0, 0).NearestWithin(0, held.Contains)).IsNull();
        var tied = Columns.Of([new Column(2, 0), new Column(0, -2)]);
        await Assert.That(new Column(0, 0).NearestWithin(2, tied.Contains)).IsEqualTo(new Column(0, -2));
    }

    [Test]
    public async Task The_width_across_a_column_is_its_shorter_run()
    {
        var set = Drawn(
            "#####",
            "#####",
            "#....");
        await Assert.That(set.WidthAt(new Column(2, 0))).IsEqualTo(2);
        await Assert.That(set.WidthAt(new Column(0, 2))).IsEqualTo(1);
        await Assert.That(set.WidthAt(new Column(0, 0))).IsEqualTo(3);
    }

    [Test]
    public async Task Squares_keep_only_ground_a_square_of_that_size_fits_in()
    {
        var set = Drawn(
            "###.",
            "###.",
            "####");
        var squares = set.Squares(2);
        await Assert.That(squares).IsEqualTo(Columns.Of(new ColumnRect(0, 0, 3, 3)));
        await Assert.That(set.Squares(4).IsEmpty).IsTrue();
    }

    [Test]
    public async Task A_ring_has_one_hole_of_its_inner_size_and_an_open_bay_has_none()
    {
        var ring = Drawn(
            "#####",
            "#...#",
            "#...#",
            "#####");
        var holes = ring.Holes();
        await Assert.That(holes.Count).IsEqualTo(1);
        await Assert.That(holes[0].Count).IsEqualTo(6);
        await Assert.That(ring.Filled().Count).IsEqualTo(20);

        var bay = Drawn(
            "#####",
            "#...#",
            "#...#",
            "##.##");
        await Assert.That(bay.Holes().Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_gap_that_leaks_only_through_a_corner_is_a_hole_by_edge_steps_and_open_by_corner_steps()
    {
        var set = Drawn(
            "###.",
            "#.#.",
            "##.#",
            "....");
        await Assert.That(set.Holes(Neighbours.Four).Count).IsEqualTo(1);
        await Assert.That(set.Holes(Neighbours.Eight).Count).IsEqualTo(0);
    }

    [Test]
    public async Task The_rim_of_a_solid_square_is_its_outer_ring()
    {
        var square = Columns.Of(new ColumnRect(0, 0, 5, 5));
        await Assert.That(square.Rim().Count).IsEqualTo(16);
        await Assert.That(square.Except(square.Rim())).IsEqualTo(Columns.Of(new ColumnRect(1, 1, 4, 4)));
    }

    [Test]
    public async Task Growing_by_edge_steps_makes_a_diamond_and_by_corner_steps_a_square()
    {
        var point = Columns.Of([new Column(0, 0)]);
        await Assert.That(point.Grown(2, Neighbours.Four).Count).IsEqualTo(13);
        await Assert.That(point.Grown(2, Neighbours.Eight)).IsEqualTo(Columns.Of(new ColumnRect(-2, -2, 3, 3)));
    }

    [Test]
    public async Task Shrinking_undoes_growing_a_square_by_corner_steps()
    {
        var square = Columns.Of(new ColumnRect(0, 0, 6, 4));
        await Assert.That(square.Grown(2, Neighbours.Eight).Shrunk(2, Neighbours.Eight)).IsEqualTo(square);
        await Assert.That(square.Shrunk(2).Count).IsEqualTo(0);
    }

    [Test]
    public async Task The_distance_to_a_set_is_between_centres_and_zero_inside()
    {
        var square = Columns.Of(new ColumnRect(0, 0, 3, 3));
        await Assert.That(square.DistanceTo(new Column(1, 1))).IsEqualTo(0.0);
        await Assert.That(square.DistanceTo(new Column(6, 2))).IsEqualTo(4.0);
        await Assert.That(square.DistanceTo(new Column(5, 6))).IsEqualTo(5.0);
        await Assert.That(Columns.Empty.DistanceTo(new Column(0, 0))).IsEqualTo(double.PositiveInfinity);
    }

    [Test]
    public async Task Shifting_moves_every_column_and_keeps_the_count()
    {
        var set = Drawn("#.#", ".#.");
        var moved = set.Shifted(10, -4);
        await Assert.That(moved.Count).IsEqualTo(set.Count);
        await Assert.That(moved.Contains(10, -4)).IsTrue();
        await Assert.That(moved.Contains(11, -3)).IsTrue();
        await Assert.That(moved.Shifted(-10, 4)).IsEqualTo(set);
    }

    [Test]
    public async Task A_half_turned_about_a_block_edge_lands_on_its_mirror_columns()
    {
        var half = Columns.Of(new ColumnRect(-5, -2, 0, 2));
        var image = half.Image("rot_180", 0, 0, 1);
        await Assert.That(image).IsEqualTo(Columns.Of(new ColumnRect(0, -2, 5, 2)));
        await Assert.That(image.Image("rot_180", 0, 0, 1)).IsEqualTo(half);
    }

    [Test]
    public async Task Enumeration_runs_row_by_row()
    {
        var set = Columns.Of([new Column(1, 1), new Column(0, 1), new Column(5, 0)]);
        await Assert.That(set.ToList()).IsEquivalentTo(new[] { new Column(5, 0), new Column(0, 1), new Column(1, 1) });
        await Assert.That(set.First()).IsEqualTo(new Column(5, 0));
    }
}
