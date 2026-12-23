using PgmStudio.Build.Houses;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>Builds a house, the same for a room and for a building.</summary>
public static class HouseRecipe
{
    /// <summary>The house round the middle column of its plan, its floor on course 0.</summary>
    public static Stamp Build(StatedHouse house) =>
        HouseStamper.Stamp(house).As(StampParts.House, house.Middle.Inverse(), -house.FloorY);
}
