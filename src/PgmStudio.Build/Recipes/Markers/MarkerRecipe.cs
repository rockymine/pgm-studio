using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Markers;

/// <summary>What a goal's marker in the sky is laid from.</summary>
public static class MarkerRecipe
{
    /// <summary>A goal's marker in the sky, in the wool of its colour.</summary>
    public static Stamp Build(MarkerSettings marker) =>
        marker.Form is { } form ? form.Build(StampParts.Marker, fromGround: true)
            : StandardForms.Laid(StandardForms.Marker(marker.Width, marker.Depth), TeamColours.Dyed(Blocks.Wool, marker.Color));
}
