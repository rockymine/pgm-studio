using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests;

public sealed class ColumnsTests
{
    /// <summary>A plan drawn as rows of text: <c>#</c> is a held column, anything else is not; row 0 is z 0.</summary>
    private static Columns Drawn(params string[] rows) =>
        Columns.Of(rows.SelectMany((row, z) => row.Select((mark, x) => (mark, x)).Where(cell => cell.mark == '#')
            .Select(cell => new Column(cell.x, z))));

    [Test]
    public async Task A_set_shares_ground_with_its_image_by_area_where_the_image_lands_between_columns()
    {
        var plate = Columns.Of(new ColumnRect(0, 0, 3, 2));

        await Assert.That(plate.SharedWith(Turn.Clockwise, 1.5, 1)).IsEqualTo(0.5);
        await Assert.That(plate.SharedWith(Turn.HalfTurn, 1.5, 1)).IsEqualTo(1.0);
        await Assert.That(plate.SharedWith(Turn.FlipX, 3, 1)).IsEqualTo(0.0);
    }

    [Test]
    public async Task A_point_is_held_by_the_column_whose_block_span_contains_it()
    {
        await Assert.That(Column.Holding(3.5, 7.0)).IsEqualTo(new Column(3, 7));
        await Assert.That(Column.Holding(-0.5, -3.0)).IsEqualTo(new Column(-1, -3));
        await Assert.That(Column.Holding(-2.99, 0.99)).IsEqualTo(new Column(-3, 0));
    }

    [Test]
    public async Task Steps_between_columns_count_a_diagonal_as_one()
    {
        await Assert.That(new Column(2, 3).StepsTo(new Column(2, 3))).IsEqualTo(0);
        await Assert.That(new Column(0, 0).StepsTo(new Column(1, 1))).IsEqualTo(1);
        await Assert.That(new Column(0, 0).SideStepsTo(new Column(-1, 1))).IsEqualTo(2);
        await Assert.That(new Column(-2, 5).StepsTo(new Column(3, 2))).IsEqualTo(5);
    }

    [Test]
    public async Task Bends_counts_the_inward_corners_of_the_outline()
    {
        await Assert.That(Columns.Of(new ColumnRect(0, 0, 5, 1)).Bends()).IsEqualTo(0);
        await Assert.That(Columns.Of(new ColumnRect(0, 0, 4, 4)).Bends()).IsEqualTo(0);
        await Assert.That(Columns.Of((Column[])[(0, 0), (0, 1), (0, 2), (1, 2), (2, 2)]).Bends()).IsEqualTo(1);
    }

    [Test]
    public async Task RunsAlong_counts_the_unbroken_runs_on_a_line()
    {
        var u = Columns.Of((Column[])[(0, 0), (2, 0), (0, 1), (2, 1), (0, 2), (1, 2), (2, 2)]);
        await Assert.That(u.RunsAlong(new ColumnRect(0, 0, 3, 1))).IsEqualTo(2);
        await Assert.That(u.RunsAlong(new ColumnRect(0, 2, 3, 3))).IsEqualTo(1);
        await Assert.That(u.RunsAlong(new ColumnRect(1, 0, 2, 3))).IsEqualTo(1);
        await Assert.That(u.RunsAlong(new ColumnRect(5, 0, 6, 3))).IsEqualTo(0);
    }

    [Test]
    public async Task HasFold_is_true_when_a_line_crosses_two_runs_and_false_for_staircases()
    {
        await Assert.That(Columns.Of((Column[])[(0, 0), (2, 0), (0, 1), (2, 1), (0, 2), (1, 2), (2, 2)]).HasFold()).IsTrue();
        await Assert.That(Columns.Of(new ColumnRect(0, 0, 3, 3)).HasFold()).IsFalse();
        await Assert.That(Columns.Of(new ColumnRect(0, 0, 5, 1)).HasFold()).IsFalse();
        await Assert.That(Columns.Of((Column[])[(0, 0), (1, 0), (1, 1), (2, 1), (3, 1), (3, 2)]).HasFold()).IsFalse();
        await Assert.That(Columns.Of((Column[])[(0, 0), (1, 0), (1, 1), (2, 1), (3, 1), (3, 0)]).HasFold()).IsTrue();
    }

