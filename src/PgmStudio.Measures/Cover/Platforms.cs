using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>What is wrong with the platform under one goal.</summary>
/// <param name="Plate">Where its plate belongs.</param>
/// <param name="Bare">The blocks of the plate that are no bedrock.</param>
/// <param name="Hollow">The blocks of air or fluid in the ground over the plate.</param>
public sealed record Platform(BlockCuboid Plate, IReadOnlyList<BlockRead> Bare, IReadOnlyList<BlockRead> Hollow);

/// <summary>The bedrock plate under a goal that floats, and the ground over it.</summary>
public static class Platforms
{
    /// <summary>The platform under <paramref name="goal"/>, or null for one set into the ground or not built.</summary>
    public static Platform? Of(Space space, DestroyableIntent goal)
    {
        if (goal.Height.OverGround is not { } raised || space is not { World: { } world, Standing: { } standing } || standing.BoxOf(goal) is not { } box) return null;
        var laid = space.Record.BlocksOf(goal.Stamp, StampParts.Plate).Keys.ToList();
        var plate = ObjectiveFootprint.PlateUnder((laid.Count > 0 ? ColumnRect.Around(laid) : box.Footprint).Centre, box.MinY - raised);
        var over = box with { MinY = Math.Max(0, plate.MinY + 1), MaxY = box.MinY - raised };
        return new(plate, BlockRead.Among(world, plate.Blocks(), block => block.Id != Blocks.Bedrock),
            BlockRead.Among(world, over.Blocks(), block => block.IsAir || block.Is(BlockTag.Liquid)));
    }
}
