using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.ZoneWaters;

/// <summary>The water under the build areas, one layer at y 0.</summary>
public static class ZoneWaterRecipe
{
    /// <summary>The course the water lies on.</summary>
    public const int Course = 0;

    /// <summary>The piece of the water.</summary>
    public static readonly PieceId Piece = new(PieceKinds.ZoneWater, "build", 0);

    /// <summary>Still water on every column.</summary>
    public static Stamp Build(ZoneWaterSettings water) =>
        new([StampPart.Of(StampParts.Water, water.Columns.Select(cell => new BlockPlace(cell.X, 0, cell.Z)), Blocks.StationaryWater)]);
}