    [Test]
    public async Task A_column_named_twice_is_held_once_and_the_bounds_end_one_past_the_last()
    {
        var set = Columns.Of((Column[])[new Column(2, 3), new Column(2, 3), new Column(4, 5)]);
        await Assert.That(set.Count).IsEqualTo(2);
        await Assert.That(set.Bounds).IsEqualTo(new ColumnRect(2, 3, 5, 6));
        await Assert.That(set.Contains(4, 5)).IsTrue();
        await Assert.That(set.Contains(3, 4)).IsFalse();
    }

    [Test]
    public async Task Two_sets_built_in_different_orders_are_equal()
    {
        var one = Columns.Of((Column[])[new Column(0, 0), new Column(5, 1), new Column(-3, 2)]);
        var other = Columns.Of((Column[])[new Column(-3, 2), new Column(0, 0), new Column(5, 1)]);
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
    public async Task Parts_grow_over_a_gap_as_wide_as_the_steps_allow()
    {
        var set = Columns.Of([(0, 0), (2, 2), (5, 2), (5, 0)]);
        await Assert.That(set.Components(1).Count).IsEqualTo(4);
        await Assert.That(set.Components(2).Select(part => part.Count)).IsEquivalentTo(new[] { 2, 2 });
        await Assert.That(set.Components(3).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Parts_grown_one_step_are_the_parts_joined_by_edge_and_corner()
    {
        var set = Drawn(
            "##..#",
            "##...",
            "..##.",
            "#.##.");
        await Assert.That(set.Components(1).SequenceEqual(set.Components(Neighbours.Eight))).IsTrue();
        await Assert.That(set.Components(1).Count).IsEqualTo(3);
    }

    [Test]
    public async Task Stretches_come_largest_first_then_by_middle_and_count_what_the_floor_leaves_out()
    {
        var cells = Columns.Of([new ColumnRect(20, 0, 22, 2), new ColumnRect(0, 0, 2, 2), new ColumnRect(0, 10, 3, 13), new ColumnRect(3, 13, 4, 14)]);

        var (named, unnamed) = cells.Stretches(floor: 2);

        await Assert.That(string.Join(" ", named.Select(part => $"{part.Count}@{part.Middle.X},{part.Middle.Z}"))).IsEqualTo("9@1,11 4@1,1 4@21,1");
        await Assert.That(unnamed).IsEqualTo(1).Because("a column touching at a corner is a stretch of its own");
    }

    [Test]
    public async Task Reached_takes_no_step_that_does_not_join()
    {
        var ring = Drawn("###", "#.#", "###");

        var reached = ring.Reached([new Column(0, 0)], joins: (from, to) => from.X == to.X);

        await Assert.That(reached).IsEqualTo(Columns.Of(new ColumnRect(0, 0, 1, 3)));
    }

    [Test]
    public async Task StepsFrom_counts_the_walk_round_a_hole_and_leaves_out_what_no_seed_joins()
    {
        var set = Drawn("###.#", "#.#..", "#.#..");

        var steps = set.StepsFrom([new Column(0, 2), new Column(9, 9)]);

        await Assert.That(steps[(0, 2)]).IsEqualTo(0);
        await Assert.That(steps[(2, 2)]).IsEqualTo(6);
        await Assert.That(steps.ContainsKey((4, 0))).IsFalse();
        await Assert.That(set.StepsFrom([new Column(0, 2)], most: 2).Count).IsEqualTo(3);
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
        var rings = Columns.Of((Column[])[new Column(0, 0)]).Rings(2);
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
        var held = Columns.Of((Column[])[new Column(2, 0), new Column(0, -2), new Column(1, 1)]);
        await Assert.That(new Column(0, 0).NearestWithin(2, held.Contains)).IsEqualTo(new Column(1, 1));
        await Assert.That(new Column(0, 0).NearestWithin(0, held.Contains)).IsNull();
        var tied = Columns.Of((Column[])[new Column(2, 0), new Column(0, -2)]);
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
    public async Task Two_places_are_joined_until_the_columns_between_them_are_left_out()
    {
        var set = Drawn(
            "###..###",
            "########",
            "###..###");
        var (west, east) = (Columns.Of([new Column(0, 0)]), Columns.Of([new Column(7, 2)]));

        await Assert.That(set.Joins(west, east, Columns.Empty)).IsTrue();
        await Assert.That(set.Joins(west, east, Columns.Of([new Column(3, 1)]))).IsFalse();
        await Assert.That(set.Joins(west, east, Columns.Of([new Column(1, 1)]))).IsTrue();
        await Assert.That(set.Joins(west, Columns.Of([new Column(3, 0)]), Columns.Empty)).IsFalse();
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
        var point = Columns.Of((Column[])[new Column(0, 0)]);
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
        await Assert.That(set.Shifted(Side.North, 2)).IsEqualTo(set.Shifted(0, -2));
        await Assert.That(set.Shifted(Side.East, 2)).IsEqualTo(set.Shifted(2, 0));
    }

    [Test]
    public async Task A_half_turned_about_a_block_edge_lands_on_its_mirror_columns()
    {
        var half = Columns.Of(new ColumnRect(-5, -2, 0, 2));
        var fold = new Fold(FoldMode.Rot180);
        var image = fold.Image(half, 1);
        await Assert.That(image).IsEqualTo(Columns.Of(new ColumnRect(0, -2, 5, 2)));
        await Assert.That(fold.Image(image, 1)).IsEqualTo(half);
    }

    [Test]
    public async Task Enumeration_runs_row_by_row()
    {
        var set = Columns.Of((Column[])[new Column(1, 1), new Column(0, 1), new Column(5, 0)]);
        await Assert.That(set.ToList()).IsEquivalentTo(new[] { new Column(5, 0), new Column(0, 1), new Column(1, 1) });
        await Assert.That(set.First()).IsEqualTo(new Column(5, 0));
    }

    /// <summary>The count written out cell by cell as an oracle: seed every cell with an eight-neighbour outside
    /// the set, then flood four-connected.</summary>
    private static Dictionary<Column, int> Original(HashSet<Column> region)
    {
        bool Holds(int x, int z) => region.Contains((x, z));
        bool OnPerimeter(int x, int z)
        {
            if (!Holds(x, z)) return false;
            for (var dx = -1; dx <= 1; dx++)
                for (var dz = -1; dz <= 1; dz++)
                    if ((dx != 0 || dz != 0) && !Holds(x + dx, z + dz)) return true;
            return false;
        }

        var steps = new Dictionary<Column, int>();
        var queue = new Queue<Column>();
        foreach (var (x, z) in region)
            if (OnPerimeter(x, z)) { steps[(x, z)] = 0; queue.Enqueue((x, z)); }
        while (queue.Count > 0)
        {
            var (x, z) = queue.Dequeue();
            var next = steps[(x, z)] + 1;
            foreach (var (nx, nz) in new[] { (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1) })
                if (Holds(nx, nz) && !steps.ContainsKey((nx, nz)))
                {
                    steps[(nx, nz)] = next;
                    queue.Enqueue((nx, nz));
                }
        }
        return steps;
    }

    private static HashSet<Column> Block(int minX, int minZ, int maxX, int maxZ)
    {
        var cells = new HashSet<Column>();
        for (var x = minX; x <= maxX; x++)
            for (var z = minZ; z <= maxZ; z++) cells.Add((x, z));
        return cells;
    }

    [Test]
    [Arguments("rectangle")]
    [Arguments("ell")]
    [Arguments("tee")]
    [Arguments("holed")]
    [Arguments("split")]
    [Arguments("crook")]
    public async Task Steps_in_answer_the_cell_by_cell_count(string shape)
    {
        var cells = shape switch
        {
            "rectangle" => Block(0, 0, 9, 6),
            // Two arms meeting, so the cell in the crook has four orthogonal neighbours inside the set and is
            // still on the outline — the case an orthogonal seed test gets wrong.
            "ell" => [.. Block(0, 0, 10, 6), .. Block(0, 7, 5, 13)],
            "tee" => [.. Block(0, 0, 12, 4), .. Block(4, 5, 8, 14)],
            "holed" => [.. Block(0, 0, 10, 10).Except(Block(4, 4, 6, 6))],
            "split" => [.. Block(0, 0, 4, 4), .. Block(20, 20, 26, 24)],
            // Two blocks touching only at a corner: nothing steps diagonally, so the flood cannot cross.
            "crook" => [.. Block(0, 0, 3, 3), .. Block(4, 4, 7, 7)],
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };

        var lifted = Columns.Of(cells.Select(column => (Geom.Column)column)).StepsIn(Neighbours.Eight);
        var original = Original(cells);

        await Assert.That((shape, lifted.Count)).IsEqualTo((shape, original.Count));
        foreach (var (cell, step) in original)
            await Assert.That((shape, cell, lifted.GetValueOrDefault(cell, -1))).IsEqualTo((shape, cell, step));
    }

    [Test]
    public async Task The_edge_is_nought_and_the_count_grows_inward()
    {
        var steps = Columns.Of(Block(0, 0, 8, 8).Select(column => (Geom.Column)column)).StepsIn(Neighbours.Eight);

        await Assert.That(steps[(0, 0)]).IsEqualTo(0);      // a corner of the edge
        await Assert.That(steps[(4, 0)]).IsEqualTo(0);      // mid-edge
        await Assert.That(steps[(1, 1)]).IsEqualTo(1);
        await Assert.That(steps[(4, 4)]).IsEqualTo(4);      // the middle of a 9x9
        await Assert.That(steps.ContainsKey((9, 9))).IsFalse();   // outside the region
    }

    [Test]
    public async Task A_capped_count_agrees_up_to_the_cap_and_leaves_out_what_lies_further_in()
    {
        var region = Columns.Of(Block(0, 0, 8, 8).Select(column => (Geom.Column)column));
        var full = region.StepsIn(Neighbours.Eight);
        var capped = region.StepsIn(Neighbours.Eight, most: 2);

        foreach (var (cell, step) in full)
            await Assert.That((cell, capped.GetValueOrDefault(cell, -1))).IsEqualTo((cell, step <= 2 ? step : -1));
    }

    [Test]
    public async Task A_cell_counts_to_the_edge_actually_nearest_it()
    {
        // Multi-source, not one seed at a time: the narrow arm of an L is two wide, so nothing in it is more
        // than one step from a wall however far it runs from the hall.
        HashSet<Column> ell = [.. Block(0, 0, 20, 20), .. Block(21, 0, 24, 3)];
        var steps = Columns.Of(ell.Select(column => (Geom.Column)column)).StepsIn(Neighbours.Eight);

        await Assert.That(steps[(23, 1)]).IsEqualTo(1);
        await Assert.That(steps[(10, 10)]).IsEqualTo(10);
    }

    [Test]
    public async Task The_answer_does_not_depend_on_the_order_the_cells_arrive_in()
    {
        HashSet<Column> shape = [.. Block(0, 0, 10, 6), .. Block(0, 7, 5, 13)];
        var forward = Columns.Of(shape.OrderBy(c => c.X).ThenBy(c => c.Z).ToList().Select(column => (Geom.Column)column)).StepsIn(Neighbours.Eight);
        var backward = Columns.Of(shape.OrderByDescending(c => c.Z).ThenByDescending(c => c.X).ToList().Select(column => (Geom.Column)column)).StepsIn(Neighbours.Eight);

        await Assert.That(forward.Count).IsEqualTo(backward.Count);
        foreach (var (cell, step) in forward)
            await Assert.That((cell, backward.GetValueOrDefault(cell, -1))).IsEqualTo((cell, step));
    }

    /// <summary>A column at the edge of the frame it is read within counts as rim, as one beside an unheld
    /// column does.</summary>
    [Test]
    public async Task A_frame_edge_is_rim_too()
    {
        var inside = Columns.Of(Block(0, 0, 9, 9).Select(column => (Geom.Column)column)).StepsIn(within: new ColumnRect(0, 0, 5, 10));

        await Assert.That(inside[(4, 5)]).IsEqualTo(0);
        await Assert.That(inside[(3, 5)]).IsEqualTo(1);
        await Assert.That(inside[(0, 5)]).IsEqualTo(0);
    }

    [Test]
    public async Task Sets_that_touch_one_through_another_are_one_group()
    {
        Columns Square(int x, int z) => Columns.Of(ColumnRect.FromSize(x, z, 2, 2));
        Columns[] sets = [Square(0, 0), Square(20, 0), Square(4, 0), Square(2, 0), Square(6, 2)];

        await Assert.That(Columns.Groups(sets).Select(group => string.Join(",", group))).IsEquivalentTo(["0,2,3", "1", "4"]);
        await Assert.That(Columns.Groups(sets, Neighbours.Eight).Select(group => string.Join(",", group))).IsEquivalentTo(["0,2,3,4", "1"]);
    }

    [Test]
    public async Task The_inmost_column_lies_in_the_widest_part_and_in_the_middle_of_a_line()
    {
        await Assert.That(DistanceTransform.Inmost(Columns.Of([ColumnRect.FromSize(0, 0, 30, 1), ColumnRect.FromSize(0, 0, 5, 5)]))).IsEqualTo(new Column(2, 2));
        await Assert.That(DistanceTransform.Inmost(Columns.Of(ColumnRect.FromSize(10, 7, 5, 1)))).IsEqualTo(new Column(12, 7));
    }
}
