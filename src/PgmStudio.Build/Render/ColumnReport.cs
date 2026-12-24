using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Build.Render;

/// <summary>Names every solid block of a column, from the highest down.</summary>
public static class ColumnReport
{
    public sealed record ColumnBlock(int Y, int Id, int Data, string Name);

    /// <summary>Reads a built region directory from disk and prints every requested column.</summary>
    public static int Run(string regionDir, IReadOnlyList<Column> columns)
    {
        if (!Directory.Exists(regionDir)) { Console.Error.WriteLine($"no region dir: {regionDir}"); return 1; }
        var mcas = Directory.GetFiles(regionDir, "*.mca");
        if (mcas.Length == 0) { Console.Error.WriteLine($"no region files in {regionDir}"); return 1; }
        if (columns.Count == 0) { Console.Error.WriteLine("no columns requested"); return 1; }

        var byColumn = Render(VoxelWorld.Of(mcas.SelectMany(AnvilRegion.ReadChunks)), columns);
        foreach (var cell in columns)
        {
            var stack = byColumn[cell];
            Console.WriteLine($"=== column ({cell.X}, {cell.Z}) — {stack.Count} solid block(s) ===");
            if (stack.Count == 0) { Console.WriteLine("  (void — no block recorded at any height)"); continue; }
            foreach (var block in stack)
                Console.WriteLine($"  y{block.Y,3}  {block.Id,4}:{block.Data,-2}  {block.Name}");
        }
        return 0;
    }

    /// <summary>One list of blocks per requested column, highest first, empty for a column the world does not hold.</summary>
    public static Dictionary<Column, List<ColumnBlock>> Render(VoxelWorld world, IReadOnlyList<Column> columns) =>
        columns.Distinct().ToDictionary(cell => cell, cell => BlockRead
            .Among(world, Enumerable.Range(0, VoxelWorld.MaxHeight).Reverse().Select(y => new BlockPlace(cell.X, y, cell.Z)), block => !block.IsAir)
            .Select(block => new ColumnBlock(block.At.Y, block.Id, block.Data, Blocks.Name(block.Id, block.Data))).ToList());
}
