using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.World;

/// <summary>Build record to blocks.</summary>
public static class RecordPlayback
{
    /// <summary>The blocks after <paramref name="through"/> steps, without biomes or chests; null plays all.</summary>
    public static VoxelWorld Played(this WorldProvenance record, int? through = null) =>
        new VoxelWorld().With(record.Steps.Take(through ?? record.Steps.Count).SelectMany(Written));

    private static IEnumerable<(BlockPlace At, int Id, int Data)> Written(BuildStep step) =>
        step.Removed.SelectMany(part => Places(part, (Blocks.Air, 0)))
            .Concat(step.Laid.Concat(step.Coloured).SelectMany(part => part.Block is { } block ? Places(part, block) : []));

    private static IEnumerable<(BlockPlace At, int Id, int Data)> Places(StepPart part, (int Id, int Data) block) =>
        from column in part.Columns
        from y in column.Value.Courses()
        select (new BlockPlace(column.Key.X, y, column.Key.Z), block.Id, block.Data);
}
