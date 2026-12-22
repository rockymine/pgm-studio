using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Anvil;

/// <summary>The blocks a map deletes before play begins: boxes, and the match of the blocks that go in each.</summary>
/// <param name="volumes">Each box with the match erased inside it.</param>
public sealed class ErasedBlocks(IReadOnlyList<(BlockCuboid Box, IReadOnlyList<(int Id, int? Data)> Match)> volumes)
{
    /// <summary>Nothing is erased.</summary>
    public static readonly ErasedBlocks None = new([]);

    /// <summary>Whether nothing is erased.</summary>
    public bool IsEmpty => volumes.Count == 0;

    /// <summary>The boxes erased from.</summary>
    public IReadOnlyList<BlockCuboid> Boxes => [.. volumes.Select(volume => volume.Box)];

    /// <summary>Whether the block at these coordinates is gone when the match starts.</summary>
    public bool Erases(int x, int y, int z, int id, int data) =>
        volumes.Any(volume => volume.Match.Selects(id, data) && volume.Box.Contains(x, y, z));
}
