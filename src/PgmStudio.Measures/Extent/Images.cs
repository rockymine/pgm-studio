using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The built blocks against their symmetry image.</summary>
public static class Images
{
    /// <summary>The lowest course at which each column differs from its image, or null without a symmetry.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="without">The piece kinds whose blocks may differ.</param>
    public static IReadOnlyDictionary<(int X, int Z), int>? Unlike(Space space, IReadOnlyList<string> without)
    {
        if (space is not { World: { } world, Mirror: { Order: > 1 } fold, Record: var record }) return null;
        var copy = fold.Copies[0];
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var (cell, held) in record.Every) tops[cell] = Math.Max(tops.GetValueOrDefault(cell, -1), held.Courses.Highest);
        var broken = new Dictionary<(int X, int Z), int>();
        var seen = new HashSet<((int X, int Z), (int X, int Z))>();
        foreach (var start in tops.Keys)
        {
            (int X, int Z) image = copy.ToMap(start);
            var cell = fold.Order == 2 && start.CompareTo(image) >= 0 ? image : start;
            image = cell == start ? copy.ToMap(cell) : start;
            if (image == cell || !seen.Add((cell, image))) continue;
            var highest = Math.Max(tops.GetValueOrDefault(cell, -1), tops.GetValueOrDefault(image, -1));
            for (var y = 0; y <= highest; y++)
                if (Form(world.GetBlock(cell.X, y, cell.Z).Id) != Form(world.GetBlock(image.X, y, image.Z).Id)
                    && !LeftOut(cell, y) && !LeftOut(image, y))
                {
                    broken[cell] = y;
                    break;
                }
        }
        return broken;

        bool LeftOut((int X, int Z) cell, int y) => record.BlockAt(cell.X, y, cell.Z)?.Piece.Kind is { } kind && without.Contains(kind);
    }

    /// <summary>The columns of a piece without a copy of it or equal ground at their image, or null without a symmetry.</summary>
    public static IReadOnlyList<(int X, int Z)>? Alone(Space space, Subject subject)
    {
        if (space.Mirror is not { Order: > 1 } fold) return null;
        var unit = (subject.Thing().Kind, subject.Thing().Unit);
        return [.. subject.BlocksIn(space.Record).Where(column => fold.Copies.Any(copy => !Alike(copy.ToMap(column.Key), column.Value))).Select(column => column.Key).Order()];

        bool Alike(Column image, CourseSet courses)
        {
            var stack = space.Record.StackAt(image.X, image.Z);
            return stack.Any(held => (held.Piece.Kind, held.Piece.Unit) == unit)
                || courses.Except(stack.Where(held => held.Piece.OfTheGround).Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses))).IsEmpty;
        }
    }

    private static int Form(int id) => id == Blocks.Air ? 0 : Blocks.Is(id, BlockTag.Liquid) ? 1 : 2;
}
