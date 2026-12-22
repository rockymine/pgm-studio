namespace PgmStudio.World;

/// <summary>The columns one placed thing owns in the build record.</summary>
/// <param name="Owner">The kind, the authored unit and the orbit image.</param>
/// <param name="Cells">Every column the thing owns.</param>
public readonly record struct PlacementClaim(PieceId Owner, IReadOnlyList<(int X, int Z)> Cells);
