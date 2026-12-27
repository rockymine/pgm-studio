using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>One cell of a wall.</summary>
/// <param name="Storey">The storey it belongs to.</param>
/// <param name="At">Its column.</param>
/// <param name="Course">Its course, counted from 1 over the storey's floor.</param>
internal readonly record struct WallCell(HouseStorey Storey, Column At, int Course);

/// <summary>Lays the posts of a house and the log ends run out past its corners between storeys.</summary>
public static class PostAndBeamBuilder
{
    /// <summary>Lays every post, then every beam end.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var (storey, at, course) in WallCells(house))
            if (storey.PostAt(at, course) is { } post) blocks.Put(storey.IsCorner(at) ? StampParts.Post : StampParts.Bay, at, storey.FloorY + course, post, storey.Plan);

        var beams = house.Style.Beams;
        if (!beams.Any) return;
        foreach (var storey in house.Storeys.Skip(1))
            foreach (var corner in storey.Plan.Corners)
                foreach (var away in OutOf(storey.Plan, corner))
                    for (var step = 1; step <= beams.Reach; step++)
                        blocks.Set(StampParts.Beam, corner.Toward(away, step), storey.FloorY,
                            new BlockState(Blocks.Log, BlockGeometry.Log(Blocks.Log, 0, away)));
    }

    /// <summary>Every wall cell under the roof, with its course counted up from 1 at the floor.</summary>
    internal static IEnumerable<WallCell> WallCells(HouseDesign house) =>
        from storey in house.Storeys
        from at in storey.Plan.Walls
        from course in Enumerable.Range(1, storey.Courses)
        where !house.Roof.Bases.TryGetValue(at, out var roof) || storey.FloorY + course < roof
        select new WallCell(storey, at, course);

    private static IEnumerable<Side> OutOf(BuildingPlan plan, Column corner) =>
        [plan.Cells.Contains(corner.Toward(Side.West)) ? Side.East : Side.West, plan.Cells.Contains(corner.Toward(Side.North)) ? Side.South : Side.North];
}
