using PgmStudio.Geom;

namespace PgmStudio.Build;

/// <summary>What placing the copies of one prop laid.</summary>
/// <param name="Count">How many were placed, or how many cells they took.</param>
/// <param name="Cells">The columns each copy took, an empty list where it took none.</param>
public readonly record struct PlacedCopies(int Count, IReadOnlyList<List<Column>> Cells)
{
    /// <summary>Nothing placed.</summary>
    public static PlacedCopies None => new(0, []);
}
