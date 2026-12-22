using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged over where things were put from a recipe, in the drawn image of the map.</summary>
public static class PlacementCriteria
{
    /// <summary>A tree recipe placed several times shows every turn before one turn repeats.</summary>
    public static readonly Criterion TreeTurnsUsed = Criterion.Complaint("treeTurnsUsed", CriteriaGroups.Pieces,
        "A tree recipe placed several times shows every turn before one turn repeats.", Subject.Each(PieceKinds.Tree), null, Limit.Most(nameof(Turns), Turns, "turns"));

    /// <summary>The nearest other copy of a tree recipe stands at another turn.</summary>
    public static readonly Criterion NearestTreeTurned = Criterion.Complaint("nearestTreeTurned", CriteriaGroups.Pieces,
        "The nearest other copy of a tree recipe stands at another turn.", Subject.Each(PieceKinds.Tree), null);

    /// <summary>Every placement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [TreeTurnsUsed, NearestTreeTurned];

    /// <summary>How many turns a placement may take.</summary>
    public const int Turns = 4;

    /// <summary>Every placement criterion judged over the drawn image of the map.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        var record = space.Record;
        var copies = record.Pieces
            .Where(piece => piece is { Id.Kind: PieceKinds.Tree, Id.Image: 0, Recipe: not null })
            .GroupBy(piece => piece.Recipe!).Select(group => group.ToList()).ToList();
        var unused = new List<Piece>();
        var nearest = new List<Piece>();
        foreach (var trees in copies)
        {
            var turns = trees.Select(tree => tree.Placement.Frame.Turn).Distinct().Count();
            if (turns < Math.Min(trees.Count, Turns)) unused.AddRange(trees);
            foreach (var tree in trees)
                if (trees.Where(other => other.Id != tree.Id)
                        .OrderBy(other => other.Placement.Frame.Origin.DistanceTo(tree.Placement.Frame.Origin)).FirstOrDefault()
                    is { } closest && closest.Placement.Frame.Turn == tree.Placement.Frame.Turn)
                    nearest.Add(tree);
        }
        return [.. unused.Select(tree => Fault(record, TreeTurnsUsed, tree)), .. nearest.Select(tree => Fault(record, NearestTreeTurned, tree))];
    }

    private static Judgement Fault(WorldProvenance record, Criterion criterion, Piece tree) =>
        criterion.Fails(tree.Id, [(tree.Placement.Frame.Origin.X, record.BoxOf(tree.Id)?.MinY ?? 0, tree.Placement.Frame.Origin.Z)],
            $"{tree.Recipe} turned {Degrees(tree.Placement.Frame.Turn)} degrees");

    private static int Degrees(Turn turn) => 360 / Turns * Enumerable.Range(0, Turns).First(quarters => Geom.Turns.Quarters(quarters) == turn);
}
