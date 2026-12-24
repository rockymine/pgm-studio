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
        public required IReadOnlyCollection<Column> UnpairedColumns { get; init; }

        /// <summary>The columns of the same shape made of other blocks.</summary>
        public required IReadOnlyCollection<Column> RepaintedColumns { get; init; }

        /// <summary>The columns that match their images.</summary>
        public required IReadOnlyCollection<Column> PairedColumns { get; init; }
    }

    /// <summary>Every column sorted by whether it matches its images, or null for a world without a block.</summary>
    public static Result? Read(VoxelWorld world, Fold fold)
    {
        var spans = new Dictionary<Column, CourseSet>();
        var made = new Dictionary<Column, ulong>();
        foreach (var (x, z, runs) in WorldColumns.Of(world))
        {
            var (courses, print) = (default(CourseSet), 0UL);
            foreach (var run in runs)
                for (var y = run.YBottom; y <= run.YTopCourse; y++)
                    (courses, print) = (courses.With(y), print ^ Fingerprint(y, run.BlockId, run.BlockData));
            (spans[(x, z)], made[(x, z)]) = (courses, print);
        }
        if (spans.Count == 0) return null;

        // Both empty is a match and not a skip: a column with nothing in it is correctly mirrored by a column
        // with nothing in it, and calling that unpaired would paint every margin as a fault.
        bool SameShape(Column a, Column b) => spans.GetValueOrDefault(a) == spans.GetValueOrDefault(b);

        // A column with nothing in it is made of nothing, and so is its image — the same reading SameShape
        // gives an empty pair, for the same reason.
        bool SameMaterial(Column a, Column b) =>
            made.GetValueOrDefault(a) == made.GetValueOrDefault(b);

        bool Pairs(Func<Column, Column, bool> same, Column cell)
        {
            for (var k = 1; k < fold.Order; k++)
                if (!same(cell, fold.ImageCell(cell.X, cell.Z, k))) return false;
            return true;
        }

        List<Column> paired = [], unpaired = [], repainted = [];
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
