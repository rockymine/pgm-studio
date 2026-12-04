namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// A Gaussian blur of a dense field, row-major with x along a row (the <see cref="DistanceTransform"/>
/// layout): one pass along x and one along z with the normalised kernel <c>exp(-d² / 2σ²)</c>, cut at
/// <c>round(4σ)</c> cells. Past the edge the field is mirrored about the edge's outer face
/// (<c>c b a | a b c</c>), which keeps a constant field constant and the field's sum unchanged.
/// </summary>
public static class Gaussian
{
    private const double Truncate = 4.0;

    /// <summary>The field blurred with standard deviation <paramref name="sigma"/>, in cells.</summary>
    public static double[] Blur(double[] field, int width, int depth, double sigma)
    {
        var kernel = Kernel(sigma);
        var alongX = new double[field.Length];
        for (var z = 0; z < depth; z++)
            Pass(field, alongX, kernel, start: z * width, stride: 1, length: width);
        var blurred = new double[field.Length];
        for (var x = 0; x < width; x++)
            Pass(alongX, blurred, kernel, start: x, stride: width, length: depth);
        return blurred;
    }

    /// <summary>The normalised weights from <c>-radius</c> to <c>radius</c>.</summary>
    private static double[] Kernel(double sigma)
    {
        var radius = (int)(Truncate * sigma + 0.5);
        var weights = new double[2 * radius + 1];
        var sum = 0.0;
        for (var offset = -radius; offset <= radius; offset++)
        {
            weights[offset + radius] = Math.Exp(-0.5 * offset * offset / (sigma * sigma));
            sum += weights[offset + radius];
        }
        for (var i = 0; i < weights.Length; i++) weights[i] /= sum;
        return weights;
    }

    private static void Pass(double[] from, double[] to, double[] kernel, int start, int stride, int length)
    {
        var radius = kernel.Length / 2;
        for (var at = 0; at < length; at++)
        {
            var total = 0.0;
            for (var offset = -radius; offset <= radius; offset++)
                total += kernel[offset + radius] * from[start + Mirrored(at + offset, length) * stride];
            to[start + at * stride] = total;
        }
    }

    /// <summary>The index inside <c>[0, length)</c> a position past either end reads, mirrored about the
    /// ends' outer faces and repeating with period <c>2·length</c>.</summary>
    private static int Mirrored(int position, int length)
    {
        var period = 2 * length;
        var folded = ((position % period) + period) % period;
        return folded < length ? folded : period - 1 - folded;
    }
}
