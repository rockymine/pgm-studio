using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Clears the inside of a house: every cell within its walls that no other part fills.</summary>
public static class InsideBuilder
{
    /// <summary>Lays air from the floor to the roof, or to the wall top where the roof is open.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var at in house.Body.Cells.Except(house.Body.Walls))
        {
            var walls = house.Body.Wings.Where(wing => wing.Rect.Contains(at)).Max(house.WallTopOf);
            var top = blocks.TopOf(at, walls);
            for (var y = house.FloorY + 1; y <= top; y++)
                if (blocks.IsClear(at, y)) blocks.Set(StampParts.Inside, at, y, BlockState.Air);
        }
    }
}
