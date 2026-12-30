using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.FlagPosts;

/// <summary>What a flag's post is laid from.</summary>
public static class FlagPostRecipe
{
    /// <summary>A flag's standing banner, turned to its yaw.</summary>
    public static Stamp Build(BannerSettings banner)
    {
        var cloth = BlockTiles.Banner(0, 0, 0, banner.Color, banner.Patterns ?? []);
        if (banner.Mirrored) BlockTiles.Turn(cloth, Turn.FlipX);
        return new([new StampPart(StampParts.Banner, [new LaidBlock(0, 0, 0, Blocks.StandingBanner, BlockGeometry.Standing(banner.Yaw ?? 0))], [cloth])]);
    }
}
