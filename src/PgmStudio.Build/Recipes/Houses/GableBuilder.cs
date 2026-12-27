using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the faces a pitched roof leaves open over the walls, and the window in each.</summary>
public static class GableBuilder
{
    /// <summary>Lays every gable face up to the roof over it, then cuts the windows.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        var topWall = house.TopWall;
        foreach (var roof in house.Roof.Wings)
            foreach (var at in roof.Walls.Cells().Where(house.TopStoreyOf(roof.Wing).Plan.Walls.Contains))
                for (var y = house.Roof.Wings.Where(wing => wing.Walls.Contains(at)).Max(wing => wing.WallTop) + 1; y < roof.Field.At(at).Underside; y++)
                    if (house.Style.Roof.Gable is { } gable) blocks.Put(StampParts.Gable, at, y, gable, house.Body);
                    else blocks.PutCourse(StampParts.Gable, at, y, topWall, topWall.Extent - 1, house.Body);

        var windows = house.Style.Roof.GableWindows;
        foreach (var roof in house.Roof.Wings)
            foreach (var seat in Seats(house, roof, windows)) WindowBuilder.Cut(blocks, StampParts.GableWindow, seat, windows, roof.WallTop);
    }

    private static IEnumerable<WindowSeat> Seats(HouseDesign house, WingRoof roof, WindowStyle windows)
    {
        if (windows.Form == WindowForm.None) yield break;
        var (width, height) = windows.Normalized();
        var sill = Math.Max(1, windows.Sill);
        var standing = house.TopStoreyOf(roof.Wing).Plan.Walls;
        foreach (var wall in new BuildingPlan(roof.Walls).Segments)
        {
            var run = wall.Seat;
            if (run.Length < width) continue;
            var start = wall.Facing.Handed(reflected: false, run.Min, run.Last, run.Min + (run.Length - width) / 2, width);
            var framed = Enumerable.Range(start - 1, width + 2).Select(cell => wall[cell]);
            if (framed.All(at => standing.Contains(at) && roof.WallTop + sill + height - 1 < roof.Field.At(at).Underside))
                yield return new WindowSeat(wall, start, width, sill, height);
        }
    }
}
