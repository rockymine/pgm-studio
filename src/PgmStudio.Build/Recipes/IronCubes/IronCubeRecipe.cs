using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using fNbt;

namespace PgmStudio.Build.Recipes.IronCubes;

/// <summary>What a cube of iron is laid from.</summary>
public static class IronCubeRecipe
{
    /// <summary>A cube of iron.</summary>
    public static Stamp Build(CubeSettings cube) =>
        new([StampPart.Of(StampParts.Cube, ObjectiveFootprint.Centred(0, 0, cube.Size, cube.Size).Box(0, cube.Size - 1).Blocks(), Blocks.IronBlock)]);
}
