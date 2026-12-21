using fNbt;
using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Stamping;

/// <summary>
/// Stands a flag's banner at a post. PGM loads a flag only where a banner stands at its starting post, and
/// copies that banner's colour, patterns and facing into the flag players carry (<c>docs/pgm/flags.md</c> §2),
/// so a post with no banner is a map that does not load. The banner stands on the ground the world build solved
/// under the post's column, the course a player walks on.
/// </summary>
public static class FlagStamper
{

    /// <summary>A standing banner of <paramref name="color"/> turned to <paramref name="yaw"/>, south where none is stated.</summary>
    public static Stamp Banner(string color, double? yaw) =>
        new([new StampPart(StampParts.Banner, [new LaidBlock(0, 0, 0, Blocks.StandingBanner, Rotation(yaw))], [Banner(0, 0, 0, color)])]);

    /// <summary>A standing banner's data value for a yaw: sixteenths of a turn from south, clockwise.</summary>
    public static int Rotation(double? yaw) => (int)Math.Round(((yaw ?? 0) % 360 + 360) % 360 / 22.5) % 16;

    /// <summary>A plain banner tile entity whose base is the dye nearest <paramref name="color"/>.</summary>
    public static NbtCompound Banner(int x, int y, int z, string color) =>
        new()
        {
            new NbtString("id", "Banner"),
            new NbtInt("x", x),
            new NbtInt("y", y),
            new NbtInt("z", z),
            new NbtInt("Base", WoolColors.DyeDamageOf(color)),
            new NbtList("Patterns", NbtTagType.Compound),
        };
}
