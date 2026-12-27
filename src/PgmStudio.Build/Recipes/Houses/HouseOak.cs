using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>The oak a house is built in before its paint is laid.</summary>
public static class HouseOak
{
    /// <summary>The oak block of the kind of <paramref name="block"/>, lying as it does; air stays air.</summary>
    public static BlockState Of(BlockState block) =>
        block.IsAir ? block
        : Is(block, BlockTag.Stair) ? new(Blocks.OakStairs, block.Data)
        : Is(block, BlockTag.Slab) ? new(Blocks.WoodenSlab, block.Data & Blocks.SlabUpperHalf)
        : Is(block, BlockTag.Log) ? new(Blocks.Log, block.Data & ~3)
        : Is(block, BlockTag.Pane) ? new(Blocks.GlassPane)
        : Is(block, BlockTag.Fence) ? new(Blocks.OakFence)
        : Is(block, BlockTag.Door) ? new(Blocks.OakDoor, block.Data)
        : new(Blocks.Planks);

    private static bool Is(BlockState block, BlockTag kind) => Blocks.Is(block.Id, block.Data, kind);
}
