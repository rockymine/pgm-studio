
namespace PgmStudio.Geom.Tests;

/// <summary>The one fold: which member stands for an orbit, and the turn that carries a thing onto each image.</summary>
public sealed class FoldTests
{
    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.Rot90)]
    [Arguments(FoldMode.MirrorX)]
    [Arguments(FoldMode.MirrorD2)]
    public async Task Every_image_of_a_point_answers_the_same_canonical_member(FoldMode mode)
    {
        var fold = new Fold(mode, 0.5, 0.5);
        var canonical = fold.Canonical(7.3, -2.6);
        for (var k = 1; k < fold.Order; k++)
        {
            var (x, z) = fold.Point(7.3, -2.6, k);
            await Assert.That(fold.Canonical(x, z)).IsEqualTo(canonical);
        }
    }

    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.Rot90)]
    [Arguments(FoldMode.MirrorZ)]
    [Arguments(FoldMode.MirrorD1)]
    public async Task A_cell_and_its_middle_choose_the_same_member(FoldMode mode)
    {
        var fold = new Fold(mode);
        for (var z = -6; z <= 6; z++)
        for (var x = -6; x <= 6; x++)
        {
            var cell = fold.Canonical(x, z);
            var (middleX, middleZ) = fold.Canonical(x + 0.5, z + 0.5);
            await Assert.That(((int)Math.Floor(middleX), (int)Math.Floor(middleZ))).IsEqualTo(cell);
            for (var k = 1; k < fold.Order; k++)
            {
                var (imageX, imageZ) = fold.ImageCell(x, z, k);
                await Assert.That(fold.Canonical(imageX, imageZ)).IsEqualTo(cell);
            }
        }
    }

    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.Rot90)]
    [Arguments(FoldMode.MirrorX)]
    [Arguments(FoldMode.MirrorZ)]
    [Arguments(FoldMode.MirrorD1)]
    [Arguments(FoldMode.MirrorD2)]
    public async Task An_image_turn_carries_an_offset_where_the_image_carries_the_point(FoldMode mode)
    {
        var fold = new Fold(mode, 12.5, -3);
        for (var k = 0; k < fold.Order; k++)
        {
            var (anchorX, anchorZ) = fold.Point(4, 7, k);
            var (tipX, tipZ) = fold.Point(4 + 2, 7 - 1, k);
            await Assert.That(fold.ImageTurn(k).Linear(2, -1)).IsEqualTo((tipX - anchorX, tipZ - anchorZ)).Because($"{mode} {k}");
            await Assert.That(fold.ImageTurn(k).Reflects()).IsEqualTo(fold.Reflects(k));
        }
    }

    [Test]
    [Arguments(FoldMode.None, 0.5, 0, true)]
    [Arguments(FoldMode.Rot180, 0, 0.5, true)]
    [Arguments(FoldMode.MirrorX, 0.5, 0, true)]
    [Arguments(FoldMode.MirrorZ, 0, 0.5, true)]
    [Arguments(FoldMode.Rot180, 0.25, 0, false)]
    [Arguments(FoldMode.Rot90, 0, 0, true)]
    [Arguments(FoldMode.Rot90, 0.5, 0.5, true)]
    [Arguments(FoldMode.Rot90, 0, 0.5, false)]
    [Arguments(FoldMode.Rot90, 0.5, 0, false)]
    [Arguments(FoldMode.MirrorD1, 3, -2, true)]
    [Arguments(FoldMode.MirrorD1, 0, 0.5, false)]
    [Arguments(FoldMode.MirrorD2, 0.5, 0.5, true)]
    [Arguments(FoldMode.MirrorD2, 0.5, 0, false)]
    public async Task A_centre_keeps_blocks_where_every_image_of_a_block_is_one(FoldMode mode, double centreX, double centreZ, bool keeps) =>
        await Assert.That(new Fold(mode, centreX, centreZ).KeepsBlocks).IsEqualTo(keeps);

    [Test]
    [Arguments(0, 0, true)]
    [Arguments(0.5, 0, true)]
    [Arguments(1, 0, false)]
    [Arguments(0, 6, false)]
    public async Task A_point_is_held_near_where_every_image_is_within_reach(double x, double z, bool held)
        => await Assert.That(new Fold(FoldMode.Rot180).HoldsNear(x, z, reach: 1)).IsEqualTo(held);

    [Test]
    public async Task Two_points_are_one_place_under_a_hundredth_of_a_block_on_each_axis()
    {
        await Assert.That(Fold.SamePlace((1, 2), (1.009, 1.991))).IsTrue();
        await Assert.That(Fold.SamePlace((1, 2), (1.011, 2))).IsFalse();
        await Assert.That(Fold.SamePlace((1, 2), (1, 2.011))).IsFalse();
    }

    [Test]
    [Arguments(FoldMode.None)]
    [Arguments(FoldMode.MirrorX)]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.Rot90)]
    public async Task The_frame_of_an_image_carries_a_rectangle_where_the_image_does(FoldMode mode)
    {
        var fold = new Fold(mode);
        var rect = ColumnRect.FromSize(3, 5, 7, 4);

        await Assert.That(fold.Frames.Select(frame => frame.ToMap(rect)))
            .IsEquivalentTo(Enumerable.Range(0, fold.Order).Select(k => fold.Image(rect, k)));
    }

    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.Rot90)]
    [Arguments(FoldMode.MirrorX)]
    [Arguments(FoldMode.MirrorZ)]
    [Arguments(FoldMode.MirrorD1)]
    [Arguments(FoldMode.MirrorD2)]
    public async Task A_rectangle_is_carried_onto_its_image_and_onto_no_rectangle_beside_it(FoldMode mode)
    {
        var fold = new Fold(mode, 0, 0);
        var drawn = ColumnRect.FromSize(3, 11, 4, 5);
        foreach (var k in Enumerable.Range(0, fold.Order))
        {
            var image = ColumnRect.Around(drawn.Cells().Select(column => fold.ImageCell(column.X, column.Z, k)));
            await Assert.That(fold.Carries(drawn, image, k)).IsTrue();
            await Assert.That(fold.Carries(drawn, image.Shifted(1, 0), k)).IsFalse();
            await Assert.That(fold.Carries(drawn, image.Shifted(0, 1), k)).IsFalse();
        }
    }

    [Test]
    public async Task A_fold_is_written_under_the_stored_names()
    {
        var web = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        var json = System.Text.Json.JsonSerializer.Serialize(new Fold(FoldMode.Rot180, 3, 4), web);

        await Assert.That(json).Contains("\"centerX\":3,\"centerZ\":4");
    }
}
