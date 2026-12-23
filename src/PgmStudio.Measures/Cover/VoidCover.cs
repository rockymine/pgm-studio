using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>The bottom course of the world read against the ground over it: PGM takes a column with air there as void.</summary>
public static class VoidCover
{
    /// <summary>Every column with ground of any layer, whoever the layer belongs to.</summary>
    public static Columns Land(IReadOnlyList<StatedLayer> layers) => Columns.Of(layers.SelectMany(layer => layer.Lowest.Keys));

    /// <summary>The patches of columns that hold bedrock from the bottom of the world and no other block.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="besides">The columns left out.</param>
    public static IReadOnlyList<Columns> BareBedrock(VoxelWorld world, IReadOnlySet<Column> besides) =>
    [
        .. Columns.Of(WorldColumns.Of(world)
            .Where(column => column.Runs[^1].YBottom == 0 && column.Runs.All(run => run.BlockId == Blocks.Bedrock))
            .Select(column => new Column(column.X, column.Z)).Where(column => !besides.Contains(column))).Components(),
    ];

    /// <summary>For each layer of the ground, its lowest blocks that stand over void; a column under the roof of an underground section is left out.</summary>
    public static IReadOnlyList<(StatedLayer Layer, IReadOnlyList<BlockPlace> OverVoid)> Unmarked(VoxelWorld world, StatedLayout stated)
    {
        var roofed = (stated.Enclosures ?? []).SelectMany(enclosure => enclosure.Slab.Keys).ToHashSet();
        var ground = (stated.Layers ?? []).Where(layer => !layer.OfAPiece).ToList();
        var lowest = ground.SelectMany(layer => layer.Lowest.Select(column => (Layer: layer, Column: column.Key, Course: column.Value)))
            .Where(at => !roofed.Contains(at.Column)).GroupBy(at => at.Column).Select(column => column.MinBy(at => at.Course))
            .Where(at => BlockRead.Of(world, at.Column.X, 0, at.Column.Z).IsAir).ToLookup(at => at.Layer.Name);
        return [.. ground.OrderBy(layer => layer.Name, StringComparer.Ordinal).Select(layer => (layer, (IReadOnlyList<BlockPlace>)
            [.. lowest[layer.Name].OrderBy(at => at.Column).Select(at => new BlockPlace(at.Column.X, at.Course, at.Column.Z))]))];
    }
}
