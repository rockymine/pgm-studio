using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>Still water that lies open in a column.</summary>
/// <param name="Surface">The course of its top block.</param>
/// <param name="Bed">The first course over its bed.</param>
public readonly record struct StandingWater(int Surface, int Bed)
{
    private const int Reach = 16;

    private static readonly BlockGroup Water = BlockGroups.Named(BlockGroups.Water)!;
    private static readonly BlockGroup Lava = BlockGroups.Named(BlockGroups.Lava)!;

    /// <summary>The still water that is the highest block of a column near course <paramref name="top"/>, or null.</summary>
    public static StandingWater? In(IBlockSource world, int x, int top, int z) => Open(world, x, top, z, Water);

    /// <summary>The first course over the bed of a column's still water or lava, or <paramref name="top"/> where it is dry.</summary>
    public static int BedUnder(IBlockSource world, int x, int top, int z) => (In(world, x, top, z) ?? Open(world, x, top, z, Lava))?.Bed ?? top;

    private static StandingWater? Open(IBlockSource world, int x, int top, int z, BlockGroup fluid)
    {
        if (BlockRead.Top(world, x, z, Math.Min(top + Reach, VoxelWorld.MaxHeight - 2)) is not { Data: 0 } open || !open.Is(fluid)
            || open.At.Y < Math.Max(1, top - Reach)) return null;
        var under = Cover.FreeUnder(world, x, open.At.Y, z, block => block.Is(fluid));
        return new(open.At.Y, Math.Max(1, open.At.Y - under.Count));
    }
}
