using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>What the reader makes of a map's documents, before a block is laid.</summary>
/// <param name="Intent">The intent with every team image made and every piece named.</param>
/// <param name="Options">What the sketch states for the stages after its ground.</param>
/// <param name="Ground">The ground it stands on.</param>
public sealed record ReadMap(MapIntent Intent, BuildOptions Options, BuildGround Ground)
{
    /// <summary>The symmetry the team images were made by.</summary>
    public Fold Fold { get; } = Intent.Symmetry ?? Fold.None;

    /// <summary>The way from the authored map to one of its images, itself where no symmetry made them.</summary>
    public Frame CarryTo(int image) => Fold.Images(default).ElementAt(image % Fold.Order);

    /// <summary>Every piece to build, in build order.</summary>
    public IReadOnlyList<Piece> Pieces { get; init; } = [];

    /// <summary>What reading them said: of the ground, then of the fields a recipe reads.</summary>
    public IReadOnlyList<Finding> Answers { get; init; } = [];
}
