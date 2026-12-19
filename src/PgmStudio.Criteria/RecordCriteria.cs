using PgmStudio.Build.Stamping;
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
        Of("markerFloats", "A marker floats with no block within one step.", ThingKinds.Marker, null, "floats", true),
        Of("observerFloorLevel", "An observer stand's floor lies level with the ground beside it.",
            ThingKinds.Observer, ObserverStandStamper.FloorPart, "liesLevel", true),
        Of("observerHoldersStand", "An observer stand's sign holders stand on the ground.",
            ThingKinds.Observer, ObserverStandStamper.HoldersPart, "standsOnGround", true),
        Of("observerFloats", "An observer stand and all it touches keep clear of the ground.",
            ThingKinds.Observer, null, "floatsWithWhatItTouches", true),
        Of("observerDecorated", "An observer stand is decorated by the map, not by the default platform.",
            ThingKinds.Observer, ObserverStandStamper.PlatformPart, "present", false),
        Of("pedestalStands", "A wool monument's pedestal stands on the ground.",
            ThingKinds.WoolMonument, MonumentStamper.PedestalPart, "standsOnGround", true),
        Of("chestStands", "A chest stands on the ground.", ThingKinds.Chest, null, "standsOnGround", true),
        Of("ironCubeStands", "An iron cube stands on the ground.", ThingKinds.IronCube, null, "standsOnGround", true),
        Of("noCornerTouch", "A thing meets other blocks along a face, never at edges or corners alone.",
            null, null, "touchesOnlyAtCorners", false),
    ];

    private static Criterion Of(string name, string asks, string? kind, string? part, string relation, bool must) =>
        new(name, asks, kind, relation, Severity.Complaint, Part: part, Must: must);

    /// <summary>Every criterion judged on every thing it names, or on that thing's part where it names one.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record)
    {
        var things = Subject.Things(record);
        var space = new Space(record);
        var judgements = new List<Judgement>();
        foreach (var criterion in All)
        {
            var reads = MeasureCatalogue.Relation(criterion.Reads!).Of
                ?? throw new InvalidOperationException($"{criterion.Name} names a relation between two subjects.");
            foreach (var thing in things.Where(thing => criterion.Kind is { } kind ? thing.Kind == kind : !ThingKinds.OfTheGround.Contains(thing.Kind)))
            {
                var subject = new Subject(thing, criterion.Part);
                var blocks = subject.BlocksIn(record);
                if (blocks.Count == 0) continue;
                var met = reads(space, subject) == criterion.Must;
                judgements.Add(criterion.Judged(thing.ToString(), met,
                    met ? [] : [.. blocks.SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))]));
            }
        }
        return judgements;
    }
}
