using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that shaped ground joins the land around it: no long lip and no long flat face.</summary>
public static class GroundCriteria
{
    /// <summary>No lip runs along <see cref="LongestLip"/> columns or more.</summary>
    public static readonly Criterion GroundJoinsWithoutLip = Criterion.Complaint("groundJoinsWithoutLip", CriteriaGroups.Ground,
        "No lip runs along LongestLip columns or more.", Subject.Each(PieceKinds.Ground), "heightDifference lip", Limit.Most(nameof(LongestLip), LongestLip, "columns"));

    /// <summary>No flat face runs along <see cref="LongestFlatFace"/> columns or more.</summary>
    public static readonly Criterion FlatJoinsLand = Criterion.Complaint("flatJoinsLand", CriteriaGroups.Ground,
        "No flat face runs along LongestFlatFace columns or more.", Subject.Each(PieceKinds.Ground), "heightDifference flat face", Limit.Most(nameof(LongestFlatFace), LongestFlatFace, "columns"));

    /// <summary>The most columns a lip may run along.</summary>
    public const int LongestLip = 5;

    /// <summary>The most columns a flat face may run along.</summary>
    public const int LongestFlatFace = 7;

    /// <summary>Every ground criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GroundJoinsWithoutLip, FlatJoinsLand];

    /// <summary>Every lip and flat face longer than its criterion allows, largest first, named by its owner and step.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space is not { Surface: { } surface, Record: var record }) return [];
        var ground = GroundJoins.Ground(surface, record);
        var shapedBy = record.ShapedBy();
        return
        [
            .. Runs(GroundJoinsWithoutLip, GroundJoins.Lips(ground), LongestLip)
                .Concat(Runs(FlatJoinsLand, GroundJoins.FlatFaces(ground), LongestFlatFace))
                .OrderByDescending(run => run.Cells.Count)
                .Select(run => run.Criterion.Fails(
                    PieceCriteria.Most(run.Cells.Select(cell => record.BlockAt(cell.X, surface[cell] - 1, cell.Z)?.Piece)) ?? Subject.Each(PieceKinds.Ground),
                    [.. run.Cells.Select(cell => (cell.X, surface[cell] - 1, cell.Z))],
                    step: PieceCriteria.Most(run.Cells.Select(cell => shapedBy(cell)?.Name)))),
        ];
    }

    private static IEnumerable<(Criterion Criterion, Columns Cells)> Runs(Criterion criterion, IReadOnlyDictionary<(int X, int Z), int> joins, int longest) =>
        Columns.Of(joins.Keys.Select(cell => (Column)cell)).Components(Neighbours.Eight)
            .Where(run => run.Count > longest).Select(run => (criterion, run));
}
