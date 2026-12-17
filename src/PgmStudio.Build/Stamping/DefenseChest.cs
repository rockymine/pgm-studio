using PgmStudio.Build.Dressing;
using PgmStudio.Build.Library;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Stamping;

/// <summary>The defence chest: the one chest recipe with the defence loadout, and air over it.</summary>
public static class DefenseChest
{
    /// <summary>The library loadout a defence chest holds by default.</summary>
    public const string Loadout = "defense";

    /// <summary>A chest at its frame's origin fronting <paramref name="facing"/>, holding <paramref name="items"/> or the default loadout, with air over it.</summary>
    public static Stamp Chest(Side facing, IReadOnlyList<ChestItem>? items = null) =>
        new([
            .. ChestBuilder.Recipe(BlockGeometry.Fronting(facing), items ?? SeedFolder.Loadout(Loadout)).Parts,
            new StampPart(LidPart, [new(0, 1, 0, Blocks.Air, 0)]),
        ]);

    /// <summary>The part name of the air over a chest.</summary>
    public const string LidPart = "lid";
}
