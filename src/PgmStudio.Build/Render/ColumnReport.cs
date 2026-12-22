using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Build.Render;

/// <summary>Names every solid block of a column, from the highest down.</summary>
public static class ColumnReport
{
    public sealed record ColumnBlock(int Y, int Id, int Data, string Name);

    /// <summary>Reads a built region directory from disk and prints every requested column — the
    /// <c>RoundTrip</c> CLI's entry point.</summary>
    public static int Run(string regionDir, IReadOnlyList<(int X, int Z)> columns)
    {
        if (!Directory.Exists(regionDir)) { Console.Error.WriteLine($"no region dir: {regionDir}"); return 1; }
        var mcas = Directory.GetFiles(regionDir, "*.mca");
        if (mcas.Length == 0) { Console.Error.WriteLine($"no region files in {regionDir}"); return 1; }
        if (columns.Count == 0) { Console.Error.WriteLine("no columns requested"); return 1; }

        var byColumn = Render(mcas.SelectMany(AnvilRegion.ReadChunks), columns);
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

    /// <summary>The pure read: chunks in, one block list per requested column out (highest first), no file or
    /// console I/O. A column absent from the world entirely still gets an (empty) entry, so a caller can tell
    /// "asked for and found nothing" from "never asked".</summary>
    public static Dictionary<(int X, int Z), List<ColumnBlock>> Render(
        IEnumerable<AnvilRegion.Chunk> chunks, IReadOnlyList<(int X, int Z)> columns)
    {
        var wanted = new HashSet<(int X, int Z)>(columns);
        var result = wanted.ToDictionary(cell => cell, _ => new List<ColumnBlock>());
        foreach (var chunk in chunks)
            foreach (var block in AnvilRegion.Blocks(chunk))
                if (result.TryGetValue((block.X, block.Z), out var stack))
                    stack.Add(new ColumnBlock(block.Y, block.Id, block.Data, Blocks.Name(block.Id, block.Data)));

        foreach (var stack in result.Values) stack.Sort((left, right) => right.Y.CompareTo(left.Y));
        return result;
    }
}
