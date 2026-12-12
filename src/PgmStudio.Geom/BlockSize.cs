namespace PgmStudio.Geom;

/// <summary>A block volume's extent, in whole blocks along each axis: what an author states for a cuboid
/// before anything places it.</summary>
/// <param name="X">Blocks east–west.</param>
/// <param name="Y">Blocks vertically.</param>
/// <param name="Z">Blocks north–south.</param>
public readonly record struct BlockSize(int X, int Y, int Z)
{
    /// <summary>True when every side is at least one block.</summary>
    public bool IsSolid => X > 0 && Y > 0 && Z > 0;

    /// <summary>Its longest side.</summary>
    public int Longest => Math.Max(X, Math.Max(Y, Z));

    /// <summary>How many blocks it holds.</summary>
    public int Volume => X * Y * Z;
}
