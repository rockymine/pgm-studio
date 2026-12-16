namespace PgmStudio.World;

/// <summary>The columns one placed thing owns in the build record, the pass that placed it, and the courses it floats in.</summary>
/// <param name="Owner">The kind, the authored unit and the orbit image.</param>
/// <param name="Pass">The pass that placed it.</param>
/// <param name="Cells">Every column the thing owns.</param>
/// <param name="Aloft">The courses a floating thing holds per column, or null.</param>
public readonly record struct PlacementClaim(
    StampId Owner, ProvenancePass Pass, IReadOnlyList<(int X, int Z)> Cells,
    IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)>? Aloft = null);
