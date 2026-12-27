using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using fNbt;

namespace PgmStudio.Build.Recipes.Walls;

/// <summary>What an approach wall is laid from.</summary>
public static class WallRecipe
{
    /// <summary>An approach wall: bedrock in each column from its floor up to one level top.</summary>
    public static Stamp Build(WallSettings wall) =>
        new([StampPart.Of(StampParts.Wall, wall.Columns.SelectMany(column =>
            Enumerable.Range(column.Course, Math.Max(0, wall.Top + 1 - column.Course)).Select(y => new BlockPlace(column.At.X, y, column.At.Z))), Blocks.Bedrock)]);
}
