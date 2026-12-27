using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Builds a house, the same for a room and for a building.</summary>
public static class HouseRecipe
{
    /// <summary>The foundation where one is stated and the house, the floor on course 0.</summary>
    public static Stamp Build(HouseSettings stated) => new(
    [
        .. stated.Opened.Count > 0 ? [StampPart.Of(StampParts.Opened, stated.Opened, Blocks.Air)] : Array.Empty<StampPart>(),
        .. stated.Foundation is { } foundation ? [StampPart.Of(StampParts.Foundation, foundation, Blocks.Stone)] : Array.Empty<StampPart>(),
        .. stated.House is { } house ? Build(house).Parts : [],
    ]);

    /// <summary>The house round the middle column of its plan, its floor on course 0.</summary>
    public static Stamp Build(StatedHouse house) =>
        HouseStamper.Stamp(house).As(StampParts.House, house.Middle.Inverse(), -house.FloorY);
}
