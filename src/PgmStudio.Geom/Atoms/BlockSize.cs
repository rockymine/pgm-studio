namespace PgmStudio.Geom;

/// <summary>A block volume's extent, in whole blocks along each axis: what an author states for a cuboid
/// before anything places it, and what a placed <see cref="BlockCuboid"/> measures.</summary>
/// <param name="Width">Blocks east–west.</param>
/// <param name="Height">Blocks vertically.</param>
/// <param name="Depth">Blocks north–south.</param>
public readonly record struct BlockSize(int Width, int Height, int Depth)
{
    /// <summary>True when every side is at least one block.</summary>
    public bool IsSolid => Width > 0 && Height > 0 && Depth > 0;

    /// <summary>Its longest side.</summary>
    public int Longest => Math.Max(Width, Math.Max(Height, Depth));

    /// <summary>How many blocks it holds.</summary>
    public int Volume => IsSolid ? Width * Height * Depth : 0;

    /// <summary>True when a volume of this size lies in <paramref name="outer"/> and leaves at least one block of it uncovered.</summary>
    public bool Within(BlockSize outer) =>
        Width <= outer.Width && Height <= outer.Height && Depth <= outer.Depth && this != outer;

    /// <summary>True when a volume of this size, centred in <paramref name="outer"/>, leaves at least one block of
    /// <paramref name="outer"/> on both sides along every axis, so it touches none of its faces.</summary>
    public bool StrictlyInside(BlockSize outer) =>
        outer.Width - Width >= 2 && outer.Height - Height >= 2 && outer.Depth - Depth >= 2;
}
