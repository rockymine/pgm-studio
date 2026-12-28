using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the log ends run out past the corners of a house between two storeys.</summary>
public static class BeamBuilder
{
    /// <summary>Lays both beam ends of every corner on every seam.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var storey in house.Storeys.Skip(1))
            foreach (var corner in storey.Plan.Corners)
                foreach (var away in OutOf(storey.Plan, corner))
                    for (var step = 1; step <= house.Style.Beams; step++)
                        blocks.Set(StampParts.Beam, corner.Toward(away, step), storey.FloorY, HouseOak.Beam(away));
    }

    private static IEnumerable<Side> OutOf(BuildingPlan plan, Column corner) =>
        [plan.Cells.Contains(corner.Toward(Side.West)) ? Side.East : Side.West, plan.Cells.Contains(corner.Toward(Side.North)) ? Side.South : Side.North];
}
