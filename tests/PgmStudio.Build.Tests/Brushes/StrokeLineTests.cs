using PgmStudio.Build.Brushes;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Build.Tests.Brushes;

/// <summary>A rough edge varies round the width that was asked for, each side alone, and the same for the same seed.</summary>
public sealed class StrokeLineTests
{
    private static readonly double[][] StraightLine = [[0, 0], [40, 0]];
    private static readonly double[][] BentLine = [[0, 0], [20, 0], [30, 20], [50, 24]];

    private static IReadOnlyList<double[]> Band(IReadOnlyList<double[]> drawn, double radius, StrokeEdge edge, uint seed)
        => StrokeLine.Of(Centerline.Of(drawn), radius, edge, seed).Outline;

    // The band's width measured across the line at a given x — the distance between its two sides there.
    private static double WidthAcross(IReadOnlyList<double[]> ring, double x)
    {
        var atX = ring.Where(point => Math.Abs(point[0] - x) < 0.5).Select(point => point[1]).ToList();
        return atX.Count < 2 ? 0 : atX.Max() - atX.Min();
    }

    [Test]
    public async Task A_rough_edge_wanders_around_the_width_rather_than_away_from_it()
    {
        var solid = Band(StraightLine, radius: 5, StrokeEdge.Solid, seed: 0);
        var rough = Band(StraightLine, radius: 5, StrokeEdge.Rough, seed: 11);

        var widths = Enumerable.Range(2, 36).Select(x => WidthAcross(rough, x)).Where(w => w > 0).ToList();
        await Assert.That(widths.Distinct().Count()).IsGreaterThan(5);        // it actually varies
        await Assert.That(widths.Average()).IsEqualTo(10).Within(2.0);        // around the width asked for
        await Assert.That(rough.Count).IsEqualTo(solid.Count);                // same line, same point count
    }

    [Test]
    public async Task Each_side_of_a_rough_path_wanders_on_its_own()
    {
        // Both sides reading one noise row would make the band breathe in and out symmetrically, which reads
        // as a pulsing tube rather than an eroded verge.
        var ring = Band(StraightLine, radius: 5, StrokeEdge.Rough, seed: 3);
        var half = ring.Count / 2;
        var left = ring.Take(half).Select(point => Math.Abs(point[1])).ToList();
        var right = ring.Skip(half).Select(point => Math.Abs(point[1])).Reverse().ToList();

        var same = left.Zip(right).Count(pair => Math.Abs(pair.First - pair.Second) < 1e-9);
        await Assert.That(same).IsLessThan(left.Count / 2);
    }

    [Test]
    public async Task The_same_line_and_seed_always_give_the_same_band()
    {
        var first = Band(BentLine, radius: 4, StrokeEdge.Rough, seed: 42);
        var again = Band(BentLine, radius: 4, StrokeEdge.Rough, seed: 42);
        var other = Band(BentLine, radius: 4, StrokeEdge.Rough, seed: 43);

        await Assert.That(first.SelectMany(point => point)).IsEquivalentTo(again.SelectMany(point => point));
        await Assert.That(first.SelectMany(point => point)).IsNotEquivalentTo(other.SelectMany(point => point));
    }

    [Test]
    public async Task A_rough_line_holds_a_point_exactly_where_its_cells_are()
    {
        var line = StrokeLine.Of([[0, 0], [7, 3], [12, 9]], 1.5, StrokeEdge.Rough, seed: 4);
        var cells = line.Cells().ToHashSet();

        for (var x = -4; x < 16; x++)
            for (var z = -4; z < 14; z++)
                await Assert.That(line.Holds(x + 0.5, z + 0.5)).IsEqualTo(cells.Contains((x, z)));
    }
}
