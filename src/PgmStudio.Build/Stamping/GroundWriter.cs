using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Build.Stamping;

/// <summary>The one writer of ground blocks: the laid columns, their paint, the caves and the fluid fills.</summary>
public static class GroundWriter
{
    /// <summary>Sets the ground block at x, y, z.</summary>
    public static void Set(VoxelWorld world, int x, int y, int z, int id, int data = 0) => world.SetBlock(x, y, z, id, data);
}
