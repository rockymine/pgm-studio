using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>
/// The point half of the symmetry transform: what an orbit image is, as opposed to where a cell lands
/// (<see cref="SymmetryCellTests"/>).
/// </summary>
public sealed class SymmetryTests
{
    [Test]
    [Arguments(FoldMode.MirrorX)] [Arguments(FoldMode.MirrorZ)] [Arguments(FoldMode.MirrorD1)] [Arguments(FoldMode.MirrorD2)]
    [Arguments(FoldMode.Rot180)] [Arguments(FoldMode.Rot90)] [Arguments(FoldMode.None)]
    public async Task An_image_reflects_exactly_where_the_transform_turns_a_hand_over(FoldMode mode)
    {
        // A left-handed pair of steps stays left-handed under a rotation and turns right-handed under a
        // reflection: the sign of the cross product of the two images is what says which happened.
        for (var k = 0; k < mode.Order(); k++)
        {
            (double X, double Z) Image(double x, double z) => new Fold(mode).Point(x, z, k);
            var (ax, az) = Image(1, 0);
            var (bx, bz) = Image(0, 1);
            var turnedOver = ax * bz - az * bx < 0;
            await Assert.That(new Fold(mode).Reflects(k)).IsEqualTo(turnedOver);
        }
    }

    /// <summary>Image 0 is the point itself under every mode, a mirror and the half-turn included.</summary>
    [Test]
    [Arguments(FoldMode.MirrorX)] [Arguments(FoldMode.MirrorD1)] [Arguments(FoldMode.Rot180)] [Arguments(FoldMode.Rot90)] [Arguments(FoldMode.None)]
    public async Task Image_zero_is_the_point_itself(FoldMode mode)
    {
        await Assert.That(new Fold(mode, 0.5, 0.5).Point(7.3, -2.6, 0)).IsEqualTo((7.3, -2.6));
        await Assert.That(new Fold(mode, 0.5, 0.5).ImageCell(7, -3, 0)).IsEqualTo((7, -3));
    }

    /// <summary>A caller holding one concrete axis gets the same image as one holding the mode and the image
    /// index that axis stands for — the point, the cell and the rectangle alike.</summary>
    [Test]
    [Arguments(FoldMode.MirrorX)] [Arguments(FoldMode.MirrorZ)] [Arguments(FoldMode.MirrorD1)] [Arguments(FoldMode.MirrorD2)]
    [Arguments(FoldMode.Rot180)] [Arguments(FoldMode.Rot90)]
    public async Task An_axis_answers_what_its_mode_and_image_answer(FoldMode mode)
    {
        var axes = mode.Turns();
        for (var k = 1; k < mode.Order(); k++)
        {
            var axis = axes[k - 1];
            await Assert.That(axis.About(7.3, -2.6, 0.5, 1)).IsEqualTo(new Fold(mode, 0.5, 1).Point(7.3, -2.6, k));
            await Assert.That(axis.CellAbout(7, -3, 0.5, 1)).IsEqualTo(new Fold(mode, 0.5, 1).ImageCell(7, -3, k));
            await Assert.That(axis.RectAbout(new Rectangle(2, -4, 9, 3), 0.5, 1)).IsEqualTo(new Fold(mode, 0.5, 1).Image(new Rectangle(2, -4, 9, 3), k));
        }
    }


    /// <summary>A rectangle centred on the board's centre is its own image, and the vertex each lands on is
    /// named; the same rectangle off to one side is another shape's image, not its own.</summary>
    [Test]
    public async Task A_ring_about_the_centre_is_its_own_image_and_one_off_it_is_not()
    {
        double[][] centred = [[-10, -6], [10, -6], [10, 6], [-10, 6]];
        double[][] aside = [[20, -6], [40, -6], [40, 6], [20, 6]];

        await Assert.That(new Fold(FoldMode.Rot180).SelfImage(centred)![0]).IsEquivalentTo(new[] { 2, 3, 0, 1 });
        await Assert.That(new Fold(FoldMode.MirrorX).SelfImage(centred)![0]).IsEquivalentTo(new[] { 1, 0, 3, 2 });
        await Assert.That(new Fold(FoldMode.Rot180).SelfImage(aside)).IsNull();
        await Assert.That(new Fold(FoldMode.None).SelfImage(centred)).IsNull();
    }

    /// <summary>A turn keeps a ring's direction, so an edge lands on the edge leaving its first vertex's image;
    /// a reflection reverses it, so the edge lands on the one leaving its second vertex's image.</summary>
    [Test]
    public async Task An_edge_lands_on_the_edge_between_the_images_of_its_two_ends()
    {
        double[][] centred = [[-10, -6], [10, -6], [10, 6], [-10, 6]];

        await Assert.That(Fold.ImageEdge(new Fold(FoldMode.Rot180).SelfImage(centred)![0], 0)).IsEqualTo(2);
        await Assert.That(Fold.ImageEdge(new Fold(FoldMode.MirrorX).SelfImage(centred)![0], 0)).IsEqualTo(0);
        await Assert.That(Fold.ImageEdge(new Fold(FoldMode.MirrorX).SelfImage(centred)![0], 1)).IsEqualTo(3);
    }

    /// <summary>A path crossing a mirror, or through the centre of a half turn, is its own image run backwards; a
    /// path along the mirror is its own image run the same way, and one off to the side is another path's.</summary>
    [Test]
    public async Task A_path_through_the_middle_is_its_own_image_run_backwards()
    {
        double[][] across = [[-10, 2], [0, 0], [10, -2]];
        double[][] along = [[0, -10], [0, 10]];
        double[][] aside = [[5, -10], [5, 10]];

        await Assert.That(new Fold(FoldMode.Rot180).RunsBack(across)).IsTrue();
        await Assert.That(new Fold(FoldMode.MirrorX).RunsBack([[-10, 0], [10, 0]])).IsTrue();
        await Assert.That(new Fold(FoldMode.MirrorX).RunsBack(along)).IsFalse();
        await Assert.That(new Fold(FoldMode.Rot180).RunsBack(aside)).IsFalse();
        await Assert.That(new Fold(FoldMode.Rot90).RunsBack(across)).IsTrue();
    }

    [Test]
    public async Task A_quarter_turn_of_a_column_rectangle_swaps_its_sides_and_keeps_its_columns()
    {
        var turned = new Fold(FoldMode.Rot90).Image(new ColumnRect(0, 0, 4, 2), 1);
        await Assert.That((turned.Width, turned.Depth)).IsEqualTo((2, 4));
        var halfTurn = new Fold(FoldMode.Rot180).Image(new ColumnRect(0, 0, 4, 2), 1);
        await Assert.That(halfTurn).IsEqualTo(new ColumnRect(-4, -2, 0, 0));
    }

    [Test]
    public async Task A_volume_turns_its_footprint_and_keeps_its_heights()
    {
        var box = new BlockCuboid(1, 10, 1, 3, 14, 2);
        var image = new Fold(FoldMode.Rot180).Image(box, 1);
        await Assert.That(image).IsEqualTo(new BlockCuboid(-3, 10, -2, -1, 14, -1));
        await Assert.That(new Fold(FoldMode.Rot180).Image(new Rectangle(1, 1, 3, 2), 1).Rounded())
            .IsEqualTo(new Rectangle(-3, -2, -1, -1));
    }
}
