using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>How far a subject reaches in space, read off the blocks the record says it owns.</summary>
public static class Extent
{
    /// <summary>The smallest box holding every block of the subject, or null where it owns none.</summary>
    public static BlockCuboid? Box(WorldProvenance record, Subject subject)
    {
        var blocks = subject.BlocksIn(record);
        if (blocks.Count == 0) return null;
        return BlockCuboid.FromLast(blocks.Keys.Min(cell => cell.X), blocks.Values.Min(courses => courses.Lowest),
            blocks.Keys.Min(cell => cell.Z), blocks.Keys.Max(cell => cell.X), blocks.Values.Max(courses => courses.Highest),
            blocks.Keys.Max(cell => cell.Z));
    }
}
