using PgmStudio.Geom;

namespace PgmStudio.World;

/// <summary>Where a piece goes: its frame on the map and its height.</summary>
/// <param name="Frame">The recipe's frame on the map.</param>
/// <param name="Height">How high it stands.</param>
public sealed record Placement(Frame Frame, Height Height);

/// <summary>One entry of the build list: a thing that was built, whose id its blocks name as their owner.</summary>
/// <param name="Id">The piece's own id.</param>
/// <param name="Placement">Where it stands.</param>
/// <param name="Parent">The piece it belongs to, or null.</param>
/// <param name="Recipe">The library recipe it was built from, or null.</param>
/// <param name="Shape">The shape it was drawn as, in map coordinates, or null.</param>
public sealed record Piece(PieceId Id, Placement Placement, PieceId? Parent = null, string? Recipe = null, Shape? Shape = null);
