using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Render;

/// <summary>Compares a built board with the images its symmetry gives it, column by column, for shape and then for material.</summary>
public static class MirrorReport
{
    /// <summary>The picture and the counts behind it.</summary>
    /// <param name="Pixels">The picture, one pixel a column.</param>
    /// <param name="BlocksWide">Its width in blocks.</param>
    /// <param name="BlocksHigh">Its depth in blocks.</param>
    /// <param name="Columns">How many columns hold a block.</param>
    /// <param name="Unpaired">Columns whose solid spans differ from those of their images.</param>
    /// <param name="Repainted">Columns of the same shape made of other blocks.</param>
    public sealed record Result(byte[] Pixels, int BlocksWide, int BlocksHigh, int Columns, int Unpaired,
                                int Repainted);

    private const int Void = 0x0E0E12, PairedLow = 0x23252B, PairedHigh = 0x8E9199;
    private const int Unpaired = 0xE0483C, Repainted = 0xE8A33D, Axis = 0x4FC3F7;

    /// <summary>The picture with its legend, or null for a world without a block.</summary>
    public static byte[]? Png(VoxelWorld world, int scale, Fold fold)
        => Emit(AnvilRegion.FromWorld(world), null, scale, fold);

    public static int Run(VoxelWorld world, string outPng, int scale, Fold fold)
        => Emit(AnvilRegion.FromWorld(world), outPng, scale, fold) is null ? 1 : 0;

    /// <summary>Read a built region directory from disk and write the picture.</summary>
    public static int Run(string regionDir, string outPng, int scale, Fold fold)
    {
        if (!Directory.Exists(regionDir)) { Console.Error.WriteLine($"no region dir: {regionDir}"); return 1; }
        var mcas = Directory.GetFiles(regionDir, "*.mca");
        if (mcas.Length == 0) { Console.Error.WriteLine($"no region files in {regionDir}"); return 1; }
        return Emit(mcas.SelectMany(AnvilRegion.ReadChunks), outPng, scale, fold) is null ? 1 : 0;
    }

    private static byte[]? Emit(IEnumerable<AnvilRegion.Chunk> chunks, string? outPng, int scale, Fold fold)
    {
        var result = Render(chunks, fold);
        if (result is null) { if (outPng is not null) Console.Error.WriteLine("no columns decoded"); return null; }

        var scaled = Raster.Upscale(result.Pixels, result.BlocksWide, result.BlocksHigh, scale);
        List<Legend.Entry> entries =
        [
            new("MIRRORED (SHADED BY HEIGHT)", PairedHigh),
            new("NOT MIRRORED", Unpaired),
            new("MIRRORED, PAINTED DIFFERENTLY", Repainted),
            new("SYMMETRY CENTRE", Axis),
            new("VOID", Void),
        ];
        var verdict = (result.Unpaired, result.Repainted) switch
        {
            (0, 0) => $"{result.Columns} COLUMNS, ALL MIRRORED",
            (0, var painted) => $"{result.Columns} COLUMNS MIRRORED, {painted} PAINTED DIFFERENTLY",
            (var shape, 0) => $"{shape} OF {result.Columns} COLUMNS NOT MIRRORED",
            var (shape, painted) => $"{shape} OF {result.Columns} COLUMNS NOT MIRRORED, {painted} PAINTED DIFFERENTLY",
        };
        var withLegend = Legend.AppendBelow(scaled, result.BlocksWide * scale, result.BlocksHigh * scale, entries,
            out var legendHeight,
            scaleLabel: $"SCALE: 1 BLOCK = {scale} PX - {result.BlocksWide} X {result.BlocksHigh} BLOCKS" +
                        $"  -  {fold.Mode.Word().ToUpperInvariant()} ABOUT ({fold.CenterX:0.#}, {fold.CenterZ:0.#})  -  {verdict}");
        var png = PngWriter.Encode(result.BlocksWide * scale, legendHeight, withLegend);
        if (outPng is null) return png;
        File.WriteAllBytes(outPng, png);
        Console.WriteLine($"  wrote {outPng} ({result.BlocksWide * scale}x{legendHeight} px, {scale} px/block), "
                        + $"{verdict.ToLowerInvariant()}");
        return png;
    }

