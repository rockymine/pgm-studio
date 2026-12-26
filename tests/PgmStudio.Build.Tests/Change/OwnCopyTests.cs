using PgmStudio.Build.Change;
using PgmStudio.Build.Reading;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Change;

/// <summary>Noise over an outline that the map's symmetry lands on itself is the same on every part of it.</summary>
public sealed class OwnCopyTests
{
    private const int Size = 60;

    private static readonly Dictionary<string, Shape> Shapes = new()
    {
        ["round"] = Shape.Ellipse(30, 30, 13, 13),
        ["oblong"] = Shape.Ellipse(30, 30, 20, 9),
        ["polygon"] = Shape.Polygon([[14, 20], [30, 24], [46, 20], [46, 40], [30, 36], [14, 40]]),
        ["line"] = Shape.Line([[10, 24], [30, 30], [50, 36]], 9),
    };

    public static IEnumerable<(ModifierOp Op, string Shape, FoldMode Mode, bool Fanned)> Cases() =>
        from op in new[] { ModifierOp.Butte, ModifierOp.Spire, ModifierOp.Noise, ModifierOp.Lumps, ModifierOp.Gullies, ModifierOp.Shatter }
        from entry in new[]
        {
            ("round", FoldMode.MirrorD1), ("round", FoldMode.Rot90), ("oblong", FoldMode.Rot180), ("oblong", FoldMode.Rot90),
            ("polygon", FoldMode.MirrorX), ("polygon", FoldMode.Rot180), ("line", FoldMode.Rot180),
        }
        from fanned in new[] { true, false }
        where entry.Item1 != "line" || op == ModifierOp.Noise
        where fanned || (entry.Item1, entry.Item2) != ("oblong", FoldMode.Rot90)
        select (op, entry.Item1, entry.Item2, fanned);

    [Test, MethodDataSource(nameof(Cases))]
    public async Task Every_part_of_an_outline_that_is_its_own_copy_is_the_same(ModifierOp op, string shape, FoldMode mode, bool fanned)
    {
        var fold = new Fold(mode, 30, 30);
        var drawn = MaskArea.Of(Shapes[shape], (x, z) => new Roughness(0.4, 5, 3).Moved(1, x, z, 7));
        var field = ReliefField.Flat(Size, Size, 50);
        field.Run(new ModifierSpec { Op = op, Seed = 3, Areas = fanned ? MaskArea.Fanned([drawn], fold) : [drawn.On(fold)] });

        var apart = Enumerable.Range(0, Size * Size).Count(at => Enumerable.Range(1, fold.Order - 1)
            .Any(k => fold.ImageCell(at % Size, at / Size, k) is var (x, z) && Math.Abs(field.At(x, z) - field.Heights[at]) > 1e-9));
        await Assert.That(apart).IsEqualTo(0);
        await Assert.That(field.Heights.Distinct().Count()).IsGreaterThan(20);
    }

    [Test]
    public async Task An_oblong_on_a_quarter_turned_map_is_its_own_copy_under_the_half_turn_alone()
    {
        var oblong = MaskArea.Of(Shapes["oblong"]).On(new Fold(FoldMode.Rot90, 30, 30));

        await Assert.That(oblong.DrawnPlaces(44, 32)).IsEquivalentTo([(44.0, 32.0), (16.0, 28.0)]);
        await Assert.That(oblong.ToDrawn(44, 32)).IsEqualTo((16.0, 28.0, Turn.HalfTurn));
    }

    [Test]
    public async Task An_outline_that_is_no_copy_of_itself_reads_every_place_as_it_is()
    {
        var aside = MaskArea.Of(Shape.Ellipse(20, 30, 8, 8)).On(new Fold(FoldMode.Rot180, 30, 30));

        await Assert.That(aside.ToDrawn(24, 33)).IsEqualTo((24.0, 33.0, Turn.None));
        await Assert.That(aside.DrawnPlaces(24, 33).Count).IsEqualTo(1);
    }
}
