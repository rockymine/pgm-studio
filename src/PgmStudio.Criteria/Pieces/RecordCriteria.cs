using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged over the build record alone, each a named relation of one piece or part.</summary>
public static class RecordCriteria
{
    /// <summary>Every record criterion, each naming one relation of the measure catalogue.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        Of("marker floats", "A marker floats with no block within one step.", Subject.Each(PieceKinds.Marker), "floats"),
        Of("observer floor level", "An observer stand's floor lies level with the ground beside it.",
            Subject.Each(PieceKinds.Observer, StampParts.Floor), "liesLevel"),
        Of("observer holders stand", "An observer stand's sign holders rest on a block, with no air under them.",
            Subject.Each(PieceKinds.Observer, StampParts.Holders), "restsOnBlocks") with { Fix = "For example, set the `height` of a sign holder so that a block lies right under it." },
        Of("observer floats", "No player reaches what is joined to the observer stand.",
            Subject.Each(PieceKinds.Observer), "floatsWithWhatItTouches") with { Verdict = null },
        Of("observer decorated", "An observer stand is decorated by the map, not by the default platform.",
            Subject.Each(PieceKinds.Observer, StampParts.Platform), "absent") with
        {
            Verdict = null,
            Fix = "The default platform may stay. To replace it, build a floor out of a recipe or ground and state `signHolders` on the observer of the intent.",
        },
        Of("pedestal stands", "A wool monument's pedestal rests on a block, with no air under it.",
            Subject.Each(PieceKinds.WoolMonument, StampParts.Pedestal), "restsOnBlocks") with { Fix = "For example, move the monument onto ground." },
        Of("chest stands", "A chest rests on a block, with no air under it.", Subject.Each(PieceKinds.Chest), "restsOnBlocks") with { Fix = "For example, move the chest onto ground." },
        Of("iron cube stands", "An iron cube rests on a block, with no air under it.", Subject.Each(PieceKinds.IronCube), "restsOnBlocks") with { Fix = "For example, move the iron cube onto ground." },
        Of("no corner touch", "A piece meets other blocks along a face, never at edges or corners alone.",
            Subject.Each(null), "meetsNothingAtCornersAlone") with { Fix = "For example, move one piece by one block so that the two pieces share a face." },
    ];

    private static Criterion Of(string name, string asks, Subject subject, string relation) =>
        Criterion.Complaint(name, CriteriaGroups.Pieces, asks, subject, relation);
}
