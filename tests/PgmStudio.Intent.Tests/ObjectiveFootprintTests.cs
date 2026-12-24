using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Intent.Tests;

/// <summary>
/// A goal's orbit image, against the footprint it actually occupies.
///
/// <para>The image of a structure is the image of the ground it covers. Fanning the anchor on its own is
/// right only while the structure sits symmetrically around it, and <see cref="ObjectiveFootprint.Centred"/>
/// deliberately leans an even-sided one a block further along +X/+Z to match the stamper. An image that
/// reverses an axis has to reverse that lean; found on a hand-built board where a <c>cube-4</c> sat snug in
/// its cage on one half and a block into the wall on the other, on both axes at once.</para>
/// </summary>
public sealed class ObjectiveFootprintTests
{
    /// <summary>The mirror of a box, cell by cell — what the image's own footprint has to be.</summary>
    private static ColumnRect Mirrored(ColumnRect box, FoldMode mode, int k)
    {
        var a = new Fold(mode).ImageCell(box.MinX, box.MinZ, k);
        var b = new Fold(mode).ImageCell(box.LastX, box.LastZ, k);
        return new ColumnRect(Math.Min(a.X, b.X), Math.Min(a.Z, b.Z), Math.Max(a.X, b.X) + 1, Math.Max(a.Z, b.Z) + 1);
    }

    /// <summary>Every destroyable style, on and off the axis, under both order-2 modes: the image's stamped
    /// footprint is the mirror of the source's. The even sizes are what this is for — an odd one passes
    /// under either rule, since (n−1)/2 is symmetric whenever n is odd.</summary>
    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.MirrorX)]
    [Arguments(FoldMode.MirrorZ)]
    public async Task A_goals_image_covers_the_mirror_of_the_ground_it_covers(FoldMode mode)
    {
        foreach (var style in Enum.GetValues<DestroyableStyle>())
        {
            var (width, _, depth) = ObjectiveFootprint.Destroyable(style);
            foreach (var (ax, az) in new[] { (0, -43), (7, -21), (-4, 12), (0, 0), (13, 5) })
            {
                var source = ObjectiveFootprint.Centred(ax, az, width, depth);
                var anchor = new Pt(ax, 0, az).AnchorImage((width, depth), new Fold(mode), 1);
                var image = ObjectiveFootprint.Anchored(anchor, (width, depth));

                await Assert.That(image).IsEqualTo(Mirrored(source, mode, 1))
                    .Because($"{style} at ({ax},{az}) under {mode}");
            }
        }
    }

    /// <summary>The board this was found on, in its own numbers: a `cube-4` anchored at (0, −43) on a
    /// rot_180 board. The image spans x −3..0 and z 40..43, so its anchor is (−2, 41). Fanning the anchor
    /// alone answered (−1, 42) and stamped the emerald a block into the cage wall on both axes.</summary>
    [Test]
    public async Task The_cube_four_that_found_this_lands_on_its_own_reflection()
    {
        var (width, _, depth) = ObjectiveFootprint.Destroyable(DestroyableStyle.Cube4);
        await Assert.That(ObjectiveFootprint.Centred(0, -43, width, depth)).IsEqualTo(new ColumnRect(-1, -44, 3, -40));

        var image = new Pt(0, 0, -43).AnchorImage((width, depth), new Fold(FoldMode.Rot180), 1);
        await Assert.That(image).IsEqualTo(new Pt(-2, 0, 41));
        await Assert.That(ObjectiveFootprint.Centred(image.X, image.Z, width, depth))
                    .IsEqualTo(new ColumnRect(-3, 40, 1, 44));
    }

    /// <summary>An odd-sided goal is unmoved by the fix, which is why a corpus of them never showed it.</summary>
    [Test]
    public async Task An_odd_sided_goal_answers_as_it_always_did()
    {
        var (width, _, depth) = ObjectiveFootprint.Destroyable(DestroyableStyle.Cube3);
        await Assert.That(new Pt(0, 0, -43).AnchorImage((width, depth), new Fold(FoldMode.Rot180), 1))
                    .IsEqualTo(new Pt(-1, 0, 42));
    }

    /// <summary>The identity image is the anchor's own cell, whatever the size.</summary>
    [Test]
    public async Task The_zeroth_image_is_the_anchor_itself()
    {
        foreach (var n in new[] { 1, 3, 4, 5 })
            await Assert.That(new Pt(6.5, 0, -2.5).AnchorImage((n, n), new Fold(FoldMode.Rot180), 0))
                        .IsEqualTo(new Pt(6, 0, -3));
    }

    [Test]
    public async Task An_anchor_names_the_block_that_holds_it()
    {
        await Assert.That(ObjectiveFootprint.AnchorCell(new Pt(12.5, 0, -8.4))).IsEqualTo(new Column(12, -9));
        await Assert.That(ObjectiveFootprint.AnchorCell(new Pt(0.49, 0, 0.5))).IsEqualTo(new Column(0, 0));
    }

    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.MirrorX)]
    [Arguments(FoldMode.MirrorZ)]
    [Arguments(FoldMode.MirrorD1)]
    public async Task Anchors_on_block_centres_that_are_images_of_each_other_cover_images_of_each_other(FoldMode mode)
    {
        var (fold, stated) = (new Fold(mode), new Pt(-31.5, 0, 60.5));
        var footprint = ObjectiveFootprint.Core(5);

        await Assert.That(ObjectiveFootprint.Anchored(stated.Image(fold, 1), footprint)).IsEqualTo(fold.Image(ObjectiveFootprint.Anchored(stated, footprint), 1));
    }

    [Test]
    public async Task The_default_rooms_of_two_markers_that_are_images_of_each_other_are_images_too()
    {
        var fold = new Fold(FoldMode.Rot180);

        await Assert.That(RoomFrames.Default(57.5, -9.5)).IsEqualTo(fold.Image(RoomFrames.Default(-57.5, 9.5), 1));
    }
}
