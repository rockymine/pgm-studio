using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>The Gaussian blur keeps what a mirrored, normalised kernel must keep.</summary>
public sealed class GaussianTests
{
    private static double[] Field(int width, int depth, int seed)
    {
        var random = new Random(seed);
        return [.. Enumerable.Range(0, width * depth).Select(_ => random.NextDouble() * 30)];
    }

    [Test]
    [Arguments(1.0)]
    [Arguments(2.2)]
    public async Task A_constant_field_stays_constant(double sigma)
    {
        var blurred = Gaussian.Blur(Enumerable.Repeat(7.25, 6 * 4).ToArray(), 6, 4, sigma);
        foreach (var value in blurred) await Assert.That(value).IsEqualTo(7.25).Within(1e-12);
    }

    [Test]
    [Arguments(1.0, 17, 11)]
    [Arguments(2.2, 17, 11)]
    [Arguments(2.2, 3, 2)]
    public async Task The_field_keeps_its_sum(double sigma, int width, int depth)
    {
        var field = Field(width, depth, 5);
        await Assert.That(Gaussian.Blur(field, width, depth, sigma).Sum()).IsEqualTo(field.Sum()).Within(1e-9);
    }

    [Test]
    public async Task The_blur_never_leaves_the_fields_range()
    {
        var field = Field(13, 9, 8);
        var blurred = Gaussian.Blur(field, 13, 9, 1.0);
        await Assert.That(blurred.Min()).IsGreaterThanOrEqualTo(field.Min());
        await Assert.That(blurred.Max()).IsLessThanOrEqualTo(field.Max());
    }

    [Test]
    public async Task An_impulse_at_the_edge_spreads_as_scipy_spreads_it()
    {
        // scipy.ndimage.gaussian_filter of a 5 x 1 field holding 1 at its first cell, sigma 1.0.
        var blurred = Gaussian.Blur([1, 0, 0, 0, 0], 5, 1, 1.0);
        double[] expected = [0.6409149150126985, 0.2959625730773051, 0.05842298904073567, 0.004565692244646007, 0.00013383062461474175];
        for (var x = 0; x < 5; x++) await Assert.That(blurred[x]).IsEqualTo(expected[x]).Within(1e-12);
    }
}
