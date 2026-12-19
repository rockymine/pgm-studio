using PgmStudio.Measures;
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
    public static readonly Criterion ObserverHoldersOverMap = Criterion.Complaint("observerHoldersOverMap",
        "An observer stand over the ground's extent carries at least two sign holders.", ThingKinds.Observer, null, new Limit(nameof(OverMapHolders), OverMapHolders, "holders"));

    /// <summary>Every observer criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ObserverHoldersOverMap];

    /// <summary>The fewest sign holders a stand over the ground's extent carries.</summary>
    public const int OverMapHolders = 2;

    /// <summary>Every observer stand at fault, listing its holders' blocks.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record)
    {
        var ground = record.Every.Where(entry => entry.Claim.OfTheGround).Select(entry => entry.Cell).ToList();
        if (ground.Count == 0) return [];
        var extent = Cells.BoundingBox(ground);
        var faults = new List<Judgement>();
        foreach (var stand in Subject.Things(record, ThingKinds.Observer))
        {
            var holders = record.PartOf(stand, ObserverStandStamper.HoldersPart);
            var over = record.BlocksOf(stand).Keys.Any(cell => extent.Contains(cell.X, cell.Z));
            var count = GridComponents.Label(holders.Keys).Count;
            if (over && count < OverMapHolders)
                faults.Add(ObserverHoldersOverMap.Fails(stand.ToString(),
                    [.. holders.SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))]));
        }
        return faults;
    }
}
