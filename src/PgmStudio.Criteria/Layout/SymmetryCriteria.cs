using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criterion that the built blocks fold onto their symmetry image.</summary>
public static class SymmetryCriteria
{
    /// <summary>No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.</summary>
    public static readonly Criterion SymmetryHeld = Criterion.Complaint("symmetryHeld",
        "No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.", null, null, new Limit(nameof(Patch), Patch, "columns"));

    /// <summary>Every symmetry criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SymmetryHeld];

    /// <summary>The fewest touching columns that differ from their image for the patch to be a fault.</summary>
    public const int Patch = 9;

    /// <summary>Every patch of columns that breaks the fold, listing each column's lowest differing block.</summary>
    public static IReadOnlyList<Judgement> Judge(VoxelWorld world, WorldProvenance record, SymmetryFrame? frame)
    {
        if (frame is null || Symmetry.Order(frame.Mode) == 1) return [];
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var (cell, claim) in record.Every)
            if (claim.Courses is { IsEmpty: false } courses)
                tops[cell] = Math.Max(tops.GetValueOrDefault(cell, -1), courses.Highest);
        var broken = new Dictionary<(int X, int Z), int>();
        var seen = new HashSet<((int X, int Z), (int X, int Z))>();
        foreach (var start in tops.Keys)
        {
            var image = Symmetry.Cell(start.X, start.Z, frame.Mode, frame.CenterX, frame.CenterZ, 1);
            var cell = Symmetry.Order(frame.Mode) == 2 && !Before(start, image) ? image : start;
            if (cell == start) image = Symmetry.Cell(cell.X, cell.Z, frame.Mode, frame.CenterX, frame.CenterZ, 1);
            else image = start;
            if (image == cell || !seen.Add((cell, image))) continue;
            var highest = Math.Max(tops.GetValueOrDefault(cell, -1), tops.GetValueOrDefault(image, -1));
            for (var y = 0; y <= highest; y++)
                if (Form(world.GetBlock(cell.X, y, cell.Z).Id) != Form(world.GetBlock(image.X, y, image.Z).Id)
                    && !Designed(record, cell, y) && !Designed(record, image, y))
                {
                    broken[cell] = y;
                    break;
                }
        }
        return
        [
            .. Columns.Of(broken.Keys.Select(cell => (Column)cell)).Components().Where(patch => patch.Count >= Patch)
                .Select(patch => SymmetryHeld.Fails(Owner(record, patch, broken),
                    [.. patch.Select(cell => (cell.X, broken[cell], cell.Z))])),
        ];
    }

    private static int Form(int id) => id == Blocks.Air ? 0 : BlockRoles.IsLiquid(id) ? 1 : 2;

    private static bool Designed(WorldProvenance record, (int X, int Z) cell, int y) =>
        record.ClaimAt(cell.X, y, cell.Z)?.Owner?.Kind is PieceKinds.Observer or PieceKinds.Flora;

    private static string Owner(WorldProvenance record, Columns patch, Dictionary<(int X, int Z), int> broken) =>
        patch.Select(cell => record.ClaimAt(cell.X, broken[cell], cell.Z)?.Owner?.ToString() ?? "air")
            .GroupBy(owner => owner).OrderByDescending(group => group.Count()).First().Key;

    private static bool Before((int X, int Z) cell, (int X, int Z) image) => cell.X < image.X || cell.X == image.X && cell.Z < image.Z;
}
