using PgmStudio.Measures;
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
    public static readonly Criterion SymmetryHeld = Criterion.Complaint("symmetryHeld", CriteriaGroups.Layout,
        "No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.", Subject.Map, null, Limit.Most(nameof(Patch), Patch - 1, "columns"));

    /// <summary>Every symmetry criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SymmetryHeld];

    /// <summary>The fewest touching columns that differ from their image for the patch to be a fault.</summary>
    public const int Patch = 9;

    /// <summary>Every patch of columns that breaks the fold, listing each column's lowest differing block.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space is not { World: { } world, Mirror: { Order: > 1 } fold, Record: var record }) return [];
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var (cell, held) in record.Every) tops[cell] = Math.Max(tops.GetValueOrDefault(cell, -1), held.Courses.Highest);
        var broken = new Dictionary<(int X, int Z), int>();
        var seen = new HashSet<((int X, int Z), (int X, int Z))>();
        foreach (var start in tops.Keys)
        {
            var image = fold.ImageCell(start.X, start.Z, 1);
            var cell = fold.Order == 2 && !Before(start, image) ? image : start;
            if (cell == start) image = fold.ImageCell(cell.X, cell.Z, 1);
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

    private static int Form(int id) => id == Blocks.Air ? 0 : Blocks.Is(id, BlockTag.Liquid) ? 1 : 2;

    private static bool Designed(WorldProvenance record, (int X, int Z) cell, int y) =>
        record.BlockAt(cell.X, y, cell.Z)?.Piece.Kind is PieceKinds.Observer or PieceKinds.Flora;

    private static Subject Owner(WorldProvenance record, Columns patch, Dictionary<(int X, int Z), int> broken) =>
        patch.Select(cell => record.BlockAt(cell.X, broken[cell], cell.Z)?.Piece)
            .GroupBy(owner => owner).OrderByDescending(group => group.Count()).First().Key is { } owner ? owner : Subject.Region("air");

    private static bool Before((int X, int Z) cell, (int X, int Z) image) => cell.X < image.X || cell.X == image.X && cell.Z < image.Z;
}
