using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>The oak a house is built in before its paint is laid.</summary>
public static class HouseOak
{
    /// <summary>A whole block.</summary>
    public static BlockState Plank { get; } = new(Blocks.Planks);

    /// <summary>The pane of a window.</summary>
    public static BlockState Pane { get; } = new(Blocks.GlassPane);

    /// <summary>The rail of a porch.</summary>
    public static BlockState Fence { get; } = new(Blocks.OakFence);

    /// <summary>A post, standing.</summary>
    public static BlockState Post { get; } = new(Blocks.Log);

    /// <summary>A beam end run out toward <paramref name="away"/>.</summary>
    public static BlockState Beam(Side away) => new(Blocks.Log, BlockGeometry.Log(Blocks.Log, 0, away));

    /// <summary>A stair lying as <paramref name="lie"/> says.</summary>
    public static BlockState Stair(int lie) => new(Blocks.OakStairs, lie);

    public static BlockState Stair(Side toward, bool upsideDown = false) => Stair(BlockGeometry.Stair(toward, upsideDown));

    /// <summary>A slab in the lower or the upper half of its cube.</summary>
    public static BlockState Slab(bool upper) => new(Blocks.WoodenSlab, BlockGeometry.Slab(0, upper));
}
