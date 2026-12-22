using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria an observer stand's sign holders are judged by against the ground it stands over.</summary>
public static class ObserverCriteria
{
    /// <summary>An observer stand over the ground's extent carries at least two sign holders.</summary>
    public static readonly Criterion ObserverHoldersOverMap = Criterion.Complaint("observerHoldersOverMap", CriteriaGroups.Pieces,
        "An observer stand over the ground's extent carries at least two sign holders.", Subject.Each(PieceKinds.Observer), null, Limit.Least(nameof(OverMapHolders), OverMapHolders, "holders"));

    /// <summary>Every observer criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [ObserverHoldersOverMap];

    /// <summary>The fewest sign holders a stand over the ground's extent carries.</summary>
    public const int OverMapHolders = 2;

    /// <summary>Every observer stand at fault, listing its holders' blocks.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        var record = space.Record;
        var ground = record.Every.Where(entry => entry.Held.Piece.OfTheGround).Select(entry => entry.Cell).ToList();
        if (ground.Count == 0) return [];
        var extent = ColumnRect.Around(ground);
        var faults = new List<Judgement>();
        foreach (var stand in Subject.Things(record, PieceKinds.Observer))
        {
            var holders = record.BlocksOf(stand, StampParts.Holders);
            var over = record.BlocksOf(stand).Keys.Any(cell => extent.Contains(cell.X, cell.Z));
            var count = Columns.Of(holders.Keys.Select(cell => (Column)cell)).Components().Count;
            if (over && count < OverMapHolders)
                faults.Add(ObserverHoldersOverMap.Fails(stand,
                    [.. holders.SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))]));
        }
        return faults;
    }
}
