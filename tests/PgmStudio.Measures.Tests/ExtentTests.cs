using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class ExtentTests
{
    private static readonly PieceId Chest = new("chest", "red", 0);

    [Test]
    public async Task A_thing_reaches_from_its_lowest_to_its_highest_block_and_nothing_owns_no_box()
    {
        var record = SpaceFixtures.Record();
        record.ClaimRect(2, 3, 4, 5, 10, 12, Chest);

        var box = Extent.Box(record, Chest);

        await Assert.That(box).IsNotNull();
        await Assert.That((box!.Value.MinX, box.Value.MinY, box.Value.MinZ, box.Value.LastX, box.Value.LastY, box.Value.LastZ))
            .IsEqualTo((2, 10, 3, 4, 12, 5));
        await Assert.That(Extent.Box(record, new PieceId("chest", "blue", 0))).IsNull();
    }

    [Test]
    public async Task A_column_is_void_with_no_block_at_the_floor_and_no_ground_from_it_up()
    {
        var world = new PgmStudio.Minecraft.Anvil.VoxelWorld();
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 0, 0, 20, 22);
        record.ClaimRect(1, 0, 1, 0, 20, 22, Chest);
        record.ClaimRect(2, 0, 2, 0, 2, 4);

        await Assert.That(Extent.Void(world, record, 0, 0)).IsFalse();
        await Assert.That(Extent.Void(world, record, 1, 0)).IsTrue();
        await Assert.That(Extent.Void(world, record, 3, 0)).IsTrue();
        await Assert.That(Extent.Void(world, record, 2, 0)).IsFalse();
        await Assert.That(Extent.Void(world, record, 2, 0, floor: 10)).IsTrue();
    }

    // Land spans x 0..40, z 0..40.
    private static bool OffLand(int x, int z) => x is < 0 or > 40 || z is < 0 or > 40;

    [Test]
    public async Task A_room_two_blocks_from_two_edges_has_those_two_faces_on_the_void()
    {
        var faces = Extent.Faces(new ColumnRect(36, 36, 39, 39), 3, OffLand);
        await Assert.That(faces.Where(face => face.Share >= 0.5).Select(face => face.Side)).IsEquivalentTo([Side.East, Side.South]);
        await Assert.That(faces.Select(face => face.Side)).IsEquivalentTo([Side.North, Side.East, Side.South, Side.West]);
    }

    [Test]
    public async Task A_room_in_the_middle_of_the_land_has_no_face_meeting_the_void()
    {
        await Assert.That(Extent.Faces(new ColumnRect(18, 18, 23, 23), 3, OffLand).All(face => face.Share == 0)).IsTrue();
    }
}
