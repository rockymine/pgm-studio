using PgmStudio.Geom;

namespace PgmStudio.World;

/// <summary>Where a piece goes: its frame on the map and its height.</summary>
/// <param name="Frame">The recipe's frame on the map.</param>
/// <param name="Height">How high it stands.</param>
/// <param name="Writes">What it does where another block stands.</param>
public sealed record Placement(Frame Frame, Height Height, Writes Writes = Writes.Replace);

/// <summary>What a piece does with a block that already stands where it lays one.</summary>
public enum Writes
{
    /// <summary>Lays its own block over it.</summary>
    Replace,

    /// <summary>Leaves it and lays only into air.</summary>
    Yield,

    /// <summary>Lays into air, water and lava, and leaves any other block.</summary>
    Wade,
}

/// <summary>What a piece's document states of its height.</summary>
public interface IStatedHeight
{
    /// <summary>How high it stands, or null for standing on the ground.</summary>
    Height? Height { get; }
}

/// <summary>One entry of the build list: a piece that was built, whose id its blocks name as their owner.</summary>
/// <param name="Id">The piece's own id.</param>
/// <param name="Placement">Where it stands.</param>
/// <param name="Parent">The piece it belongs to, or null.</param>
/// <param name="Recipe">The library recipe it was built from, or null.</param>
/// <param name="Shape">The shape it was drawn as, in map coordinates, or null.</param>
/// <param name="Settings">What its document states for it, never stored, or null.</param>
/// <param name="Material">The block its document states for it, named as in map.xml.</param>
/// <param name="Use">A house use, <see cref="Vocabulary.StatedRecipes.Bridge"/>, or null.</param>
public sealed record Piece(PieceId Id, Placement Placement, PieceId? Parent = null, string? Recipe = null, Shape? Shape = null, object? Settings = null,
    string? Material = null, string? Use = null);
