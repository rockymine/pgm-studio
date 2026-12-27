using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays what a house stands on: the plate downward from the course players walk on, and the footing round it.</summary>
public static class FoundationBuilder
{
    /// <summary>Lays the foundation under the whole ground, porch included.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        var (ground, foundation) = (house.Ground, house.Style.Foundation);
        if (foundation.Footing is { } footing)
            foreach (var at in ground.Around) blocks.Put(StampParts.Foundation, at, house.FloorY, footing, ground);
        foreach (var at in ground.Cells)
            for (var step = 0; step < foundation.Depth; step++)
                blocks.PutCourse(StampParts.Foundation, at, house.FloorY - step, foundation.Plate, step, ground);
    }
}
