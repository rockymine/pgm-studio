using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria an enclosure is judged by against the objectives it holds.</summary>
public static class EnclosureCriteria
{
    /// <summary>An enclosure's columns hold a block of a spawn, wool room or goal.</summary>
    public const string EnclosureHoldsObjective = "enclosureHoldsObjective";

    /// <summary>The kinds of thing an enclosure is built to hold.</summary>
    public static readonly IReadOnlySet<string> Objectives = new HashSet<string>
    {
        ThingKinds.Spawn, ThingKinds.WoolRoom, ThingKinds.WoolMonument, ThingKinds.Destroyable, ThingKinds.Core,
        ThingKinds.ControlPoint, ThingKinds.FlagPost,
    };

    /// <summary>Every enclosure holding no objective, listing its corners.</summary>
    public static IReadOnlyList<PieceJudgement> Judge(WorldProvenance record)
    {
        var faults = new List<PieceJudgement>();
        var enclosures = record.Every.Select(entry => entry.Claim.Owner).OfType<StampId>()
            .Where(owner => owner.Kind == ThingKinds.Enclosure).Distinct().OrderBy(owner => owner.ToString());
        foreach (var enclosure in enclosures)
        {
            var columns = record.BlocksOf(enclosure).Keys.ToList();
            if (columns.Any(cell => record.StackAt(cell.X, cell.Z).Any(claim => claim.Owner?.Kind is { } kind && Objectives.Contains(kind))))
                continue;
            if (record.BoxOf(enclosure) is not { } box) continue;
            faults.Add(new PieceJudgement(EnclosureHoldsObjective, enclosure.ToString(), null,
                [(box.MinX, box.MinY, box.MinZ), (box.LastX, box.LastY, box.LastZ)]));
        }
        return faults;
    }
}
