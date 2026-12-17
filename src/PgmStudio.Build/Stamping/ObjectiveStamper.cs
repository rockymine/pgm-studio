using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Stamping;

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

    /// <summary>The part name of a destroyable's breakable blocks.</summary>
    public const string BodyPart = "body";

    /// <summary>The part name of a destroyable's bedrock centre.</summary>
    public const string CorePart = "core";

    /// <summary>The part name of a core's casing.</summary>
    public const string CasingPart = "casing";

    /// <summary>The part name of a core's lava.</summary>
    public const string LavaPart = "lava";

    /// <summary>A destroyable: its box of <paramref name="material"/> round the bedrock centre its style or <paramref name="core"/> states.</summary>
    public static Stamp Destroyable(DestroyableStyle style, int material, BlockSize? size = null, BlockSize? core = null)
    {
        var (width, height, depth) = ObjectiveFootprint.Destroyable(style, size);
        var box = ObjectiveFootprint.Centred(0, 0, width, depth).Box(0, height - 1);
        var centre = ObjectiveFootprint.BedrockCore(style, core) is { } bedrock && bedrock.StrictlyInside(box.Size)
            ? box.Centred(bedrock) : (BlockCuboid?)null;
        return new Stamp([
            StampPart.Of(BodyPart, box.Blocks().Where(block => centre?.Contains(block.X, block.Y, block.Z) != true), material),
            StampPart.Of(CorePart, centre?.Blocks() ?? [], Blocks.Bedrock),
        ]);
    }

    /// <summary>A core: a casing of <paramref name="material"/> <paramref name="shell"/> blocks thick round lava, capped unless <paramref name="openTop"/>.</summary>
    public static Stamp Core(int material, int size = DefaultCoreSize, int height = DefaultCoreHeight,
                             int shell = DefaultCoreShell, bool openTop = false)
    {
        var (width, depth) = ObjectiveFootprint.Core(size);
        var box = ObjectiveFootprint.Centred(0, 0, width, depth).Box(0, height - 1);
        var lava = BlockCuboid.FromLast(box.MinX + shell, box.MinY + shell, box.MinZ + shell,
                                        box.LastX - shell, openTop ? box.LastY : box.LastY - shell, box.LastZ - shell);
        var inside = lava.Width > 0 && lava.Height > 0 && lava.Depth > 0;
        return new Stamp([
            StampPart.Of(CasingPart, box.Blocks().Where(block => !inside || !lava.Contains(block.X, block.Y, block.Z)), material),
            StampPart.Of(LavaPart, inside ? lava.Blocks() : [], Blocks.StationaryLava),
        ]);
    }

    /// <summary>How far players must dig into the terrain below a core to make it leak — see
    /// <see cref="ObjectiveDefaults.DigDepth"/>, which owns the rule.</summary>
    public static int DigDepth(int leak, int floatBlocks) => ObjectiveDefaults.DigDepth(leak, floatBlocks);
}