    /// <summary>The picture and the counts, or null for chunks without a block.</summary>
    public static Result? Render(IEnumerable<AnvilRegion.Chunk> chunks, Fold fold)
    {
        var spans = new Dictionary<(int X, int Z), ulong[]>();
        var top = new Dictionary<(int X, int Z), int>();
        var made = new Dictionary<(int X, int Z), ulong>();
        foreach (var chunk in chunks)
        {
            int baseX = chunk.ChunkX * 16, baseZ = chunk.ChunkZ * 16;
            foreach (var (sectionY, ids, data) in AnvilRegion.Sections(chunk))
                for (var index = 0; index < 4096; index++)
                {
                    if (ids[index] == 0) continue;
                    var cell = (baseX + (index & 15), baseZ + ((index >> 4) & 15));
                    var y = sectionY * 16 + (index >> 8);
                    if (!spans.TryGetValue(cell, out var bits)) spans[cell] = bits = new ulong[4];
                    bits[y >> 6] |= 1UL << (y & 63);
                    if (!top.TryGetValue(cell, out var have) || y > have) top[cell] = y;
                    made[cell] = made.GetValueOrDefault(cell) ^ Fingerprint(y, ids[index], data[index]);
                }
        }
        if (spans.Count == 0) return null;

        // Both empty is a match and not a skip: a column with nothing in it is correctly mirrored by a column
        // with nothing in it, and calling that unpaired would paint every margin as a fault.
        bool SameShape((int X, int Z) a, (int X, int Z) b)
        {
            var hasA = spans.TryGetValue(a, out var left);
            var hasB = spans.TryGetValue(b, out var right);
            if (!hasA || !hasB) return hasA == hasB;
            return left![0] == right![0] && left[1] == right[1] && left[2] == right[2] && left[3] == right[3];
        }

        // A column with nothing in it is made of nothing, and so is its image — the same reading SameShape
        // gives an empty pair, for the same reason.
        bool SameMaterial((int X, int Z) a, (int X, int Z) b) =>
            made.GetValueOrDefault(a) == made.GetValueOrDefault(b);

        bool Pairs(Func<(int X, int Z), (int X, int Z), bool> same, (int X, int Z) cell)
        {
            for (var k = 1; k < fold.Order; k++)
                if (!same(cell, fold.ImageCell(cell.X, cell.Z, k))) return false;
            return true;
        }

        var extent = ColumnRect.Around(spans.Keys);
        int minX = extent.MinX, maxX = extent.MaxX - 1, minZ = extent.MinZ, maxZ = extent.MaxZ - 1;
        int blocksWide = extent.Width, blocksHigh = extent.Depth;

        var heights = top.Values.ToList();
        int lowest = heights.Min(), highest = heights.Max();
        var span = Math.Max(1, highest - lowest);

        var pixels = new byte[blocksWide * blocksHigh * 3];
        int unpaired = 0, repainted = 0;
        for (var row = 0; row < blocksHigh; row++)
            for (var col = 0; col < blocksWide; col++)
            {
                var cell = (minX + col, minZ + row);
                if (!top.TryGetValue(cell, out var height)) { Raster.Set(pixels, blocksWide, col, row, Void); continue; }

                if (!Pairs(SameShape, cell))
                {
                    unpaired++;
                    Raster.Set(pixels, blocksWide, col, row, Unpaired);
                    continue;
                }
                // Material is asked only of a column that stands where its image stands: the finish of a
                // column with no partner is not a second fault, it is the same one seen again.
                if (!Pairs(SameMaterial, cell))
                {
                    repainted++;
                    Raster.Set(pixels, blocksWide, col, row, Repainted);
                    continue;
                }
                Raster.Set(pixels, blocksWide, col, row,
                           Raster.Lerp(PairedLow, PairedHigh, (height - lowest) / (double)span));
            }

        DrawCentre(pixels, blocksWide, blocksHigh, minX, minZ, fold);
        return new Result(pixels, blocksWide, blocksHigh, spans.Count, unpaired, repainted);
    }

    private static ulong Fingerprint(int y, int blockId, int blockData)
    {
        var material = Blocks.Is(blockId, BlockTag.Dyed) ? blockId : (blockId << 4) | (blockData & 15);
        var mixed = ((ulong)(uint)y << 32) ^ (uint)material;
        mixed = (mixed ^ (mixed >> 33)) * 0xFF51AFD7ED558CCDUL;
        mixed = (mixed ^ (mixed >> 33)) * 0xC4CEB9FE1A85EC53UL;
        return mixed ^ (mixed >> 33);
    }

    /// <summary>Mark where the turn happens, because "one block off" is only readable against the thing it is
    /// off from. A mirror mode has an axis and gets the line; a rotation has only a point and gets a
    /// crosshair — drawing a line for it would name an axis the board does not turn about.</summary>
    private static void DrawCentre(byte[] pixels, int blocksWide, int blocksHigh, int minX, int minZ,
                                   Fold fold)
    {
        void Mark(int col, int row)
        {
            if (col >= 0 && col < blocksWide && row >= 0 && row < blocksHigh)
                Raster.Over(pixels, blocksWide, col, row, Axis, 0.75);
        }

        int centreCol = (int)Math.Floor(fold.CenterX) - minX, centreRow = (int)Math.Floor(fold.CenterZ) - minZ;
        switch (fold.Mode)
        {
            case FoldMode.MirrorX:
                for (var row = 0; row < blocksHigh; row++) Mark(centreCol, row);
                break;
            case FoldMode.MirrorZ:
                for (var col = 0; col < blocksWide; col++) Mark(col, centreRow);
                break;
            case FoldMode.MirrorD1:
            case FoldMode.MirrorD2:
                var down = fold.Mode == FoldMode.MirrorD1 ? 1 : -1;
                for (var step = -blocksWide; step < blocksWide; step++) Mark(centreCol + step, centreRow + step * down);
                break;
            default:                                    // rot_90 / rot_180 / none — a point, not an axis
                for (var step = -4; step <= 4; step++) { Mark(centreCol + step, centreRow); Mark(centreCol, centreRow + step); }
                break;
        }
    }
}
