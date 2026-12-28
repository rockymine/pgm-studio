using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the walls of a house and the posts in them, storey by storey up to its roof.</summary>
public static class WallBuilder
{
    /// <summary>Lays every wall and post, each storey counted up from its own floor.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var storey in house.Storeys)
            foreach (var at in storey.Plan.Walls)
                for (var course = 1; course <= storey.Courses; course++)
                {
                    var y = storey.FloorY + course;
                    if (house.Roof.Bases.TryGetValue(at, out var roof) && y >= roof) break;
                    if (storey.PartAt(at, course) is { } part) blocks.Set(part, at, y, part is StampParts.Post or StampParts.Bay ? HouseOak.Post : HouseOak.Plank);
                }
    }
}
