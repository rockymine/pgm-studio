using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>What the reader makes of a map's documents, before a block is laid.</summary>
/// <param name="Intent">The intent with every team image made and every piece named.</param>
/// <param name="Options">What the sketch states for the stages after its ground.</param>
/// <param name="Fold">The symmetry the team images were made by.</param>
public sealed record ReadMap(MapIntent Intent, BuildOptions Options, Fold Fold)
{
    /// <summary>Every piece to build, in build order.</summary>
    public IReadOnlyList<Piece> Pieces { get; init; } = [];
}
