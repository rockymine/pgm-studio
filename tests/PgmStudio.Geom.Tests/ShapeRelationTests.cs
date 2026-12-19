namespace PgmStudio.Geom.Tests;

public sealed class ShapeRelationTests
{
    private static readonly ColumnRect Home = new(0, 0, 4, 4);

    [Test]
    public async Task Rectangles_sharing_a_column_overlap()
    {
        var relation = ShapeRelation.Of(Home, new ColumnRect(3, 3, 6, 6));
        await Assert.That(relation.Contact).IsEqualTo(ShapeContact.Overlap);
        await Assert.That(relation.Reach).IsEqualTo(0);
        await Assert.That(relation.Joins).IsTrue();
        await Assert.That(relation.Gap).IsEqualTo(0);
    }

    [Test]
    public async Task Rectangles_whose_max_meets_the_others_min_share_an_edge_and_no_column()
    {
        // Half-open: the first ends one past x 3 and the second starts at x 4, so no column is in both.
        var relation = ShapeRelation.Of(Home, new ColumnRect(4, 1, 7, 3));
        await Assert.That(relation.Contact).IsEqualTo(ShapeContact.Edge);
        await Assert.That(relation.Overlaps).IsFalse();
        await Assert.That(relation.EdgeLength).IsEqualTo(2);
        await Assert.That(relation.Joins).IsTrue();
    }

    [Test]
    public async Task Rectangles_meeting_at_one_point_touch_but_do_not_join()
    {
        var relation = ShapeRelation.Of(Home, new ColumnRect(4, 4, 6, 6));
        await Assert.That(relation.Contact).IsEqualTo(ShapeContact.Corner);
        await Assert.That(relation.Touches).IsTrue();
        await Assert.That(relation.Joins).IsFalse();
        await Assert.That(relation.EdgeLength).IsEqualTo(0);
    }

    [Test]
    public async Task Rectangles_apart_state_the_gap_on_each_axis()
    {
        var relation = ShapeRelation.Of(Home, new ColumnRect(7, 9, 9, 10));
        await Assert.That(relation.Contact).IsEqualTo(ShapeContact.Apart);
        await Assert.That((relation.Reach, relation.Gap)).IsEqualTo((6, 5));
        await Assert.That(relation.Distance).IsEqualTo(Math.Sqrt(34));
    }

    [Test]
    public async Task A_gap_on_one_axis_alone_is_the_distance()
    {
        var relation = ShapeRelation.Of(Home, new ColumnRect(1, 6, 3, 8));
        await Assert.That(relation.Distance).IsEqualTo(2d);
    }

    [Test]
    public async Task A_pair_exactly_the_margin_apart_is_not_nearer_than_it()
    {
        var two = ShapeRelation.Of(Home, new ColumnRect(6, 0, 8, 4));
        await Assert.That(two.NearerThan(2)).IsFalse();
        await Assert.That(two.NearerThan(3)).IsTrue();
        await Assert.That(ShapeRelation.Of(Home, new ColumnRect(4, 0, 6, 4)).NearerThan(0)).IsFalse()
            .Because("at a margin of 0 only shared ground is nearer");
        await Assert.That(ShapeRelation.Of(Home, new ColumnRect(3, 0, 6, 4)).NearerThan(0)).IsTrue();
    }

    [Test]
    public async Task The_relation_reads_the_same_either_way_round()
    {
        var other = new ColumnRect(-5, 2, -1, 9);
        await Assert.That(ShapeRelation.Of(other, Home)).IsEqualTo(ShapeRelation.Of(Home, other));
    }

    [Test]
    public async Task Plan_cells_relate_by_the_same_arithmetic()
    {
        await Assert.That(ShapeRelation.Of(new CellRect(0, 0, 4, 4), new CellRect(4, 1, 3, 2)))
            .IsEqualTo(ShapeRelation.Of(Home, new ColumnRect(4, 1, 7, 3)));
    }

