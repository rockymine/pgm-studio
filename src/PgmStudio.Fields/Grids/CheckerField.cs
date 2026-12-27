namespace PgmStudio.Fields.Grids;

/// <summary>Squares of two kinds, 0 and 1, the same at every height.</summary>
/// <param name="Side">Square side in blocks.</param>
public readonly record struct CheckerField(int Side)
{
    /// <summary>Which square a place lies in, 0 or 1.</summary>
    public double At(int x, int y, int z) => Checker.Parity(x, z, Side);
}
