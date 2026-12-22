using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.World;
using PgmStudio.Geom.Relief;

namespace PgmStudio.Build.Sketch;

/// <summary>One carve of a layout's stack as the build cuts it.</summary>
/// <param name="Piece">The carve's piece, counted where an id is stated again.</param>
/// <param name="Cut">What it cuts.</param>
public sealed record StagedCarve(PieceId Piece, CarveSpec Cut)
{
    /// <summary>The name a build is cut after it by.</summary>
    public string Name => GroundMove.NameOf(Piece.Kind, Piece.Unit);
}
