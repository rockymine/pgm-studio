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
    public async Task Every_image_takes_its_height_from_the_same_column(ModifierOp op, FoldMode mode)
    {
        var fold = new Fold(mode, 30, 30);
        var field = new ReliefField(Size, Size, (x, z) =>
        {
            var (atX, atZ) = fold.Canonical(x, z);
            return 50 + (7 * atX + 13 * atZ) % 17;
        });
        var shape = op == ModifierOp.Spire ? Shape.Ellipse(14, 12, 5, 5) : Shape.Line([[8, 10], [16, 14], [22, 14]], 5);
        field.Run(new ModifierSpec { Op = op, Areas = MaskArea.Fanned([MaskArea.Of(shape)], fold) });

        var apart = Enumerable.Range(0, Size * Size).Count(at => Enumerable.Range(1, fold.Order - 1)
            .Any(k => fold.ImageCell(at % Size, at / Size, k) is var (x, z) && Math.Abs(field.At(x, z) - field.Heights[at]) > 1e-6));
        await Assert.That(apart).IsEqualTo(0);
        await Assert.That(field.Heights.SequenceEqual(field.Original)).IsFalse();
    }
}
