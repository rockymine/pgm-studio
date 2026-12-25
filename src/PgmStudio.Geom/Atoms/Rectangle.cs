namespace PgmStudio.Geom;

/// <summary>A footprint with the fractional bounds a PGM rectangle states, its max one past the last block.</summary>
/// <param name="MinX">Lower bound on the x axis.</param>
/// <param name="MinZ">Lower bound on the z axis.</param>
/// <param name="MaxX">Upper bound on the x axis.</param>
/// <param name="MaxZ">Upper bound on the z axis.</param>
public readonly record struct Rectangle(double MinX, double MinZ, double MaxX, double MaxZ)
{
    /// <summary>How far it reaches along x.</summary>
    public double Width => MaxX - MinX;

    /// <summary>How far it reaches along z.</summary>
    public double Depth => MaxZ - MinZ;

    /// <summary>Whether it holds no area.</summary>
    public bool IsEmpty => Width <= 0 || Depth <= 0;

    /// <summary>The bounds of a rectangle of columns, the same numbers.</summary>
    public static implicit operator Rectangle(ColumnRect rect) => new(rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ);

    /// <summary>Whether the point lies on or inside the footprint, both edges included, as PGM's region holds it.</summary>
    public bool Contains(double x, double z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    /// <summary>Whether <paramref name="inner"/>'s bounds lie within these, edges included.</summary>
    public bool Contains(Rectangle inner) =>
        inner.MinX >= MinX && inner.MaxX <= MaxX && inner.MinZ >= MinZ && inner.MaxZ <= MaxZ;

    /// <summary>The bounds between two corners given in either order.</summary>
    public static Rectangle Spanning(double x1, double z1, double x2, double z2) =>
        new(Math.Min(x1, x2), Math.Min(z1, z2), Math.Max(x1, x2), Math.Max(z1, z2));

    /// <summary>The bounds round every rectangle of a region that is not empty.</summary>
    public static Rectangle Around(IEnumerable<Rectangle> region)
    {
        Rectangle? bounds = null;
        foreach (var rect in region) bounds = bounds is { } held ? held.Around(rect) : rect;
        return bounds ?? throw new ArgumentException("no rectangle to hold", nameof(region));
    }

    /// <summary>The bounds round every point of <paramref name="points"/>, which must not be empty.</summary>
    public static Rectangle Around(IEnumerable<(double X, double Z)> points)
    {
        double minX = double.PositiveInfinity, minZ = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxZ = double.NegativeInfinity;
        foreach (var (x, z) in points)
        {
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
        }
        if (minX > maxX) throw new ArgumentException("no point to hold", nameof(points));
        return new Rectangle(minX, minZ, maxX, maxZ);
    }

    /// <summary>The smallest bounds holding both.</summary>
    public Rectangle Around(Rectangle other) =>
        new(Math.Min(MinX, other.MinX), Math.Min(MinZ, other.MinZ), Math.Max(MaxX, other.MaxX), Math.Max(MaxZ, other.MaxZ));

    /// <summary>The bounds with <paramref name="margin"/> added on every side.</summary>
    public Rectangle Grown(double margin) => new(MinX - margin, MinZ - margin, MaxX + margin, MaxZ + margin);

    /// <summary>The bounds moved by <paramref name="dx"/> and <paramref name="dz"/>.</summary>
    public Rectangle Shifted(double dx, double dz) => new(MinX + dx, MinZ + dz, MaxX + dx, MaxZ + dz);

    /// <summary>Where a point goes as these bounds, which must not be empty, are stretched onto <paramref name="other"/>.</summary>
    public (double X, double Z) Onto(Rectangle other, double x, double z) =>
        (other.MinX + (x - MinX) * other.Width / Width, other.MinZ + (z - MinZ) * other.Depth / Depth);

    /// <summary>The point halfway between its bounds.</summary>
    public (double X, double Z) Centre => ((MinX + MaxX) / 2, (MinZ + MaxZ) / 2);

    /// <summary>Half how wide it is to an eye that looks along <paramref name="way"/>, a level direction of unit length.</summary>
    public double HalfAcross(Vec3 way) => Math.Abs(way.Z) * (Width / 2) + Math.Abs(way.X) * (Depth / 2);

    /// <summary>How far its edge lies from its centre along <paramref name="way"/>, a level direction of unit length.</summary>
    public double HalfAlong(Vec3 way) => Math.Min(
        Math.Abs(way.X) > 1e-6 ? Width / 2 / Math.Abs(way.X) : double.MaxValue,
        Math.Abs(way.Z) > 1e-6 ? Depth / 2 / Math.Abs(way.Z) : double.MaxValue);

    /// <summary>The bounds rounded to whole numbers, as an orbit image is stored.</summary>
    public Rectangle Rounded() => new(Math.Round(MinX), Math.Round(MinZ), Math.Round(MaxX), Math.Round(MaxZ));
}
