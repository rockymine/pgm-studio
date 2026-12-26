namespace PgmStudio.Geom;

/// <summary>The place of one block of the world.</summary>
/// <param name="X">The block on the x axis.</param>
/// <param name="Y">Its course.</param>
/// <param name="Z">The block on the z axis.</param>
public readonly record struct BlockPlace(int X, int Y, int Z) : IComparable<BlockPlace>
{
    /// <summary>The column it stands in.</summary>
    public Column Column => new(X, Z);

    /// <summary>The straight-line distance between the middles of the two blocks.</summary>
    public double DistanceTo(BlockPlace other)
    {
        long dx = X - other.X, dy = Y - other.Y, dz = Z - other.Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>Orders blocks by x, then y, then z.</summary>
    public int CompareTo(BlockPlace other) => (X, Y, Z).CompareTo((other.X, other.Y, other.Z));

    /// <summary>The place as (x, y, z).</summary>
    public override string ToString() => $"({X}, {Y}, {Z})";

    public static implicit operator BlockPlace((int X, int Y, int Z) place) => new(place.X, place.Y, place.Z);

    public static implicit operator (int X, int Y, int Z)(BlockPlace place) => (place.X, place.Y, place.Z);
}
