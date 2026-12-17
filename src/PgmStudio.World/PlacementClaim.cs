namespace PgmStudio.World;

/// <summary>The columns one placed thing owns in the build record, and the pass that placed it.</summary>
/// <param name="Owner">The kind, the authored unit and the orbit image.</param>
/// <param name="Pass">The pass that placed it.</param>
/// <param name="Cells">Every column the thing owns.</param>
public readonly record struct PlacementClaim(
    StampId Owner, ProvenancePass Pass, IReadOnlyList<(int X, int Z)> Cells);
