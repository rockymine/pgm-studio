using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>The bedrock and the fill that close an underground section in.</summary>
public static class EnclosureRims
{
    /// <summary>Beside its hall, the ring and slab blocks that are no bedrock and the fill blocks that are air.</summary>
    public static (IReadOnlyList<BlockRead> Bare, IReadOnlyList<BlockRead> Open) Missing(VoxelWorld world, StatedEnclosure enclosure)
    {
        var slab = enclosure.Slab.Select(column => new BlockPlace(column.Key.X, column.Value, column.Key.Z));
        return (BlockRead.Among(world, Over(enclosure.Ring).Concat(slab), block => block.Id != Blocks.Bedrock),
            BlockRead.Among(world, Over(enclosure.Fill), block => block.IsAir));

        IEnumerable<BlockPlace> Over(IEnumerable<Column> columns) =>
            columns.SelectMany(column => enclosure.Hall.Courses().Select(y => new BlockPlace(column.X, y, column.Z)));
    }
}
