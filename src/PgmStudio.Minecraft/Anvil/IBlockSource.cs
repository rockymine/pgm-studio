namespace PgmStudio.Minecraft.Anvil;

/// <summary>Blocks that can be read one at a time: a built world, or one with blocks about to be laid over it.</summary>
public interface IBlockSource
{
    /// <summary>The block at x, y, z, or air where none stands.</summary>
    (int Id, int Data) GetBlock(int x, int y, int z);
}
