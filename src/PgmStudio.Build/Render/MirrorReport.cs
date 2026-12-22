using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Render;

/// <summary>Compares a built board with the images its symmetry gives it, column by column, for shape and then for material.</summary>
public static class MirrorReport
{
    /// <summary>The columns of a board by whether they match their images.</summary>
    /// <param name="Columns">How many columns hold a block.</param>
    /// <param name="Unpaired">Columns whose solid spans differ from those of their images.</param>
    /// <param name="Repainted">Columns of the same shape made of other blocks.</param>
    public sealed record Result(int Columns, int Unpaired, int Repainted)
    {
        /// <summary>The columns whose solid spans differ from those of their images.</summary>
        public required IReadOnlyCollection<(int X, int Z)> UnpairedColumns { get; init; }

        /// <summary>The columns of the same shape made of other blocks.</summary>
        public required IReadOnlyCollection<(int X, int Z)> RepaintedColumns { get; init; }

        /// <summary>The columns that match their images.</summary>
        public required IReadOnlyCollection<(int X, int Z)> PairedColumns { get; init; }
    }

    /// <summary>Every column sorted by whether it matches its images, or null for chunks without a block.</summary>
    public static Result? Read(IEnumerable<AnvilRegion.Chunk> chunks, Fold fold)
    {
        var spans = new Dictionary<(int X, int Z), ulong[]>();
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

        List<(int X, int Z)> paired = [], unpaired = [], repainted = [];
        foreach (var cell in spans.Keys.Order())
        {
            if (!Pairs(SameShape, cell)) unpaired.Add(cell);
            else if (!Pairs(SameMaterial, cell)) repainted.Add(cell);
            else paired.Add(cell);
        }

        return new Result(spans.Count, unpaired.Count, repainted.Count)
        {
            PairedColumns = paired, UnpairedColumns = unpaired, RepaintedColumns = repainted,
        };
    }

    private static ulong Fingerprint(int y, int blockId, int blockData)
    {
        var material = Blocks.Is(blockId, BlockTag.Dyed) ? blockId : (blockId << 4) | (blockData & 15);
        var mixed = ((ulong)(uint)y << 32) ^ (uint)material;
        mixed = (mixed ^ (mixed >> 33)) * 0xFF51AFD7ED558CCDUL;
        mixed = (mixed ^ (mixed >> 33)) * 0xC4CEB9FE1A85EC53UL;
        return mixed ^ (mixed >> 33);
    }
}
