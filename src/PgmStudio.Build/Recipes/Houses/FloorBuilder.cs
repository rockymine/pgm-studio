using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the floors of a house: the zones over the plate, and the deck of every storey above the ground.</summary>
public static class FloorBuilder
{
    /// <summary>Lays every floor; inside the walls the ground course is floor in the record.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var at in house.Body.Cells)
            if (house.Style.Foundation.Surface.At(house.Body.PlaceOf(at).Ring) is { } surface)
                blocks.Put(StampParts.Floor, at, house.FloorY, surface, house.Body);
        foreach (var at in house.Body.Cells.Except(house.Body.Walls)) blocks.Reassign(StampParts.Floor, at, house.FloorY);

        var shaft = WayUpBuilder.ShaftOf(house);
        foreach (var storey in house.Storeys.Skip(1))
            foreach (var at in storey.Plan.Cells.Except(storey.Plan.Walls).Where(at => at != shaft))
                blocks.Put(StampParts.Floor, at, storey.FloorY, storey.Style.Surface?.At(storey.Plan.PlaceOf(at).Ring) ?? storey.Style.Deck!, storey.Plan);
    }
}
