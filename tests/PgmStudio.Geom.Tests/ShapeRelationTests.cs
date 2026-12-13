namespace PgmStudio.Geom.Tests;

public sealed class ShapeRelationTests
{
    private static readonly ColumnRect Home = new(0, 0, 4, 4);

    [Test]
    public async Task Rectangles_sharing_a_column_overlap()
    {
        var relation = ShapeRelation.Of(Home, new ColumnRect(3, 3, 6, 6));
        await Assert.That(relation.Contact).IsEqualTo(ShapeContact.Overlap);
        await Assert.That((relation.AcrossX, relation.AcrossZ)).IsEqualTo((1, 1));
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
        await Assert.That((relation.GapX, relation.GapZ, relation.Gap)).IsEqualTo((3, 5, 5));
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
}
