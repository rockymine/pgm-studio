using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged over the build record alone, each a named relation of one thing or part.</summary>
public static class RecordCriteria
{
    /// <summary>Every record criterion, each naming one relation of the measure catalogue.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        Of("markerFloats", "A marker floats with no block within one step.", Subject.Each(PieceKinds.Marker), "floats"),
        Of("observerFloorLevel", "An observer stand's floor lies level with the ground beside it.",
            Subject.Each(PieceKinds.Observer, StampParts.Floor), "liesLevel"),
        Of("observerHoldersStand", "An observer stand's sign holders stand on the ground.",
            Subject.Each(PieceKinds.Observer, StampParts.Holders), "standsOnGround"),
        Of("observerFloats", "An observer stand and all it touches keep clear of the ground.",
            Subject.Each(PieceKinds.Observer), "floatsWithWhatItTouches"),
        Of("observerDecorated", "An observer stand is decorated by the map, not by the default platform.",
            Subject.Each(PieceKinds.Observer, StampParts.Platform), "absent"),
        Of("pedestalStands", "A wool monument's pedestal stands on the ground.",
            Subject.Each(PieceKinds.WoolMonument, StampParts.Pedestal), "standsOnGround"),
        Of("chestStands", "A chest stands on the ground.", Subject.Each(PieceKinds.Chest), "standsOnGround"),
        Of("ironCubeStands", "An iron cube stands on the ground.", Subject.Each(PieceKinds.IronCube), "standsOnGround"),
        Of("noCornerTouch", "A thing meets other blocks along a face, never at edges or corners alone.",
            Subject.Each(null), "meetsNothingAtCornersAlone"),
    ];

    private static Criterion Of(string name, string asks, Subject subject, string relation) =>
        Criterion.Complaint(name, CriteriaGroups.Pieces, asks, subject, relation);
}
