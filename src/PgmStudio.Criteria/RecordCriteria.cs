using PgmStudio.Build.Stamping;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria judged over the build record alone, with no intent read.</summary>
public static class RecordCriteria
{
    /// <summary>Every record criterion, each naming one relation of the measure catalogue.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        new("markerFloats", ThingKinds.Marker, null, "floats", true, Severity.Complaint),
        new("observerFloorLevel", ThingKinds.Observer, ObserverStandStamper.FloorPart, "liesLevel", true, Severity.Complaint),
        new("observerHoldersStand", ThingKinds.Observer, ObserverStandStamper.HoldersPart, "standsOnGround", true, Severity.Complaint),
        new("observerFloats", ThingKinds.Observer, null, "floatsWithWhatItTouches", true, Severity.Complaint),
        new("observerDecorated", ThingKinds.Observer, ObserverStandStamper.PlatformPart, "present", false, Severity.Complaint),
        new("pedestalStands", ThingKinds.WoolMonument, MonumentStamper.PedestalPart, "standsOnGround", true, Severity.Complaint),
        new("chestStands", ThingKinds.Chest, null, "standsOnGround", true, Severity.Complaint),
        new("ironCubeStands", ThingKinds.IronCube, null, "standsOnGround", true, Severity.Complaint),
        new("noCornerTouch", null, null, "touchesOnlyAtCorners", false, Severity.Complaint),
    ];

    /// <summary>Every criterion judged on every thing it names, or on that thing's part where it names one.</summary>
    public static IReadOnlyList<Judgement> Judge(WorldProvenance record)
    {
        var things = record.Every.Select(entry => entry.Claim.Owner).OfType<StampId>().Distinct().ToList();
        var judgements = new List<Judgement>();
        foreach (var criterion in All)
        {
            var reads = MeasureCatalogue.Relation(criterion.Relation).Of
                ?? throw new InvalidOperationException($"{criterion.Name} names a relation between two subjects.");
            var space = new Space(record);
            foreach (var thing in things.Where(thing => criterion.Kind is { } kind ? thing.Kind == kind : !ThingKinds.OfTheGround.Contains(thing.Kind)))
            {
                var subject = new Subject(thing, criterion.Part);
                if (subject.BlocksIn(record).Count == 0) continue;
                judgements.Add(new(criterion, subject, reads(space, subject) == criterion.Must));
            }
        }
        return judgements;
    }
}
