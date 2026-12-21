using PgmStudio.Build.Library;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Stamping;

/// <summary>A wool room's chest stack: two of the one chest recipe, the lower and upper library loadouts (docs/world-export/sketch-world-export.md §2a).</summary>
public static class WoolChests
{
    /// <summary>The library loadout of the lower chest.</summary>
    public const string LowerLoadout = "wool lower";

    /// <summary>The library loadout of the upper chest.</summary>
    public const string UpperLoadout = "wool upper";



    /// <summary>One stack at its frame's origin, fronting <paramref name="facing"/>: the lower chest, and the upper one on it.</summary>
    public static Stamp Stack(Side facing, ChestLoadouts loadouts)
    {
        var data = BlockGeometry.Fronting(facing);
        return new([
            new StampInStamp(StampParts.Lower, ChestBuilder.Recipe(data, loadouts.Of(LowerLoadout)), default, 0),
            new StampInStamp(StampParts.Upper, ChestBuilder.Recipe(data, loadouts.Of(UpperLoadout)), default, 1),
        ]);
    }
}
