using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Lays the walls of a house, storey by storey, between its posts and up to its roof.</summary>
public static class WallBuilder
{
    /// <summary>Lays every wall, each storey counted up from its own floor.</summary>
    public static void Lay(HouseDesign house, HouseBlocks blocks)
    {
        foreach (var (storey, at, course) in PostAndBeamBuilder.WallCells(house))
        {
            if (storey.PostAt(at, course) is not null) continue;
            var y = storey.FloorY + course;
            if (storey.Style.IsHead(course)) blocks.Put(StampParts.Head, at, y, storey.Style.Head!, storey.Plan);
            else blocks.PutCourse(StampParts.Wall, at, y, storey.Wall, course - 1, storey.Plan);
        }
    }
}
