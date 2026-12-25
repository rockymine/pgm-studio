using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>A block whose symmetry image is another form of block.</summary>
/// <param name="At">The block, on the side that is no air.</param>
/// <param name="Image">The column its image lies in.</param>
public readonly record struct Unmatched(BlockPlace At, Column Image);

/// <summary>The built blocks against their symmetry image.</summary>
public static class Images
{
    /// <summary>The lowest block at which each column differs from its image, or null without a symmetry.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="without">The piece kinds whose blocks may differ.</param>
    /// <param name="apart">The kind whose unreached stands may differ, or null.</param>
    public static IReadOnlyDictionary<Column, Unmatched>? Unlike(Space space, IReadOnlyList<string> without, string? apart = null)
    {
        if (space is not { World: { } world, Mirror: { Order: > 1 } fold, Record: var record }) return null;
        var copy = fold.Copies[0];
        var tops = new Dictionary<Column, int>();
        foreach (var (cell, held) in record.Every) tops[cell] = Math.Max(tops.GetValueOrDefault(cell, -1), held.Courses.Highest);
        var broken = new Dictionary<Column, Unmatched>();
        var seen = new HashSet<(Column, Column)>();
        foreach (var start in tops.Keys)
        {
            Column image = copy.ToMap(start);
            var cell = fold.Order == 2 && start.CompareTo(image) >= 0 ? image : start;
            image = cell == start ? copy.ToMap(cell) : start;
            if (image == cell || !seen.Add((cell, image))) continue;
            var highest = Math.Max(tops.GetValueOrDefault(cell, -1), tops.GetValueOrDefault(image, -1));
            for (var y = 0; y <= highest; y++)
            {
                var (own, other) = (Form(BlockRead.Of(world, cell.X, y, cell.Z)), Form(BlockRead.Of(world, image.X, y, image.Z)));
                if (own == other || LeftOut(cell, y) || LeftOut(image, y)) continue;
                broken[cell] = own > other ? new((cell.X, y, cell.Z), image) : new((image.X, y, image.Z), cell);
                break;
            }
        }
        return broken;

        bool LeftOut(Column cell, int y) => Joined.Beside(space, apart, (cell.X, y, cell.Z)) || record.BlockAt(cell.X, y, cell.Z)?.Piece.Kind is { } kind && without.Contains(kind);
    }

    /// <summary>The columns of a piece without a copy or equal ground at their image, or null without a symmetry.</summary>
    public static IReadOnlyList<Column>? Alone(Space space, Subject subject)
    {
        if (space.Mirror is not { Order: > 1 } fold) return null;
        var unit = (subject.OnePiece().Kind, subject.OnePiece().Unit);
        return [.. subject.BlocksIn(space.Record).Where(column => fold.Copies.Any(copy => !Alike(copy.ToMap(column.Key), column.Value))).Select(column => column.Key).Order()];

        bool Alike(Column image, CourseSet courses)
        {
            var stack = space.Record.StackAt(image.X, image.Z);
            return stack.Any(held => (held.Piece.Kind, held.Piece.Unit) == unit)
                || courses.Except(Extent.Held(space.Record, image.X, image.Z, held => held.Piece.OfTheGround)).IsEmpty;
        }
    }

    /// <summary>A piece's columns with no copy at an image, by the first such image; one middle column passes.</summary>
    public static IReadOnlyDictionary<Column, int>? Unmet(Space space, Subject subject)
    {
        if (space.Mirror is not { Order: > 1 } fold) return null;
        var (kind, own) = (subject.OnePiece().Kind, subject.BlocksIn(space.Record).Keys.Order().ToList());
        if (own is [var only] && fold.HoldsNear(only.Centre[0], only.Centre[1], reach: 1)) return new Dictionary<Column, int>();
        return own.Select(column => (Column: column, Image: FirstWithout(column))).Where(found => found.Image > 0).ToDictionary(found => found.Column, found => found.Image);

        int FirstWithout(Column column) => Enumerable.Range(1, fold.Order - 1)
            .FirstOrDefault(k => PartsAt(column, subject.Piece).Except(PartsAt(fold.Copies[k - 1].ToMap(column), null)).Any());

        IEnumerable<string?> PartsAt(Column column, PieceId? piece) => space.Record.StackAt(column.X, column.Z)
            .Where(held => piece is { } one ? held.Piece == one : held.Piece.Kind == kind).Select(held => held.Part);
    }

    private static int Form(BlockRead block) => block.IsAir ? 0 : block.Is(BlockTag.Liquid) ? 1 : 2;
}
