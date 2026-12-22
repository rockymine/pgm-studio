using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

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

    /// <summary>Every criterion judged on every thing it names, or on that thing's part where it names one.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        var record = space.Record;
        var things = Subject.Things(record);
        var judgements = new List<Judgement>();
        foreach (var criterion in All)
        {
            var reads = MeasureCatalogue.Relation(criterion.Reads!).Of
                ?? throw new InvalidOperationException($"{criterion.Name} names a relation between two subjects.");
            foreach (var thing in things.Where(thing => criterion.Subject.Word is { } kind ? thing.Kind == kind : !thing.OfTheGround))
            {
                var subject = new Subject(thing, criterion.Subject.Part);
                var blocks = subject.BlocksIn(record);
                if (blocks.Count == 0) continue;
                var met = reads(space, subject);
                judgements.Add(criterion.Judged(subject, met,
                    met ? [] : [.. blocks.SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))]));
            }
        }
        return judgements;
    }
}
