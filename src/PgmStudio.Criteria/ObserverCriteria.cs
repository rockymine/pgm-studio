using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria an observer stand's sign holders are judged by against the ground it stands over.</summary>
public static class ObserverCriteria
{
    /// <summary>An observer stand over the ground's extent carries at least two sign holders.</summary>
    public const string ObserverHoldersOverMap = "observerHoldersOverMap";

    /// <summary>The fewest sign holders a stand over the ground's extent carries.</summary>
    public const int OverMapHolders = 2;

    /// <summary>Every observer stand at fault, listing its holders' blocks.</summary>
    public static IReadOnlyList<PieceJudgement> Judge(WorldProvenance record)
    {
        var ground = record.Every.Where(entry => entry.Claim.OfTheGround).Select(entry => entry.Cell).ToList();
        if (ground.Count == 0) return [];
        var extent = Cells.BoundingBox(ground);
        var faults = new List<PieceJudgement>();
        foreach (var stand in record.Every.Select(entry => entry.Claim.Owner)
                     .OfType<StampId>().Where(owner => owner.Kind == ThingKinds.Observer).Distinct())
        {
            var holders = record.PartOf(stand, ObserverStandStamper.HoldersPart);
            var over = record.BlocksOf(stand).Keys.Any(cell => extent.Contains(cell.X, cell.Z));
            var count = GridComponents.Label(holders.Keys).Count;
            if (over && count < OverMapHolders)
                faults.Add(new PieceJudgement(ObserverHoldersOverMap, stand.ToString(), null,
                    [.. holders.SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))]));
        }
        return faults;
    }
}
