using PgmStudio.Build.Dressing;
using PgmStudio.Build.Stamping;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Where water stands in a column.</summary>
public static class StandingWater
{
    private const int Reach = 16;

    /// <summary>The course of the still water that lies open over the column, or null.</summary>
    public static int? At(Laying world, int x, int top, int z)
    {
        for (var y = Math.Min(top + Reach, VoxelWorld.MaxHeight - 2); y >= Math.Max(1, top - Reach); y--)
        {
            var (id, data) = world.GetBlock(x, y, z);
            if (id == Blocks.Air) continue;
            return IsWater(id) && data == 0 ? y : null;
        }
        return null;
    }

    /// <summary>Whether the block is water, still or flowing.</summary>
    public static bool IsWater(int blockId) => blockId is Blocks.Water or Blocks.StationaryWater;

    /// <summary>The first course over the bed of the column's still water, or its ground where it is dry.</summary>
    public static int BedUnder(Laying world, int x, int top, int z)
    {
        if (At(world, x, top, z) is not { } y) return top;
        while (y > 1 && IsWater(world.GetBlock(x, y - 1, z).Id)) y--;
        return y;
    }
}
