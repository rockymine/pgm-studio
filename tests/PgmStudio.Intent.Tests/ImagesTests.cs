using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Intent.Tests;

/// <summary>Each value the intent copies onto an image lands where the ground under it lands.</summary>
public class ImagesTests
{
    private static readonly Fold Turned = new(FoldMode.Rot90, 0, 0);

    [Test]
    public async Task A_named_block_turns_as_the_block_and_a_position_as_the_point()
    {
        var at = new Pt(3, 7, 5);

        await Assert.That(at.Image(new Fold(FoldMode.Rot180), 1)).IsEqualTo(new Pt(-3, 7, -5));
        await Assert.That(at.BlockImage(new Fold(FoldMode.Rot180), 1)).IsEqualTo(new Pt(-4, 7, -6));
    }

    [Test]
    public async Task A_step_turns_without_the_centre()
        => await Assert.That(new Vec3(2, 0, 0).Turned(new Fold(FoldMode.Rot180, 50, 50), 1)).IsEqualTo(new Vec3(-2, 0, 0));

    [Test]
    [Arguments(0, 0)]
    [Arguments(1, 90)]
    [Arguments(2, 180)]
    [Arguments(3, 270)]
    public async Task A_facing_turns_with_the_images(int image, double yaw)
        => await Assert.That(Turned.YawImage(0, image)).IsEqualTo(yaw);

    [Test]
    public async Task A_house_and_its_ring_land_on_one_another()
    {
        var walls = new Rectangle(4, 6, 10, 9);
        var house = RoomHouse.Over(walls).Image(Turned, 1);

        await Assert.That(house.Bounds).IsEqualTo(walls.Image(Turned, 1));
        await Assert.That((house.Bounds!.Value.Width, house.Bounds!.Value.Depth)).IsEqualTo((3.0, 6.0));
    }

    [Test]
    public async Task A_size_swaps_its_sides_only_where_the_image_lies_across()
    {
        var size = new BlockSize(5, 2, 3);

        await Assert.That(size.Image(Turned, 1)).IsEqualTo(new BlockSize(3, 2, 5));
        await Assert.That(size.Image(Turned, 2)).IsEqualTo(size);
    }
}
