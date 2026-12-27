using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>What the goals of a match are built of: monuments, cores, control points, and what is laid with them.</summary>
public static class GoalRecipes
{
    /// <summary>A goal's marker in the sky, a box of wool.</summary>
    public static Stamp Marker(MarkerSettings marker) =>
        new([StampPart.Of(StampParts.Marker, ObjectiveFootprint.Centred(0, 0, marker.Width, marker.Depth).Box(0, MarkerSeat.Size - 1).Blocks(), TeamColours.Dyed(Blocks.Wool, marker.Color))]);
}
