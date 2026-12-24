using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What is joined to a piece, block to block.</summary>
internal static class Joined
{
    /// <summary>The blocks joined to a piece, or null where a player reaches one that is not its own.</summary>
    public static IReadOnlyDictionary<Column, CourseSet>? OffThePlay(Space space, PieceId from) =>
        space.Once($"joined to {from}", () => new Group(Read(space, from))).Blocks;

    /// <summary>Whether a block is joined to a piece of <paramref name="kind"/> that no player reaches.</summary>
    public static bool Beside(Space space, string? kind, BlockPlace block) => kind is not null &&
        space.Once($"{nameof(Beside)} {kind}", () => space.Record.Pieces.Where(piece => piece.Id.Kind == kind)
            .Select(piece => OffThePlay(space, piece.Id)).OfType<IReadOnlyDictionary<Column, CourseSet>>().ToList())
            .Any(joined => joined.GetValueOrDefault(new Column(block.X, block.Z)).Contains(block.Y));

    private sealed record Group(Dictionary<Column, CourseSet>? Blocks);

    private static Dictionary<Column, CourseSet>? Read(Space space, PieceId from)
    {
        var record = space.Record;
        var walked = space.Ground is null ? null : space.Once("reached cells", () => space.Reached.Keys.ToLookup(place => place.Cell));
        var group = new Dictionary<Column, CourseSet>();
        var taken = new HashSet<PieceId>();
        var open = new Queue<Column>();
        Take(from);
        while (open.TryDequeue(out var column))
        {
            if (walked?[column].Any(place => group[column].Contains(place.Y - 1) && record.BlockAt(column.X, place.Y - 1, column.Z)?.Piece != from) == true) return null;
            foreach (var near in column.Within(1).Cells())
                foreach (var (piece, held, _) in record.StackAt(near.X, near.Z).ToList())
                {
                    if (taken.Contains(piece) || held.Except(group.GetValueOrDefault(near)).NearestTo(group[column]) is < 0 or > 1) continue;
                    if (!piece.OfTheGround) Take(piece);
                    else if (walked is null) return null;
                    else foreach (var run in held.Runs().Select(run => CourseSet.Span(run.Floor, run.TopCourse)).Where(run => run.NearestTo(group[column]) is 0 or 1)) Add(near, run);
                }
        }
        return group;

        void Take(PieceId piece)
        {
            taken.Add(piece);
            foreach (var (cell, courses) in record.BlocksOf(piece)) Add(cell, courses);
        }

        void Add(Column cell, CourseSet courses)
        {
            var before = group.GetValueOrDefault(cell);
            if (courses.Except(before).IsEmpty) return;
            group[cell] = before.Union(courses);
            open.Enqueue(cell);
        }
    }
}
