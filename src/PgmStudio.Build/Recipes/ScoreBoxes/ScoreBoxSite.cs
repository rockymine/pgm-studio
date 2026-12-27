using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.ScoreBoxes;

/// <summary>What stands round a score box.</summary>
public static class ScoreBoxSite
{
    /// <summary>The wall that stands round a score box.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var score = (ScoreBoxIntent)piece.Settings!;
        var frame = piece.Placement.Frame;
        var along = frame.ToLocal(score.Box.Footprint);
        var size = new BlockSize(along.Width, score.Box.Height, along.Depth);
        bool Stands(BlockPlace at)
        {
            var (x, z) = frame.ToMap((at.X, at.Z));
            return !BlockRead.Of(site.World, x, score.Box.MinY + at.Y, z).IsAir;
        }
        return new(new ScoreBoxSettings(size, TeamColours.SlugOf(score.Team, site.Map.Intent.Teams), ScoreBoxRecipe.Reach(size).Where(Stands).ToHashSet()));
    }
}
