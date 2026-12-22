using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>
/// The band a drawn line stands for. What is asserted here is what an author can see: that the band is the
/// width they asked for, that it stays that width through a turn, and that
/// a tapered one narrows toward its ends.
/// </summary>
public sealed class StrokeOutlineTests
{
    private static readonly double[][] StraightLine = [[0, 0], [40, 0]];
    private static readonly double[][] BentLine = [[0, 0], [20, 0], [30, 20], [50, 24]];

    private static List<double[]> Band(IReadOnlyList<double[]> drawn, double radius, LineWidths? widths = null)
        => StrokeOutline.Ring(Centerline.Of(drawn), radius, widths);

    // The band's width measured across the line at a given x — the distance between its two sides there.
    private static double WidthAcross(IReadOnlyList<double[]> ring, double x)
    {
        var atX = ring.Where(point => Math.Abs(point[0] - x) < 0.5).Select(point => point[1]).ToList();
        return atX.Count < 2 ? 0 : atX.Max() - atX.Min();
    }

    [Test]
    public async Task A_straight_line_becomes_a_band_of_the_width_that_was_asked_for()
    {
        var ring = Band(StraightLine, radius: 4);

        await Assert.That(ring).IsNotEmpty();
        await Assert.That(ring.Min(point => point[1])).IsEqualTo(-4).Within(1e-9);
        await Assert.That(ring.Max(point => point[1])).IsEqualTo(4).Within(1e-9);
        // And no further than the line goes: the ends are cut square rather than capped round.
        await Assert.That(ring.Min(point => point[0])).IsEqualTo(0).Within(1e-9);
        await Assert.That(ring.Max(point => point[0])).IsEqualTo(40).Within(1e-9);
    }

    [Test]
    public async Task A_bend_does_not_pinch_the_band()
    {
        // Offsetting each side by the same amount along its own segment normal narrows a corner to
        // width·cos(θ/2); averaging the two normals at the joint is what keeps a turn walkable.
        var ring = Band(BentLine, radius: 5);
        var centerline = Centerline.Of(BentLine);

        foreach (var point in centerline)
        {
            var nearest = ring.Min(edge => Math.Sqrt(
                (edge[0] - point[0]) * (edge[0] - point[0]) + (edge[1] - point[1]) * (edge[1] - point[1])));
            await Assert.That(nearest).IsGreaterThan(4.0);   // never closer than four fifths of the half-width
        }
    }

    [Test]
    public async Task A_tapered_path_is_widest_in_the_middle_and_thinnest_at_its_ends()
    {
        var ring = Band(StraightLine, radius: 6, LineWidths.Tapered);

        await Assert.That(WidthAcross(ring, 20)).IsGreaterThan(WidthAcross(ring, 2));
        await Assert.That(WidthAcross(ring, 20)).IsGreaterThan(WidthAcross(ring, 38));
        await Assert.That(WidthAcross(ring, 20)).IsEqualTo(12).Within(0.2);   // full width at the middle
    }

    [Test]
    public async Task A_line_with_nowhere_to_go_is_no_band()
    {
        await Assert.That(Band([[5, 5]], radius: 3)).IsEmpty();
        await Assert.That(Band(StraightLine, radius: 0)).IsEmpty();
    }

    [Test]
    public async Task Two_drawn_points_are_densified_along_the_line_they_drew()
    {
        // There is no curve to sample through two points, but a width that varies along the stroke needs
        // somewhere to vary: left at two, a taper reads only its two ends and comes out uniformly thin.
        var centerline = Centerline.Of(StraightLine);

        await Assert.That(centerline.Count).IsEqualTo(Centerline.SmoothSamples + 1);
        await Assert.That(centerline[0]).IsEquivalentTo(StraightLine[0]);      // and the ends do not move
        await Assert.That(centerline[^1]).IsEquivalentTo(StraightLine[1]);
        await Assert.That(centerline.All(point => point[1] == 0)).IsTrue();
    }
}
