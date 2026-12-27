using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the ladder that runs through every storey of a house in one shaft.</summary>
public static class WayUpBuilder
{
    /// <summary>Lays the ladder from each storey up to the floor of the next.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        if (ShaftOf(house) is not { } shaft) return;
        var ladder = new BlockState(Blocks.Ladder, BlockGeometry.Fronting(house.Front.Opposite()));
        for (var y = house.FloorY + 1; y <= house.Storeys[^1].FloorY; y++) blocks.Set(StampParts.WayUp, shaft, y, ladder);
    }

    /// <summary>The column the ladder stands in, against the front wall clear of the doorways, or null for none.</summary>
    public static Column? ShaftOf(HouseDesign house)
    {
        if (house.FrontWallOf(house.Storeys[^1].Plan) is not { } wall) return null;
        var run = wall.BetweenCorners;
        int Handed(int fromLeft) => wall.Facing.Handed(reflected: false, run.Min, run.Last, fromLeft);
        var along = Handed(Math.Min(run.Min + 1, run.Last));
        if (house.Openings.Any(door => door.Wall == wall && Span.FromLast(door.Lo - 1, door.Along.Max).Contains(along)))
            along = Handed(Math.Max(run.Last - 1, run.Min));
        return wall[along].Toward(wall.Facing.Opposite());
    }
}
