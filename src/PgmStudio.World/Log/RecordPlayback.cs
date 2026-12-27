using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.World;

/// <summary>Plays a build record back into blocks.</summary>
public static class RecordPlayback
{
    /// <summary>The blocks standing after the first <paramref name="through"/> steps, without biomes or tile entities.</summary>
    /// <param name="record">The build record.</param>
    /// <param name="through">How many steps are played, or null for all.</param>
    public static VoxelWorld Played(this WorldProvenance record, int? through = null)
    {
        var world = new VoxelWorld();
        foreach (var step in record.Steps.Take(through ?? record.Steps.Count))
        {
            foreach (var (cell, courses) in step.Removed.SelectMany(part => part.Columns))
                foreach (var y in courses.Courses()) world.SetBlock(cell.X, y, cell.Z, Blocks.Air, 0);
            foreach (var part in step.Laid.Concat(step.Coloured))
                if (part.Block is { } block)
                    foreach (var (cell, courses) in part.Columns)
                        foreach (var y in courses.Courses()) world.SetBlock(cell.X, y, cell.Z, block.Id, block.Data);
        }
        return world;
    }
}
