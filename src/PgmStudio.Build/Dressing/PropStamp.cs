using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Dressing;

/// <summary>One block a pass laid: where, and what it set there.</summary>
public readonly record struct LaidBlock(int X, int Y, int Z, int Id, int Data);

/// <summary>A prop placed whole, a building or a boulder, as its stamp states it: every block it sets, at one image
/// of its orbit. A boulder's stamp holds the blocks it covers whether or not they landed.</summary>
/// <param name="Owner">The prop and its orbit image.</param>
/// <param name="Blocks">Every block the stamp sets.</param>
public sealed record PropStamp(StampId Owner, IReadOnlyList<LaidBlock> Blocks)
{
    /// <summary>The blocks of the stamp the world does not hold as stated, in the stamp's order.</summary>
    public IEnumerable<LaidBlock> Missing(VoxelWorld world) =>
        Blocks.Where(block => world.GetBlock(block.X, block.Y, block.Z) != (block.Id, block.Data));
}
