using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Asks the prop criteria of every column at once, before there is a prop to ask.</summary>
public static class KeptColumns
{
    /// <summary>The kinds of prop this answers for: those a criterion asks.</summary>
    public static readonly string[] Kinds = [.. PropCriteria.All.SelectMany(criterion => criterion.Subject.Only!).Distinct()];

    /// <summary>Each column a prop of one column's footing may not stand on, with the first criterion that refuses it.</summary>
    /// <param name="space">The build the prop is placed on.</param>
    /// <param name="kind">The kind of prop.</param>
    /// <param name="height">The courses it rises over the ground.</param>
    /// <param name="among">The criteria asked, or null for every prop criterion.</param>
    public static IReadOnlyDictionary<Column, Criterion> Of(Space space, string kind, int height, IReadOnlyList<Criterion>? among = null)
    {
        var kept = new Dictionary<Column, Criterion>();
        if (space.Surface is not { Count: > 0 } surface) return kept;
        var board = ColumnRect.Around(surface.Keys);
        foreach (var criterion in (among ?? PropCriteria.All).Where(criterion => criterion.Subject.Only!.Contains(kind)))
        {
            if (criterion.Against is not { } against)
            {
                foreach (var column in board.Cells().Where(column => !surface.ContainsKey(column))) kept.TryAdd(column, criterion);
                continue;
            }
            var limit = criterion.Limits[0];
            var anywhere = space.Holding(against, CourseSet.Span(0, byte.MaxValue));
            var stands = Columns.Where(board.Grown(limit.Broken), column => anywhere(column).Holds);
            var holding = new Dictionary<int, Func<Column, (bool Holds, PieceId? Piece)>>();
            foreach (var column in stands.Grown(limit.Broken, Neighbours.Eight))
            {
                if (kept.ContainsKey(column) || GroundAt(surface, column) is not { } ground) continue;
                if (!holding.TryGetValue(ground, out var held)) holding[ground] = held = space.Holding(against, CourseSet.Span(ground, ground + height - 1));
                if (Distance.Across([column], held, limit.Broken) is { } near && limit.Outside(near.Columns) > 0) kept[column] = criterion;
            }
        }
        return kept;
    }

    private static int? GroundAt(IReadOnlyDictionary<Column, int> surface, Column column) =>
        surface.TryGetValue(column, out var ground) ? ground
        : column.Within(1).Cells().Where(surface.ContainsKey).Select(near => (int?)surface[near]).Min();
}
