using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged over where things were put from a recipe, in the drawn image of the map.</summary>
public static class PlacementCriteria
{
    /// <summary>A tree recipe placed several times shows every turn before one turn repeats.</summary>
    public static readonly Criterion TreeTurnsUsed = Criterion.Complaint("treeTurnsUsed",
        "A tree recipe placed several times shows every turn before one turn repeats.", PieceKinds.Tree, null, new Limit(nameof(Turns), Turns, "turns"));

    /// <summary>The nearest other copy of a tree recipe stands at another turn.</summary>
    public static readonly Criterion NearestTreeTurned = Criterion.Complaint("nearestTreeTurned",
        "The nearest other copy of a tree recipe stands at another turn.", PieceKinds.Tree, null);

    /// <summary>Every placement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [TreeTurnsUsed, NearestTreeTurned];

    /// <summary>How many turns a placement may take.</summary>
    public const int Turns = 4;

    /// <summary>Every placement criterion judged over the drawn image of the map.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record)
    {
        var copies = record.Placements
            .Where(placed => placed is { Thing.Kind: PieceKinds.Tree, Thing.Image: 0, Recipe: not null })
            .GroupBy(placed => placed.Recipe!).Select(group => group.ToList()).ToList();
        var unused = new List<ThingPlacement>();
        var nearest = new List<ThingPlacement>();
        foreach (var trees in copies)
        {
            var turns = trees.Select(tree => tree.Frame.Turn).Distinct().Count();
            if (turns < Math.Min(trees.Count, Turns)) unused.AddRange(trees);
            foreach (var tree in trees)
                if (trees.Where(other => other.Thing != tree.Thing)
                        .OrderBy(other => other.Frame.Origin.DistanceTo(tree.Frame.Origin))
                        .Select(other => (ThingPlacement?)other).FirstOrDefault()
                    is { } closest && closest.Frame.Turn == tree.Frame.Turn)
                    nearest.Add(tree);
        }
        return [.. unused.Select(tree => Fault(record, TreeTurnsUsed, tree)), .. nearest.Select(tree => Fault(record, NearestTreeTurned, tree))];
    }

    private static Judgement Fault(WorldProvenance record, Criterion criterion, ThingPlacement tree) =>
        criterion.Fails(tree.Thing.ToString(), [(tree.Frame.Origin.X, record.BoxOf(tree.Thing)?.MinY ?? 0, tree.Frame.Origin.Z)],
            $"{tree.Recipe} turned {Degrees(tree.Frame.Turn)} degrees");

    private static int Degrees(Turn turn) => 360 / Turns * Enumerable.Range(0, Turns).First(quarters => Geom.Turns.Quarters(quarters) == turn);
}
