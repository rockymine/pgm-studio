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

namespace PgmStudio.Build.Recipes.Boulders;

/// <summary>Where a boulder stands, at the angle of the ground.</summary>
public static class BoulderSite
{
    /// <summary>A boulder at the angle of the ground where it was drawn, on the bed of any water or lava.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var boulder = (BoulderProp)piece.Settings!;
        var ground = site.Dressing.Context.GroundFor(boulder);
        var settings = new BoulderSettings(boulder.Style, boulder.Seed, SurfaceGradient.Rise(ground, boulder.X, boulder.Z));
        var built = BoulderRecipe.Build(settings);
        var foot = built.Foot;
        int Bed(Column column) => StandsAt(site, piece, ground, column);
        int? Lowest(Frame frame) => foot.Select(cell => frame.ToMap(cell)).Where(ground.ContainsKey).Select(cell => (int?)Bed(cell)).Min();

        var drawn = boulder.ToFrame();
        var over = ground.ContainsKey(drawn.Origin) && Lowest(drawn) is { } bedded ? Bed(drawn.Origin) - bedded : 0;
        return At(piece, (Lowest(piece.Placement.Frame) ?? Placer.NoGround) + over, settings) with { Built = built };
    }
}