    [Test]
    public async Task Pgm_rectangles_relate_by_the_blocks_they_cover()
    {
        // max 4 ends one past block 3, so a rectangle starting at 4 shares an edge rather than a block.
        await Assert.That(ShapeRelation.Of(new PgmRectangle(0, 0, 4, 4), new PgmRectangle(4, 0, 8, 4)).Contact)
            .IsEqualTo(ShapeContact.Edge);
    }

    [Test]
    public async Task A_rectangle_relates_to_another_as_its_columns_do()
    {
        // The rectangle form reads bounds alone; the column form reads every column. Both answer alike for
        // every placement of a second rectangle round the first, overlapping, abutting, cornering and apart.
        for (var x = -7; x <= 7; x++)
            for (var z = -7; z <= 7; z++)
            {
                var other = new ColumnRect(x, z, x + 3, z + 2);
                await Assert.That(ShapeRelation.Of(Columns.Of(Home), Columns.Of(other)))
                    .IsEqualTo(ShapeRelation.Of(Home, other)).Because($"the rectangle at {x}, {z}");
            }
    }

    [Test]
    public async Task Two_arms_of_an_outline_that_only_their_bounds_overlap_stand_apart()
    {
        // An L and a block sitting in its crook: their bounds overlap, their columns are two apart.
        var ell = Columns.Of(new ColumnRect(0, 0, 2, 8)).Union(Columns.Of(new ColumnRect(0, 6, 8, 8)));
        var block = Columns.Of(new ColumnRect(4, 0, 6, 4));
        var relation = ShapeRelation.Of(ell, block);
        await Assert.That(relation.Contact).IsEqualTo(ShapeContact.Apart);
        await Assert.That(relation.Gap).IsEqualTo(2);
        await Assert.That(relation.Distance).IsEqualTo(2d);
        await Assert.That(ShapeRelation.Of(ell.Bounds, block.Bounds).Overlaps).IsTrue();
    }

    [Test]
    public async Task An_edge_counts_every_unit_edge_two_outlines_share()
    {
        // A staircase beside a wall: its two upper steps abut it, each along one edge.
        var stairs = Columns.Of([(0, 0), (1, 0), (1, 1), (2, 1), (2, 2)]);
        var wall = Columns.Of(new ColumnRect(3, 0, 4, 3));
        var relation = ShapeRelation.Of(stairs, wall);
        await Assert.That(relation.Contact).IsEqualTo(ShapeContact.Edge);
        await Assert.That(relation.EdgeLength).IsEqualTo(2);
        await Assert.That(ShapeRelation.Of(stairs, Columns.Of(new ColumnRect(2, 0, 4, 1))).EdgeLength).IsEqualTo(2);
    }

    [Test]
    public async Task Outlines_touching_only_at_corners_do_not_join()
    {
        var diagonal = ShapeRelation.Of(Columns.Of([(0, 0), (1, 1)]), Columns.Of([(2, 2)]));
        await Assert.That(diagonal.Contact).IsEqualTo(ShapeContact.Corner);
        await Assert.That(diagonal.Joins).IsFalse();
    }
}

public sealed class ShapeRelationGroupsTests
{
    [Test]
    public async Task Areas_that_join_form_one_group_and_a_corner_touch_does_not()
    {
        ColumnRect[] areas = [new(0, 0, 4, 4), new(10, 10, 12, 12), new(4, 1, 7, 3), new(5, 5, 6, 6)];
        var groups = ShapeRelation.Groups(areas, relation => relation.Joins);
        await Assert.That(groups.Count).IsEqualTo(3);
        await Assert.That(groups[0]).IsEquivalentTo(new[] { 0, 2 });
    }

    [Test]
    public async Task Column_sets_group_by_the_same_relation()
    {
        Columns[] areas = [Columns.Of([(0, 0), (1, 0)]), Columns.Of([(5, 5)]), Columns.Of([(2, 0)])];
        var groups = ShapeRelation.Groups(areas, relation => relation.Joins);
        await Assert.That(groups.Count).IsEqualTo(2);
        await Assert.That(groups[0]).IsEquivalentTo(new[] { 0, 2 });
    }
}
