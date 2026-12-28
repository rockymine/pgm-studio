using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the floors of a house, the ground storey's as the top course of its plate.</summary>
public static class FloorBuilder
{
    /// <summary>Lays every floor, its border and its middle plate as parts of their own.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var at in house.Body.Cells.Except(house.Body.Walls))
            blocks.Reassign(house.Storeys[0].Style.FloorAt(house.Body.PlaceOf(at).Inset), at, house.FloorY);

        var shaft = WayUpBuilder.ShaftOf(house);
        foreach (var storey in house.Storeys.Skip(1))
            foreach (var at in storey.Plan.Cells.Except(storey.Plan.Walls).Where(at => at != shaft))
                blocks.Set(storey.Style.FloorAt(storey.Plan.PlaceOf(at).Inset), at, storey.FloorY);
    }
}
