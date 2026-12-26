using PgmStudio.Build.Change;
using PgmStudio.Build.Reading;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Change;

/// <summary>A landform word and the landform written out by hand raise the same ground.</summary>
public sealed class LandformStatementTests
{
    private const double Apron = 0.35;

    private static ReliefField Ground(double course) =>
        new(70, 60, (x, z) => course + Math.Round(2 * Math.Sin(x / 7.0) * Math.Cos(z / 9.0)));

    private static void Lay(ReliefField field, MaskArea area, Landform land, int seed = 1) =>
        Modifiers.Lay(land, area, field.Heights, field.Xs, field.Zs, seed);

    private static double Apart(ReliefField one, ReliefField other) =>
        one.Heights.Zip(other.Heights, (mine, theirs) => Math.Abs(mine - theirs)).Max();

    private static (ReliefField Words, ReliefField Written) Range(double apron)
    {
        var (words, written) = (Ground(6), Ground(6));

        var foot = MaskArea.Of(Shape.Ellipse(35, 18, 40, 26, 4));
        words.Run(new ModifierSpec { Op = ModifierOp.Mound, Areas = [foot], Rise = 6, Power = 1 });
        Lay(written, foot, new Landform
        {
            From = LandFrom.Each, Height = 6,
            Section = [new(-40, 1, SectionCurve.Power, 1), new(0, 0)],
        });

        (double X, double Z, double Across, double Deep, double Turned, double Top, int Seed)[] buttes =
        [
            (10, 16, 9, 7, 15, 24, 3), (25, 12, 8, 8, -20, 31, 8), (38, 17, 9, 7, 30, 22, 13),
            (50, 11, 10, 7, -10, 28, 18), (63, 17, 7, 6, 10, 20, 23),
        ];
        foreach (var butte in buttes)
        {
            var area = MaskArea.Of(Shape.Ellipse(butte.X, butte.Z, butte.Across, butte.Deep, butte.Turned),
                (x, z) => new Roughness(0.3, 8, 3).Moved(1, x, z, butte.Seed));
            words.Run(new ModifierSpec
            {
                Op = ModifierOp.Butte, Areas = [area], Top = butte.Top, Cliff = 4, Talus = 8,
                Apron = Apron,
            });
            Lay(written, area, new Landform
            {
                From = LandFrom.At, Height = butte.Top, Mode = ModifierMode.Lift,
                Section = [new(0, 1), new(4, apron), new(12, 0)],
            });
        }
        return (words, written);
    }

    [Test]
    public async Task A_range_of_buttes_written_as_sections_is_the_same_ground()
    {
        var (words, written) = Range(Apron);

        await Assert.That(Apart(words, written)).IsLessThan(1e-9);
        await Assert.That(words.Heights.Max()).IsGreaterThan(25);
    }

    [Test]
    public async Task A_range_of_rough_buttes_keeps_the_blocks_it_was_approved_with()
    {
        var (words, _) = Range(Apron);
        var row = string.Join(" ", Enumerable.Range(0, 70).Select(x => (int)Math.Round(words.At(x, 14))));

        await Assert.That(row).IsEqualTo(
            "24 24 24 24 24 24 25 25 25 25 25 26 26 26 27 28 29 30 31 31 31 31 31 31 31 31 31 31 31 31 31 31 31 28 24 23 24 24 24 25 26 27 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28 24 20 20 20 20 20 20 20 20 20 17");
    }

    [Test]
    public async Task One_number_of_a_section_turned_changes_the_ground()
    {
        var (words, written) = Range(0.4);

        await Assert.That(Apart(words, written)).IsGreaterThan(0.5);
    }

    [Test]
    public async Task A_worn_rim_and_a_deep_cut_written_as_sections_are_the_same_ground()
    {
        var (words, written) = (Ground(30), Ground(30));
        double[][] way = [[14, -4], [20, 12], [34, 20], [36, 34], [50, 42], [54, 64]];

        foreach (var (half, depth, bed, wall) in new[] { (15.0, 3.0, 0.6, 1.2), (11.5, 18.0, 0.4, 2.2) })
        {
            var area = MaskArea.Of(Shape.Line(way, half));
            words.Run(new ModifierSpec { Op = ModifierOp.Canyon, Areas = [area], Depth = depth, Bed = bed, Wall = wall });
            Lay(written, area.Smoothed(1), new Landform
            {
                From = LandFrom.Along, Height = -depth, Mode = ModifierMode.Cut, Reach = half,
                Section = [new(bed * half, 1, SectionCurve.Power, wall), new(half, 0)],
            });
        }

        await Assert.That(Apart(words, written)).IsLessThan(1e-9);
        await Assert.That(written.Heights.Min()).IsLessThan(15);
    }
}
