using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria an enclosure is judged by against the objectives it holds.</summary>
public static class EnclosureCriteria
{
    /// <summary>An enclosure's columns hold a block of a spawn, wool room or goal.</summary>
    public static readonly Criterion EnclosureHoldsObjective = Criterion.Complaint("enclosureHoldsObjective",
        "An enclosure's columns hold a block of a spawn, wool room or goal.", PieceKinds.Enclosure, null);

    /// <summary>Every enclosure criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [EnclosureHoldsObjective];

    /// <summary>The kinds of thing an enclosure is built to hold.</summary>
    public static readonly IReadOnlySet<string> Objectives = new HashSet<string>
    {
        PieceKinds.Spawn, PieceKinds.WoolRoom, PieceKinds.WoolMonument, PieceKinds.Destroyable, PieceKinds.Core,
        PieceKinds.ControlPoint, PieceKinds.FlagPost,
    };

    /// <summary>Every enclosure holding no objective, listing its corners.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record)
    {
        var faults = new List<Judgement>();
        var enclosures = Subject.Things(record, PieceKinds.Enclosure);
        foreach (var enclosure in enclosures)
        {
            var columns = record.BlocksOf(enclosure).Keys.ToList();
            if (columns.Any(cell => record.StackAt(cell.X, cell.Z).Any(claim => claim.Owner?.Kind is { } kind && Objectives.Contains(kind))))
                continue;
            if (record.BoxOf(enclosure) is not { } box) continue;
            faults.Add(EnclosureHoldsObjective.Fails(enclosure.ToString(),
                [(box.MinX, box.MinY, box.MinZ), (box.LastX, box.LastY, box.LastZ)]));
        }
        return faults;
    }
}
