using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>A built block that a sweep over the whole map asks about.</summary>
/// <param name="Top">Whether it is the highest block of its column.</param>
public readonly record struct SweptBlock(int X, int Y, int Z, int Id, int Data, bool Top)
{
    private static readonly BlockGroup Ice = BlockGroups.Named("ice")!;

    /// <summary>The bedrock, fluid, surfacing and ice of the recorded columns, with the top block of each.</summary>
    public static IReadOnlyList<SweptBlock> Of(Space space) => space.Once(nameof(SweptBlock), () =>
    {
        var swept = new List<SweptBlock>();
        var recorded = space.Record.Every.Select(entry => entry.Cell).ToHashSet();
        foreach (var (x, z, runs) in WorldColumns.Of(space.World!).Where(column => recorded.Contains((column.X, column.Z))).OrderBy(column => column.Z).ThenBy(column => column.X))
            foreach (var (highest, lowest, id, data) in runs)
            {
                var asked = id == Blocks.Bedrock || id is Blocks.Torch or Blocks.RedstoneTorch or Blocks.RedstoneTorchOff || Blocks.Is(id, BlockTag.Liquid) || Blocks.Is(id, data, BlockTag.Surfacing) || Ice.Holds(id, data);
                for (var y = highest; y >= lowest; y--)
                    if (asked || y == runs[0].YTopCourse) swept.Add(new(x, y, z, id, data, y == runs[0].YTopCourse));
            }
        return swept;
    });
}
