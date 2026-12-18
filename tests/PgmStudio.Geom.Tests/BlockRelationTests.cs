namespace PgmStudio.Geom.Tests;

public sealed class BlockRelationTests
{
    private static Dictionary<(int X, int Z), CourseSet> Block(int x, int y, int z) => new() { [(x, z)] = default(CourseSet).With(y) };

    private static Dictionary<(int X, int Z), CourseSet> Box(int minX, int minY, int minZ, int lastX, int lastY, int lastZ)
    {
        var box = new Dictionary<(int X, int Z), CourseSet>();
        for (var x = minX; x <= lastX; x++)
            for (var z = minZ; z <= lastZ; z++) box[(x, z)] = CourseSet.Span(minY, lastY);
        return box;
    }

    [Test]
    public async Task Two_boxes_sharing_a_block_overlap()
    {
        var relation = BlockRelation.Of(Box(0, 0, 0, 2, 2, 2), Box(2, 2, 2, 4, 4, 4));

        await Assert.That((relation.Overlaps, relation.Reach, relation.Distance)).IsEqualTo((true, 0, 0.0));
    }

    [Test]
    public async Task A_box_on_another_shares_the_faces_between_them()
    {
        var relation = BlockRelation.Of(Box(0, 0, 0, 2, 0, 2), Box(0, 1, 0, 1, 1, 1));

        await Assert.That((relation.Reach, relation.Faces, relation.TouchesOnlyAtCorners)).IsEqualTo((1, 4, false));
    }

    [Test]
    public async Task Blocks_meeting_along_an_edge_or_at_a_corner_touch_without_a_face()
    {
        var edge = BlockRelation.Of(Block(0, 5, 0), Block(1, 6, 0));
        var corner = BlockRelation.Of(Block(0, 5, 0), Block(1, 6, 1));

        await Assert.That((edge.Touches, edge.TouchesOnlyAtCorners)).IsEqualTo((true, true));
        await Assert.That((corner.Touches, corner.TouchesOnlyAtCorners, corner.Faces)).IsEqualTo((true, true, 0));
    }

    [Test]
    public async Task One_block_of_air_between_two_blocks_is_a_gap_of_one_in_every_direction()
    {
        var beside = BlockRelation.Of(Block(0, 5, 0), Block(2, 5, 0));
        var over = BlockRelation.Of(Block(0, 5, 0), Block(0, 7, 0));
        var across = BlockRelation.Of(Block(0, 5, 0), Block(2, 7, 2));

        await Assert.That((beside.Reach, beside.Gap, beside.Distance)).IsEqualTo((2, 1, 1.0));
        await Assert.That((over.Reach, over.Gap, over.Distance)).IsEqualTo((2, 1, 1.0));
        await Assert.That((across.Reach, across.Distance)).IsEqualTo((2, Math.Sqrt(3)));
    }

    [Test]
    public async Task The_straight_distance_is_read_across_the_gap_in_three_dimensions()
    {
        var relation = BlockRelation.Of(Block(0, 10, 0), Block(4, 15, 0));

        await Assert.That((relation.Reach, relation.Distance)).IsEqualTo((5, 5.0));
    }

    [Test]
    public async Task An_empty_set_is_related_to_nothing()
    {
        await Assert.That(BlockRelation.Of(new Dictionary<(int X, int Z), CourseSet>(), Block(0, 0, 0))).IsEqualTo(BlockRelation.Unrelated);
    }
}
