using PgmStudio.Build.Painting;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Houses;

/// <summary>Lays the posts of a house and the log ends run out past its corners between storeys.</summary>
public static class PostAndBeamBuilder
{
    /// <summary>Lays every post, then every beam end.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var (storey, at, course) in WallCells(house))
            if (storey.PostAt(at, course) is { } post) blocks.Put(StampParts.PostAndBeam, at, storey.FloorY + course, post, storey.Plan);

        var beams = house.Style.Beams;
        if (!beams.Any) return;
        foreach (var storey in house.Storeys.Skip(1))
            foreach (var corner in storey.Plan.Corners)
                foreach (var away in OutOf(storey.Plan, corner))
                    for (var step = 1; step <= beams.Reach; step++)
                        blocks.Set(StampParts.PostAndBeam, corner.Toward(away, step), storey.FloorY,
                            new BlockState(beams.Block, LogAxis.Turned(beams.Block, beams.Data, away.AlongX() ? LogAxis.AlongZ : LogAxis.AlongX)));
    }

    /// <summary>Every wall cell under the roof, with its course counted up from 1 at the floor.</summary>
    internal static IEnumerable<(HouseStorey Storey, Column At, int Course)> WallCells(HouseDesign house) =>
        from storey in house.Storeys
        from at in storey.Plan.Walls
        from course in Enumerable.Range(1, storey.Courses)
        where !house.Roof.Bases.TryGetValue(at, out var roof) || storey.FloorY + course < roof
        select (storey, at, course);

    private static IEnumerable<Side> OutOf(BuildingPlan plan, Column corner) =>
        [plan.Cells.Contains(corner.Toward(Side.West)) ? Side.East : Side.West, plan.Cells.Contains(corner.Toward(Side.North)) ? Side.South : Side.North];
}
