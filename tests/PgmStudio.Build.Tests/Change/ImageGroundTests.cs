using PgmStudio.Build.Change;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Change;

/// <summary>A modifier that asks the ground at a point on a block's edge asks the same column on every image.</summary>
public sealed class ImageGroundTests
{
    private const int Size = 60;

    public static IEnumerable<(ModifierOp Op, FoldMode Mode)> Cases() =>
        from op in new[] { ModifierOp.Spire, ModifierOp.Profile, ModifierOp.Ridge, ModifierOp.Road, ModifierOp.River, ModifierOp.Scarp, ModifierOp.Canyon }
        from mode in new[] { FoldMode.MirrorX, FoldMode.MirrorZ, FoldMode.Rot180, FoldMode.Rot90, FoldMode.MirrorD1 }
        select (op, mode);

    [Test, MethodDataSource(nameof(Cases))]
    public async Task Every_image_takes_its_height_from_the_same_column(ModifierOp op, FoldMode mode) =>
        await Assert.That(Apart(op, mode, op == ModifierOp.Spire ? Shape.Ellipse(14, 12, 5, 5) : Shape.Line([[8, 10], [16, 14], [22, 14]], 5))).IsEqualTo(0);

    [Test]
    [Arguments(FoldMode.MirrorX), Arguments(FoldMode.MirrorZ), Arguments(FoldMode.Rot180), Arguments(FoldMode.MirrorD1)]
    public async Task A_line_of_whole_blocks_is_sampled_as_often_on_every_image(FoldMode mode)
    {
        for (var shift = 0.001; shift < 1; shift += 0.009)
            await Assert.That(Apart(ModifierOp.Profile, mode, Shape.Line([[8 + shift, 10.5], [20 + shift, 10.5]], 4))).IsEqualTo(0);
    }

    private static int Apart(ModifierOp op, FoldMode mode, Shape shape)
    {
        var fold = new Fold(mode, 30, 30);
        var field = new ReliefField(Size, Size, (x, z) =>
        {
            var (atX, atZ) = fold.Canonical(x, z);
            return 50 + (7 * atX + 13 * atZ) % 17;
        });
        field.Run(new ModifierSpec { Op = op, Areas = MaskArea.Fanned([MaskArea.Of(shape)], fold) });
        return field.Heights.SequenceEqual(field.Original) ? -1 : Enumerable.Range(0, Size * Size).Count(at => Enumerable.Range(1, fold.Order - 1)
            .Any(k => fold.ImageCell(at % Size, at / Size, k) is var (x, z) && Math.Abs(field.At(x, z) - field.Heights[at]) > 1e-6));
    }
}
