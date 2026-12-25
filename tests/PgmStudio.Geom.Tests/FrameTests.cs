namespace PgmStudio.Geom.Tests;

/// <summary>A <see cref="Frame"/> carries columns, points and rectangles to the map alike, back again, and into another frame.</summary>
public sealed class FrameTests
{
    private static readonly Frame[] All =
        [.. Enum.GetValues<Turn>().SelectMany(turn => new[] { new Frame((0, 0), turn), new Frame((7, -4), turn) })];

    private static readonly ColumnRect Local = new(-2, 1, 3, 9);

    [Test]
    public async Task Its_origin_column_is_where_local_nothing_lands()
    {
        foreach (var frame in All) await Assert.That(frame.ToMap(new Column(0, 0))).IsEqualTo(frame.Origin);
    }

    [Test]
    public async Task A_column_a_point_and_a_rectangle_land_together()
    {
        foreach (var frame in All)
        {
            var rect = frame.ToMap(Local);
            await Assert.That(Columns.Of(rect))
                .IsEquivalentTo(Columns.Of(Local).Select(frame.ToMap)).Because(frame.ToString());

            var middle = frame.ToMap(new Column(3, 5));
            await Assert.That(frame.ToMap(3.5, 5.5)).IsEqualTo((middle.X + 0.5, middle.Z + 0.5)).Because(frame.ToString());
        }
    }

    [Test]
    public async Task To_local_undoes_to_map()
    {
        foreach (var frame in All)
        {
            await Assert.That(frame.ToLocal(frame.ToMap(new Column(3, 5)))).IsEqualTo(new Column(3, 5));
            await Assert.That(frame.ToLocal(frame.ToMap(Local))).IsEqualTo(Local);
            var (x, z) = frame.ToMap(1.25, -2.5);
            await Assert.That(frame.ToLocal(x, z)).IsEqualTo((1.25, -2.5));
            await Assert.That(frame.Then(frame.Inverse())).IsEqualTo(default(Frame));
        }
    }

    [Test]
    public async Task A_frame_in_a_frame_lands_where_the_two_land_in_turn()
    {
        foreach (var inner in All)
            foreach (var outer in All)
                foreach (var column in new Column[] { (0, 0), (1, 0), (0, 1), (3, 5) })
                    await Assert.That(inner.Then(outer).ToMap(column)).IsEqualTo(outer.ToMap(inner.ToMap(column)));
    }

    [Test]
    [Arguments(FoldMode.Rot90, 0.0, 0.0)]
    [Arguments(FoldMode.Rot90, 0.5, 0.5)]
    [Arguments(FoldMode.Rot180, 0.0, 0.5)]
    [Arguments(FoldMode.MirrorX, 0.5, 0.0)]
    [Arguments(FoldMode.MirrorD1, 0.0, 0.0)]
    [Arguments(FoldMode.MirrorD2, 3.5, -2.5)]
    public async Task A_symmetry_image_of_a_frame_lands_each_column_on_its_own_image(FoldMode mode, double centreX, double centreZ)
    {
        var fold = new Fold(mode, centreX, centreZ);
        foreach (var frame in All)
            foreach (var (image, turned) in fold.Images(frame).Index())
            {
                var on = frame.ToMap(new Column(3, 5));
                await Assert.That(turned.ToMap(new Column(3, 5))).IsEqualTo((Column)fold.ImageCell(on.X, on.Z, image));
            }
    }

    [Test]
    public async Task The_frame_of_a_side_starts_on_the_first_row_outside_it_and_runs_out_from_its_low_end()
    {
        var rect = new ColumnRect(3, 5, 10, 9);
        foreach (var side in Sides.All)
        {
            var frame = Frame.OfSide(rect, side);
            var length = rect.Along(side).Length;
            await Assert.That(frame.ToMap(new ColumnRect(0, 0, length, 2))).IsEqualTo(rect.Strip(side, 2));
            await Assert.That(frame.ToMap(new ColumnRect(0, -2, length, 0))).IsEqualTo(rect.Strip(side, -2));
            await Assert.That(frame.Turn.Direction(0, 1)).IsEqualTo(side.Outward());
            var (first, last) = (frame.ToMap(new Column(0, -1)), frame.ToMap(new Column(length - 1, -1)));
            await Assert.That((last.X + last.Z) - (first.X + first.Z)).IsEqualTo(length - 1);
        }
    }
}
