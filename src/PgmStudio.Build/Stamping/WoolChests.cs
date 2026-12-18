using PgmStudio.Build.Library;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Stamping;

/// <summary>A wool room's chest stack: two of the one chest recipe, the lower and upper library loadouts (docs/world-export/sketch-world-export.md §2a).</summary>
public static class WoolChests
{
    /// <summary>The library loadout of the lower chest.</summary>
    public const string LowerLoadout = "wool lower";

    /// <summary>The library loadout of the upper chest.</summary>
    public const string UpperLoadout = "wool upper";

    /// <summary>The piece name of the lower chest.</summary>
    public const string LowerPart = "lower";

    /// <summary>The piece name of the upper chest.</summary>
    public const string UpperPart = "upper";

    /// <summary>One stack at its frame's origin, fronting <paramref name="facing"/>: the lower chest, and the upper one on it.</summary>
    public static Stamp Stack(Side facing, ChestLoadouts loadouts)
    {
        var data = BlockGeometry.Fronting(facing);
        return new([
            new StampInStamp(LowerPart, ChestBuilder.Recipe(data, loadouts.Of(LowerLoadout)), 0, 0, 0),
            new StampInStamp(UpperPart, ChestBuilder.Recipe(data, loadouts.Of(UpperLoadout)), 0, 1, 0),
        ]);
    }
}
