using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>
/// The ground a destroyable or a core covers — its XZ extent and where that extent lands around the marker
/// it is anchored on.
///
/// <para>It lives below both the plan layer and the world stamper because the two must agree exactly. The
/// stamper builds the structure; the plan validator has to decide, before anything is built, whether that
/// structure would overhang the void or land inside a spawn or a wool room. A validator computing the
/// footprint its own way would pass a plan the stamper then places one block wider, which is a goal that
/// cannot be broken and no message anywhere.</para>
///
/// <para>Height is deliberately absent. It follows the terrain the structure floats over, which the plan
/// does not know and does not need to: every rule that reads a footprint reads it in plan view.</para>
/// </summary>
public static class ObjectiveFootprint
{
    /// <summary>The size a preset builds, or null for a <see cref="DestroyableStyle.Block"/>, which has none of its
    /// own.</summary>
    public static BlockSize? PresetSize(DestroyableStyle style) => style switch
    {
        DestroyableStyle.Pillar1 => new(1, 1, 1),
        DestroyableStyle.Pillar2 => new(1, 2, 1),
        DestroyableStyle.Pillar3 => new(1, 3, 1),
        DestroyableStyle.Cube3 => new(3, 3, 3),
        DestroyableStyle.Cube4 => new(4, 4, 4),
        _ => null,
    };

    /// <summary>The bedrock core a preset supplies (DT2): a cube's, so players cannot mine it out and stand
    /// inside their own goal. Every other preset is solid.</summary>
    public static BlockSize? PresetCore(DestroyableStyle style) => style switch
    {
        DestroyableStyle.Cube3 => new(1, 1, 1),
        DestroyableStyle.Cube4 => new(2, 2, 2),
        _ => null,
    };

    /// <summary>A destroyable's block extent: the <paramref name="size"/> it states, or its preset's, and one block
    /// for a block stating none, which is refused on its own (OB46).</summary>
    public static BlockSize Destroyable(DestroyableStyle style, BlockSize? size = null) =>
        size is { IsSolid: true } stated ? stated : PresetSize(style) ?? new BlockSize(1, 1, 1);

    /// <summary>A destroyable's bedrock core: the <paramref name="core"/> it states, or its preset's where it
    /// states none, and null for a solid one. A stated core with a side under one block is the way to say
    /// solid.</summary>
    public static BlockSize? BedrockCore(DestroyableStyle style, BlockSize? core) =>
        core is { } stated ? (stated.IsSolid ? stated : null) : PresetCore(style);

    /// <summary>The longest side of any preset: the most a destroyable may measure along any axis unless it is a
    /// seal.</summary>
    public static int LargestStampedSide { get; } = Enum.GetValues<DestroyableStyle>()
        .Select(PresetSize).OfType<BlockSize>().Max(size => size.Longest);

    /// <summary>How many blocks of its material a destroyable is made of: its box less its bedrock core. It is
    /// the number PGM counts its health in, and what decides which materials it may be built from.</summary>
    public static int BlockCount(DestroyableStyle style, BlockSize? size = null, BlockSize? core = null)
    {
        var outer = Destroyable(style, size);
        var bedrock = BedrockCore(style, core) is { } inner && inner.StrictlyInside(outer) ? inner.Volume : 0;
        return outer.Volume - bedrock;
    }

    /// <summary>A core's casing is square in plan, so its footprint is its size both ways.</summary>
    public static (int Width, int Depth) Core(int size) => (size, size);

    /// <summary>A control point's pad is square too, by the author's ruling — the ground the capture volume
    /// stands on, and the same rect the capture region scopes.</summary>
    public static (int Width, int Depth) ControlPoint(int size) => (size, size);

    /// <summary>The volume a player captures a control point in: the pad and the courses over it.</summary>
    public static BlockCuboid Capture(BlockCuboid pad) => pad with { MaxY = pad.MinY + ObjectiveDefaults.ControlPointCaptureHeight };

    /// <summary>The cell a goal's anchor stands in, a half rounded away from zero.</summary>
    public static (int X, int Z) AnchorCell(double anchorX, double anchorZ)
        => ((int)Math.Round(anchorX, MidpointRounding.AwayFromZero),
            (int)Math.Round(anchorZ, MidpointRounding.AwayFromZero));

    /// <summary>The anchor of a goal's image, read off the image of its footprint.</summary>
    public static (int X, int Z) ImageAnchor(double anchorX, double anchorZ, Fold fold, int k, int width, int depth)
    {
        var (cellX, cellZ) = AnchorCell(anchorX, anchorZ);
        var image = fold.Image(Centred(cellX, cellZ, width, depth), k);
        // Read the anchor back out of the image box: Centred puts the minimum at anchor − (n−1)/2.
        return (image.MinX + (image.Width - 1) / 2, image.MinZ + (image.Depth - 1) / 2);
    }

    /// <summary>The columns a structure of <paramref name="width"/> by <paramref name="depth"/> covers when centred on a marker.</summary>
    public static ColumnRect Centred(double anchorX, double anchorZ, int width, int depth)
    {
        int cx = (int)Math.Floor(anchorX), cz = (int)Math.Floor(anchorZ);
        int minX = cx - (width - 1) / 2, minZ = cz - (depth - 1) / 2;
        return new ColumnRect(minX, minZ, minX + width, minZ + depth);
    }
}
