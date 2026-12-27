using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the floors of a house: the zones over the plate, and the deck of every storey above the ground.</summary>
public static class FloorBuilder
{
    /// <summary>Lays every floor; inside the walls the ground course is floor in the record.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        var ground = house.Style.Foundation.Surface;
        foreach (var at in house.Body.Cells.Except(house.Body.Walls))
        {
            var ring = house.Body.PlaceOf(at).Ring;
            if (ground.At(ring) is { } surface) blocks.Put(ground.PartAt(ring), at, house.FloorY, surface, house.Body);
            else blocks.Reassign(StampParts.Floor, at, house.FloorY);
        }

        var shaft = WayUpBuilder.ShaftOf(house);
        foreach (var storey in house.Storeys.Skip(1))
            foreach (var at in storey.Plan.Cells.Except(storey.Plan.Walls).Where(at => at != shaft))
            {
                var (surface, ring) = (storey.Style.Surface ?? FloorSurface.Plain, storey.Plan.PlaceOf(at).Ring);
                blocks.Put(surface.PartAt(ring), at, storey.FloorY, surface.At(ring) ?? storey.Style.Deck!, storey.Plan);
            }
    }
}
