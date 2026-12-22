namespace PgmStudio.Geom;

/// <summary>How a board folds: a <see cref="Symmetry"/> mode and the centre it folds about, in blocks.</summary>
public sealed record SymmetryFrame
{
    /// <summary>The fold: <c>mirror_x</c>, <c>mirror_z</c>, <c>mirror_d1</c>, <c>mirror_d2</c>, <c>rot_180</c> or <c>rot_90</c>.</summary>
    public string Mode { get; init; } = "";

    /// <summary>Where it folds, east to west.</summary>
    public double CenterX { get; init; }

    /// <summary>Where it folds, north to south.</summary>
    public double CenterZ { get; init; }
}
