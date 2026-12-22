using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The nearest column a distance across the plan ends at.</summary>
/// <param name="Columns">How many columns away it lies, a diagonal step counting one.</param>
/// <param name="At">The column.</param>
/// <param name="Piece">The piece standing there, or null for a region.</param>
public sealed record Nearest(int Columns, Column At, PieceId? Piece);
