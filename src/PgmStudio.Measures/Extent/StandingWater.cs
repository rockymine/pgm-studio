using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>Still water that lies open in a column.</summary>
/// <param name="Surface">The course of its top block.</param>
/// <param name="Bed">The first course over its bed.</param>
public readonly record struct StandingWater(int Surface, int Bed)
{
    private const int Reach = 16;

    /// <summary>The still water that is the highest block of a column near course <paramref name="top"/>, or null.</summary>
    public static StandingWater? In(IBlockSource world, int x, int top, int z)
    {
        if (BlockRead.Top(world, x, z, Math.Min(top + Reach, VoxelWorld.MaxHeight - 2)) is not { Data: 0 } open || !IsWater(open.Id)
            || open.At.Y < Math.Max(1, top - Reach)) return null;
        var under = Cover.FreeUnder(world, x, open.At.Y, z, block => IsWater(block.Id));
        return new(open.At.Y, Math.Max(1, open.At.Y - under.Count));
    }

    /// <summary>The first course over the bed of a column's still water, or <paramref name="top"/> where it is dry.</summary>
    public static int BedUnder(IBlockSource world, int x, int top, int z) => In(world, x, top, z)?.Bed ?? top;

    /// <summary>Whether the block is water, still or flowing.</summary>
    public static bool IsWater(int blockId) => blockId is Blocks.Water or Blocks.StationaryWater;
}
