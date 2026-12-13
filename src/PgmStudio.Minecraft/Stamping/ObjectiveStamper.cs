using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Stamping;

/// <summary>
/// Stamps the DTM and DTC objective structures. Both float above the terrain — the gap is what lets a
/// core's lava fall and what players dig through to extend it — so neither needs a carve, a void, or any
/// other negative-space primitive.
/// <para>Coordinates are absolute world block coordinates; the caller has already resolved the anchor and
/// fanned it across the symmetry orbit.</para>
/// </summary>
public static class ObjectiveStamper
{
    // The structure defaults live in Domain.ObjectiveDefaults, where the plan compiler can reach them too —
    // the compiler resolves an unauthored field and the stamper builds the blocks, so a second copy here
    // could silently disagree with what was authored. Aliased rather than re-declared.
    public const int DefaultDestroyableFloat = ObjectiveDefaults.DestroyableFloat;
    public const int DefaultCoreFloat = ObjectiveDefaults.CoreFloat;
    public const int DefaultCoreLeak = ObjectiveDefaults.CoreLeak;
    public const int DefaultCoreShell = ObjectiveDefaults.CoreShell;

    /// <summary>The casing the default interior implies — what a caller naming no shape gets. The stamper
    /// takes a casing because that is the box it fills; the author states the lava inside it, and
    /// <see cref="ObjectiveDefaults.CoreCasing"/> is the one place the two are converted.</summary>
    public const int DefaultCoreSize = ObjectiveDefaults.CoreLava + 2 * ObjectiveDefaults.CoreShell;
    public const int DefaultCoreHeight = ObjectiveDefaults.CoreLavaHeight + 2 * ObjectiveDefaults.CoreShell;

    // ── destroyables ────────────────────────────────────────────────────────────────

    /// <summary>
    /// The box a destroyable occupies: its footprint centred on the anchor, floating
    /// <paramref name="floatBlocks"/> above the highest surface the footprint spans. Sampling the whole
    /// footprint rather than the anchor column keeps the structure level and survives the symmetry orbit,
    /// which sampling one side of a grid line does not. A <paramref name="floor"/> puts the box's lowest course
    /// there instead, wherever the ground is, and the float is not read.
    /// </summary>
    public static BlockCuboid DestroyableBox(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int anchorX, int anchorZ,
        DestroyableStyle style, int floatBlocks = DefaultDestroyableFloat, BlockSize? size = null, int? floor = null)
    {
        var (width, height, depth) = ObjectiveFootprint.Destroyable(style, size);
        var (minX, minZ, maxX, maxZ) = ObjectiveFootprint.Centred(anchorX, anchorZ, width, depth);
        var baseY = floor ?? PositionSnap.SurfaceYOver(surfaceTop, minX, minZ, maxX, maxZ, 1) + floatBlocks;
        return BlockCuboid.FromLast(minX, baseY, minZ, maxX, baseY + height - 1, maxZ);
    }

    /// <summary>
    /// Place a destroyable's blocks inside <paramref name="box"/>: the box filled with its material, over whatever
    /// stood there, then its bedrock core filled concentric inside it.
    ///
    /// <para><b>The core is the preset's unless the goal states one</b> (author, DT2). A cube takes a bedrock
    /// centre, 1×1×1 inside a <c>cube-3</c> and 2×2×2 inside a <c>cube-4</c>, so players cannot mine one out and
    /// stand inside their own goal; a stated <paramref name="core"/> replaces it, and one with a side under one
    /// block leaves the goal solid. <c>materials</c> names only the outer block, so the bedrock is neither
    /// counted in the goal's health nor breakable.</para>
    /// </summary>
    public static void StampDestroyable(
        VoxelWorld world, BlockCuboid box, DestroyableStyle style, int material, BlockSize? core = null)
    {
        FillBox(world, box, material);
        if (ObjectiveFootprint.BedrockCore(style, core) is { } bedrock && bedrock.StrictlyInside(box.Size))
            FillBox(world, box.Centred(bedrock), Blocks.Bedrock);
    }

    // ── cores ───────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The box a core's casing occupies: a <paramref name="size"/>-square footprint centred on the anchor,
    /// <paramref name="height"/> tall, floating <paramref name="floatBlocks"/> above the terrain. The floor
    /// is <c>MinY</c>, which is the <c>region.min.y</c> a leak level measures down from.
    /// </summary>
    public static BlockCuboid CoreBox(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int anchorX, int anchorZ,
        int size = DefaultCoreSize, int height = DefaultCoreHeight, int floatBlocks = DefaultCoreFloat)
    {
        var (width, depth) = ObjectiveFootprint.Core(size);
        var (minX, minZ, maxX, maxZ) = ObjectiveFootprint.Centred(anchorX, anchorZ, width, depth);
        var baseY = PositionSnap.SurfaceYOver(surfaceTop, minX, minZ, maxX, maxZ, 1) + floatBlocks;
        return BlockCuboid.FromLast(minX, baseY, minZ, maxX, baseY + height - 1, maxZ);
    }

    /// <summary>
    /// Place a core: a solid casing of <paramref name="material"/> with a lava interior hollowed out of it,
    /// the shell <paramref name="shell"/> blocks thick. The top is capped by default — most real cores
    /// enclose their lava fully, and the open-top variant is a minority style rather than the norm. With
    /// <paramref name="openTop"/> the cap is omitted and the lava rises flush with the rim.
    /// </summary>
    public static void StampCore(VoxelWorld world, BlockCuboid box, int material, int shell = DefaultCoreShell, bool openTop = false)
    {
        FillBox(world, box, material);

        var lava = Inset(box, shell);
        if (openTop) lava = lava with { MaxY = box.MaxY };
        if (lava.Width > 0 && lava.Height > 0 && lava.Depth > 0)
            FillBox(world, lava, Blocks.StationaryLava);
    }

    /// <summary>How far players must dig into the terrain below a core to make it leak — see
    /// <see cref="ObjectiveDefaults.DigDepth"/>, which owns the rule.</summary>
    public static int DigDepth(int leak, int floatBlocks) => ObjectiveDefaults.DigDepth(leak, floatBlocks);

    // ── shared ──────────────────────────────────────────────────────────────────────
    private static BlockCuboid Inset(BlockCuboid b, int by) => BlockCuboid.FromLast(
        b.MinX + by, b.MinY + by, b.MinZ + by, b.LastX - by, b.LastY - by, b.LastZ - by);

    private static void FillBox(VoxelWorld world, BlockCuboid b, int block)
    {
        for (var x = b.MinX; x < b.MaxX; x++)
        for (var z = b.MinZ; z < b.MaxZ; z++)
        for (var y = b.MinY; y < b.MaxY; y++)
            world.SetBlock(x, y, z, block);
    }
}
