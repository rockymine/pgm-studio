using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Minecraft.Textures;

/// <summary>One rectangle of the unit cube a block fills, measured from the cell's top-left in cell widths.
/// <see cref="SeeThrough"/> marks glass, which is drawn but not drawn over.</summary>
public readonly record struct BlockPiece(double Left, double Top, double Wide, double Tall, bool SeeThrough);

/// <summary>The boxes a block fills of its cube.</summary>
public static class BlockShapes
{
    /// <summary>The pieces a block draws as, in paint order.</summary>
    public static IEnumerable<BlockPiece> Of(int id, int data)
    {
        if (Blocks.Is(id, BlockTag.Stair))
        {
            var upsideDown = (data & Blocks.StairUpsideDown) != 0;
            // The raised half is on the side the stair climbs toward: east is +x, and x runs rightward in
            // every view that asks for this.
            var rightward = (data & 3) is Blocks.StairEast or Blocks.StairSouth;
            yield return new BlockPiece(0, upsideDown ? 0 : 0.5, 1, 0.5, false);
            yield return new BlockPiece(rightward ? 0.5 : 0, upsideDown ? 0.5 : 0, 0.5, 0.5, false);
            yield break;
        }
        if (Blocks.Is(id, BlockTag.Slab))
        {
            yield return new BlockPiece(0, (data & Blocks.SlabUpperHalf) != 0 ? 0 : 0.5, 1, 0.5, false);
            yield break;
        }
        if (Blocks.Is(id, BlockTag.Glass | BlockTag.Pane))
        {
            yield return new BlockPiece(0, 0, 1, 1, true);
            yield break;
        }
        // Two rails and a rung, because a ladder drawn as a cube is a wall — and a cutaway whose whole subject
        // is the way up between two storeys cannot afford to draw the way up as the thing blocking it.
        if (id == Blocks.Ladder)
        {
            yield return new BlockPiece(0.14, 0, 0.14, 1, false);
            yield return new BlockPiece(0.72, 0, 0.14, 1, false);
            yield return new BlockPiece(0.14, 0.4, 0.72, 0.2, false);
            yield break;
        }
        yield return new BlockPiece(0, 0, 1, 1, false);
    }
}
