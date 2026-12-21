using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Anvil;

/// <summary>The blocks a map deletes before play begins: boxes, and the block ids that go in each.</summary>
/// <param name="volumes">Each box with the ids erased inside it.</param>
public sealed class ErasedBlocks(IReadOnlyList<(BlockCuboid Box, IReadOnlySet<int> Ids)> volumes)
{
    /// <summary>Nothing is erased.</summary>
    public static readonly ErasedBlocks None = new([]);

    /// <summary>Whether nothing is erased.</summary>
    public bool IsEmpty => volumes.Count == 0;

    /// <summary>The boxes erased from.</summary>
    public IReadOnlyList<BlockCuboid> Boxes => [.. volumes.Select(volume => volume.Box)];

    /// <summary>Whether the block of this id at these coordinates is gone when the match starts.</summary>
    public bool Erases(int x, int y, int z, int blockId) =>
        volumes.Any(volume => volume.Ids.Contains(blockId) && volume.Box.Contains(x, y, z));
}
