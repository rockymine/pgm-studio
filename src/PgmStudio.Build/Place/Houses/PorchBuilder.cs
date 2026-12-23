using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Houses;

/// <summary>Lays the porch of a house over the strip its walls gave up: a canopy, the posts under it and a rail.</summary>
public static class PorchBuilder
{
    private const int LongestSpan = 5;

    /// <summary>Lays the porch, or nothing where the walls gave no strip up.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        if (house.Deck is not { } deck || house.Style.Porch is not { } porch) return;
        var canopy = Canopy(house, deck, porch);
        foreach (var at in canopy.Plan.Cells().Where(at => !house.Body.Cells.Contains(at)))
            RoofBuilder.Lay(house, blocks, StampParts.Porch, house.Roof.CanopyColumn(canopy, at, porch.Canopy), deck);

        var ground = house.Storeys[0];
        var post = ground.Post ?? ground.Wall.At(ground.Wall.Extent - 1).Material;
        var posts = Posts(house, deck).ToHashSet();
        foreach (var at in posts)
            for (var y = house.FloorY + 1; y < canopy.At(at).Underside; y++) blocks.Put(StampParts.Porch, at, y, post, deck);

        if (porch.RailBlock <= 0) return;
        foreach (var at in Rail(house, deck).Where(at => !posts.Contains(at)))
            blocks.Set(StampParts.Porch, at, house.FloorY + 1, new BlockState(porch.RailBlock));
    }

    private static RoofField Canopy(HouseDesign house, BuildingPlan deck, PorchStyle porch)
    {
        var roof = house.Style.Roof;
        var seated = new RoofField(porch.Roof, deck.Bounds, roof.Overhang, 0, roof.Pitch, house.Front, porch.ClimbsInHalves(roof),
            deck.Wings[0].RidgeAlongX, house.Reflected);
        return seated.Raised(house.FloorY + house.DoorHeight + 2 - seated.Trough);
    }

    private static IEnumerable<Column> Posts(HouseDesign house, BuildingPlan deck)
    {
        var openSide = Frame.OfSide(deck.Bounds, house.Front);
        var run = deck.Bounds.Along(house.Front).Length - 1;
        var spans = Math.Max(1, (run + LongestSpan - 1) / LongestSpan);
        return Enumerable.Range(0, spans + 1).Select(index => openSide.ToMap(new Column(
            house.Front.Handed(house.Reflected, 0, run, (int)Math.Round((double)index * run / spans)), -1)));
    }

    private static IEnumerable<Column> Rail(HouseDesign house, BuildingPlan deck)
    {
        var againstHouse = deck.Bounds.Strip(house.Front.Opposite(), -1);
        return deck.Cells.Where(at => deck.Walls.Contains(at) && !againstHouse.Contains(at)
            && !house.Openings.Any(door => door.Wall.Facing == house.Front && door.Along.Contains(door.Wall.AlongX ? at.X : at.Z)));
    }
}
