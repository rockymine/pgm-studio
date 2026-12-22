using PgmStudio.Geom;

namespace PgmStudio.Build.Brushes;

/// <summary>One place a brush is stamped along a line.</summary>
/// <param name="Index">Which stamp it is, from 0.</param>
/// <param name="Along">How far along the line it stands, in blocks.</param>
/// <param name="X">Its place on x.</param>
/// <param name="Z">Its place on z.</param>
/// <param name="Height">The height the line states there.</param>
public readonly record struct BrushStamp(int Index, double Along, double X, double Z, double Height);

/// <summary>A brush stamped again and again along a line with heights.</summary>
public static class BrushedLine
{
    /// <summary>The places <paramref name="spacing"/> blocks apart along a line of <paramref name="length"/> blocks.</summary>
    /// <param name="path">The line the places stand on, end to end.</param>
    /// <param name="heights">The line whose heights are read at the same distance.</param>
    /// <param name="length">How many blocks are stamped along.</param>
    /// <param name="spacing">Blocks between two stamps.</param>
    public static IEnumerable<BrushStamp> Stamps(Shape path, Shape heights, double length, double spacing)
    {
        var index = 0;
        for (var along = 0.0; along <= length; along += spacing, index++)
        {
            var (x, z) = path.PointAlong(along / Math.Max(length, 1e-9) * path.Arcs[^1]);
            yield return new BrushStamp(index, along, x, z, heights.HeightAlong(along)!.Value);
        }
    }
}
