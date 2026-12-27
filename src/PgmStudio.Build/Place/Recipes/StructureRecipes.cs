using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using fNbt;

namespace PgmStudio.Build;

/// <summary>What the structures of a match are built of, each facing north in its own frame.</summary>
public static class StructureRecipes
{
    /// <summary>A flag's standing banner, turned to its yaw.</summary>
    public static Stamp Banner(BannerSettings banner) =>
        new([new StampPart(StampParts.Banner, [new LaidBlock(0, 0, 0, Blocks.StandingBanner, BlockGeometry.Standing(banner.Yaw ?? 0))],
        [
            new NbtCompound
            {
                new NbtString("id", "Banner"), new NbtInt("x", 0), new NbtInt("y", 0), new NbtInt("z", 0),
                new NbtInt("Base", WoolColors.DyeDamageOf(banner.Color)), new NbtList("Patterns", NbtTagType.Compound),
            },
        ])]);
}
