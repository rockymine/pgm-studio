using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>Still water that lies open in a column.</summary>
/// <param name="Surface">The course of its top block.</param>
/// <param name="Bed">The first course over its bed.</param>
public readonly record struct StandingWater(int Surface, int Bed)
{
    private const int Reach = 16;

    /// <summary>The still <paramref name="fluid"/> that is the highest block of a column near course <paramref name="top"/>, or null.</summary>
    public static StandingWater? In(IBlockSource world, int x, int top, int z, string fluid = BlockGroups.Water)
    {
        var group = BlockGroups.Named(fluid)!;
        if (BlockRead.Top(world, x, z, Math.Min(top + Reach, VoxelWorld.MaxHeight - 2)) is not { Data: 0 } open || !open.Is(group)
            || open.At.Y < Math.Max(1, top - Reach)) return null;
        var under = Cover.FreeUnder(world, x, open.At.Y, z, block => block.Is(group));
        return new(open.At.Y, Math.Max(1, open.At.Y - under.Count));
    }

    /// <summary>The first course over the bed of a column's still water or lava, or <paramref name="top"/> where it is dry.</summary>
    public static int BedUnder(IBlockSource world, int x, int top, int z) => (In(world, x, top, z) ?? In(world, x, top, z, BlockGroups.Lava))?.Bed ?? top;
}
