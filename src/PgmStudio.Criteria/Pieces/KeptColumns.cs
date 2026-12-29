using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Asks the piece criteria of every column at once, before there is a piece to ask.</summary>
public static class KeptColumns
{
    /// <summary>The kinds of piece this answers for: those a criterion asks.</summary>
    public static readonly string[] Kinds = [.. PlacedCriteria.All.SelectMany(criterion => criterion.Subject.Only!).Distinct()];

    /// <summary>Each column a piece of one column's footing may not stand on, with the first criterion that refuses it.</summary>
    /// <param name="space">The build the piece is placed on.</param>
    /// <param name="kind">The kind of piece.</param>
    /// <param name="height">The courses it rises over the ground.</param>
    /// <param name="among">The criteria asked, or null for every piece criterion.</param>
    public static IReadOnlyDictionary<Column, Criterion> Of(Space space, string kind, int height, IReadOnlyList<Criterion>? among = null)
    {
        var kept = new Dictionary<Column, Criterion>();
        if (space.Surface is not { Count: > 0 } surface) return kept;
        var stops = Stops(space, kind, height, among);
        foreach (var column in ColumnRect.Around(surface.Keys).Grown(1).Cells())
            if (stops(column, GroundAt(surface, column)) is { } criterion) kept[column] = criterion;
        return kept;
    }

    /// <summary>The first criterion that refuses a column of a piece standing on a stated ground.</summary>
    public static Func<Column, int?, Criterion?> Stops(Space space, string kind, int height, IReadOnlyList<Criterion>? among = null, bool raised = false)
    {
        var surface = space.Surface!;
        var board = ColumnRect.Around(surface.Keys);
        var asked = (among ?? PlacedCriteria.All).Where(criterion => criterion.Subject.Only!.Contains(kind))
            .Select(criterion => Judge.ForKind(criterion, space.Rules, kind)).OfType<Criterion>().OrderBy(Complains).Select(criterion =>
        {
            if (criterion.AgainstOf(kind) is not { } against) return (Criterion: criterion, Near: (Columns?)null, Held: (Func<int, Func<Column, (bool Holds, PieceId? Piece)>>?)null);
            var anywhere = space.Holding(against, CourseSet.Span(0, byte.MaxValue));
            var stands = Columns.Where(board.Grown(criterion.Limits[0].Broken), column => anywhere(column).Holds);
            var holding = new Dictionary<int, Func<Column, (bool Holds, PieceId? Piece)>>();
            return (criterion, stands.Grown(criterion.Limits[0].Broken, Neighbours.Eight),
                ground => holding.TryGetValue(ground, out var held) ? held : holding[ground] = space.Holding(against, CourseSet.Span(ground, ground + height - 1), lowest: Space.LookedDownTo(raised, ground)));
        }).ToList();
        var known = new Dictionary<(Column, int?), Criterion?>();
        return (column, ground) =>
        {
            if (known.TryGetValue((column, ground), out var before)) return before;
            foreach (var (criterion, near, held) in asked)
            {
                if (held is null) { if (board.Contains(column) && !Cover.StillGround(space.Record, column, surface)) return known[(column, ground)] = criterion; continue; }
                if (ground is not { } bottom || !near!.Contains(column)) continue;
                var limit = criterion.Limits[0];
                if (Distance.Across([column], held(bottom), limit.Broken) is { } found && limit.Outside(found.Columns) > 0) return known[(column, ground)] = criterion;
            }
            return known[(column, ground)] = null;
        };
    }

    private static readonly Dictionary<string, int> Place = PlacedCriteria.All.Index().ToDictionary(at => at.Item.Name, at => at.Index);

    /// <summary>The first criterion, in the order asked, that refuses any column of a foot.</summary>
    public static Criterion? First(Func<Column, int?, Criterion?> stops, IEnumerable<Column> foot, int? ground) =>
        foot.Select(column => stops(column, ground)).OfType<Criterion>().MinBy(criterion => (Complains(criterion), Place.GetValueOrDefault(criterion.Name, int.MaxValue)));

    private static bool Complains(Criterion criterion) => criterion.Verdict != Severity.Decline;

    private static int? GroundAt(IReadOnlyDictionary<Column, int> surface, Column column) =>
        surface.TryGetValue(column, out var ground) ? ground
        : column.Within(1).Cells().Where(surface.ContainsKey).Select(near => (int?)surface[near]).Min();
}
