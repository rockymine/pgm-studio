namespace PgmStudio.Geom;

/// <summary>The heights of a set of columns: the continuous surface and the block surface it snaps to.</summary>
/// <param name="land">The columns that have a height.</param>
/// <param name="continuous">The continuous surface, row by row over the bounds of the land.</param>
/// <param name="blocks">The block surface, placed the same way.</param>
public sealed class HeightField(Columns land, double[] continuous, int[] blocks)
{
    /// <summary>The columns that have a height.</summary>
    public Columns Land { get; } = land;

    /// <summary>The continuous surface, row by row over the bounds.</summary>
    public double[] Continuous { get; } = continuous;

    /// <summary>The block surface, row by row over the bounds.</summary>
    public int[] Blocks { get; } = blocks;

    /// <summary>Whether a column has a height.</summary>
    public bool Has(int x, int z) => Land.Contains(x, z);

    /// <summary>The top of a column's highest block, or the least whole number where it has none.</summary>
    public int At(int x, int z) => Has(x, z) ? Blocks[Land.Bounds.IndexOf((x, z))] : int.MinValue;

    /// <summary>The lowest block height, 0 without land.</summary>
    public int Min => Land.Select(cell => At(cell.X, cell.Z)).DefaultIfEmpty(0).Min();

    /// <summary>The highest block height, 0 without land.</summary>
    public int Max => Land.Select(cell => At(cell.X, cell.Z)).DefaultIfEmpty(0).Max();
}
