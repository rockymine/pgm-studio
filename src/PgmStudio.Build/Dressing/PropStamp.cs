using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Dressing;

/// <summary>A building or a boulder at one image of its orbit, with every block it covers.</summary>
/// <param name="Owner">The prop and its orbit image.</param>
/// <param name="Blocks">Every block it covers, landed or not.</param>
public sealed record PropStamp(PieceId Owner, IReadOnlyList<LaidBlock> Blocks)
{
    /// <summary>The blocks of the stamp the world does not hold as stated, in the stamp's order.</summary>
    public IEnumerable<LaidBlock> Missing(VoxelWorld world) =>
        Blocks.Where(block => world.GetBlock(block.X, block.Y, block.Z) != (block.Id, block.Data));
}
