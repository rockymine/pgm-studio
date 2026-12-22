using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class DistanceTests
{
    private static readonly PieceId Marker = new("marker", "red", 0);
    private static readonly PieceId Tree = new("tree", "oak", 0);

    // Flat ground 0..9 over a 21 by 21 board.
    private static WorldProvenance Board()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-10, -10, 10, 10, 0, 9);
        return record;
    }

    [Test]
    public async Task A_marker_with_air_all_around_has_nothing_within_one_step()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 30, 32, Marker);

        await Assert.That(Distance.ToNearest(record, Marker, 1)).IsNull();
        await Assert.That(Distance.ToNearest(record, Marker, 30)).IsEqualTo(21);
    }

    [Test]
    public async Task A_tree_crown_meeting_a_marker_at_its_corner_is_one_step_away_and_shares_no_face()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 30, 32, Marker);
        record.Claim(3, 3, 10, 33, Tree);

        await Assert.That(Distance.ToNearest(record, Marker, 1)).IsEqualTo(1);
        var relation = Distance.Between(record, Marker, Tree);
        await Assert.That((relation.Reach, relation.TouchesOnlyAtCorners)).IsEqualTo((1, true));
    }

    [Test]
    public async Task A_thing_standing_on_the_ground_shares_its_foot_with_it()
    {
        var record = Board();
        record.ClaimRect(0, 0, 2, 2, 10, 12, Marker);

        await Assert.That(Distance.Between(record, Marker, RecordFixtures.Ground).Faces).IsEqualTo(9);
        await Assert.That(Distance.ToNearest(record, Marker, 1)).IsEqualTo(1);
    }

    [Test]
    public async Task Two_chests_walk_their_distance_apart_and_a_gap_in_the_ground_parts_them()
    {
        var near = new PieceId("chest", "red", 0);
        var far = new PieceId("chest", "blue", 0);
        var record = Board();
        record.ClaimRect(-6, 0, -6, 0, 10, 10, near);
        record.ClaimRect(6, 0, 6, 0, 10, 10, far);
        var open = new Space(record, Ground: SpaceFixtures.Ground());
        var parted = new Space(record, Ground: SpaceFixtures.Ground((x, _) => x != 0));

        // Seats beside the chests: x -7 and x 5.
        await Assert.That(Distance.Walked(open, near, far)).IsEqualTo(12);
        await Assert.That(Relations.WalkableBetween(open, near, far)).IsTrue();
        await Assert.That(Relations.ReachableOnFoot(open, near)).IsTrue();
        await Assert.That(Distance.Walked(parted, near, far)).IsNull();
        await Assert.That(Relations.WalkableBetween(parted, near, far)).IsFalse();
        await Assert.That(Distance.Walked(new Space(record), near, far)).IsNull();
    }
}

public sealed class UnheldTests
{
    private static readonly PieceId Slab = new("shape", "slab", 0);

    private static void Lay(VoxelWorld world, WorldProvenance record, int minX, int maxX, int y, PieceId owner)
    {
        record.ClaimRect(minX, 0, maxX, 0, y, y, owner);
        for (var x = minX; x <= maxX; x++) world.SetBlock(x, y, 0, Blocks.Stone);
    }

    [Test]
    public async Task A_slab_on_the_ground_is_held_one_over_air_floats_and_one_past_the_edge_touches()
    {
        var (world, record) = (SpaceFixtures.World(), SpaceFixtures.Record());
        Lay(world, record, -2, 2, 10, Slab);
        await Assert.That(Distance.Unheld(world, record, _ => true)).IsEmpty();

        Lay(world, record, -2, 2, 14, Slab);
        Lay(world, record, 11, 12, 10, Slab);
        var unheld = Distance.Unheld(world, record, _ => true).OrderBy(piece => piece.Blocks[0].Y).ToList();

        await Assert.That(unheld.Select(piece => (piece.Blocks.Count, piece.Touches))).IsEquivalentTo([(2, true), (5, false)]);
        await Assert.That(Distance.Unheld(world, record, claim => claim?.Owner is null)).IsEmpty();
    }

    [Test]
    public async Task Only_the_columns_sharing_a_side_with_the_other_set_lie_beside_it()
    {
        var marker = new PieceId("marker", "red", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 2, 0, 10, 12, marker);

        var beside = Distance.Beside(record, marker, new HashSet<(int X, int Z)> { (3, 0), (1, 1), (4, 4) });

        await Assert.That(beside).IsEquivalentTo(new[] { (1, 0), (2, 0) });
    }
}
