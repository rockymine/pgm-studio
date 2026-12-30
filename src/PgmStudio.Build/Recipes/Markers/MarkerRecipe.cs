using PgmStudio.Build.Place;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Markers;

/// <summary>What a goal's marker in the sky is laid from.</summary>
public static class MarkerRecipe
{
    /// <summary>A goal's marker in the sky, a box of wool.</summary>
    public static Stamp Build(MarkerSettings marker) =>
        marker.Form is { } form ? form.Build(StampParts.Marker, fromGround: true) : new([StampPart.Of(StampParts.Marker, ObjectiveFootprint.Centred(0, 0, marker.Width, marker.Depth).Box(0, MarkerSeat.Size - 1).Blocks(), TeamColours.Dyed(Blocks.Wool, marker.Color))]);
}
