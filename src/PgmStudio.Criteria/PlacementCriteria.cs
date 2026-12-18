using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>One placement criterion judged over the record: every placed thing it finds at fault.</summary>
/// <param name="Criterion">The criterion's name.</param>
/// <param name="Things">Every placement at fault.</param>
public sealed record PlacementJudgement(string Criterion, IReadOnlyList<ThingPlacement> Things);

/// <summary>The criteria judged over where things were put from a recipe, in the drawn image of the map.</summary>
public static class PlacementCriteria
{
    /// <summary>A tree recipe placed several times shows every turn before one turn repeats.</summary>
    public const string TreeTurnsUsed = "treeTurnsUsed";

    /// <summary>The nearest other copy of a tree recipe stands at another turn.</summary>
    public const string NearestTreeTurned = "nearestTreeTurned";

    /// <summary>Every placement criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [TreeTurnsUsed, NearestTreeTurned];

    /// <summary>How many turns a placement may take.</summary>
    public const int Turns = 4;

    /// <summary>Every placement criterion judged over the drawn image of the map.</summary>
    public static IReadOnlyList<PlacementJudgement> Judge(WorldProvenance record)
    {
        var copies = record.Placements
            .Where(placed => placed is { Thing.Kind: ThingKinds.Tree, Thing.Image: 0, Recipe: not null })
            .GroupBy(placed => placed.Recipe!).Select(group => group.ToList()).ToList();
        var unused = new List<ThingPlacement>();
        var nearest = new List<ThingPlacement>();
        foreach (var trees in copies)
        {
            var turns = trees.Select(tree => tree.Turn).Distinct().Count();
            if (turns < Math.Min(trees.Count, Turns)) unused.AddRange(trees);
            foreach (var tree in trees)
                if (trees.Where(other => other.Thing != tree.Thing)
                        .OrderBy(other => (long)(other.X - tree.X) * (other.X - tree.X) + (long)(other.Z - tree.Z) * (other.Z - tree.Z))
                        .Select(other => (ThingPlacement?)other).FirstOrDefault()
                    is { } closest && closest.Turn == tree.Turn)
                    nearest.Add(tree);
        }
        return [new(TreeTurnsUsed, unused), new(NearestTreeTurned, nearest)];
    }
}
