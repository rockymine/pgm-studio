using PgmStudio.Build.Painting;

namespace PgmStudio.Build.Paint;

/// <summary>What the shape of one material that paints a cell stands on there.</summary>
/// <param name="Shape">The shape's id.</param>
/// <param name="Ground">What paints the ground under every such shape.</param>
/// <param name="Standing">The layer's standing shapes of one material, by id.</param>
public sealed record StoodOn(string Shape, CellPaint Ground, IReadOnlyDictionary<string, StandingShape> Standing);

/// <summary>A shape of one material that stands on ground.</summary>
/// <param name="Paint">Its material as paint.</param>
/// <param name="Drapes">Whether it follows the ground cell by cell.</param>
/// <param name="Solid">Whether it is a solid, which draws its own courses.</param>
public sealed record StandingShape(CellPaint Paint, bool Drapes, bool Solid);
