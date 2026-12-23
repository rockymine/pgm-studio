using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that players walk without a jump or a fall.</summary>
public static class StepCriteria
{
    /// <summary>The most blocks a step may climb or fall.</summary>
    public const int StepMost = Step.MaxWalk;

    /// <summary>The careful walk of a team holds no step past the limit.</summary>
    public static readonly Criterion WayStepsWalked = Report("way steps walked", CriteriaGroups.Goals,
        "The careful walk of a team to each spawn and goal climbs and falls within the limit at every step.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.CarefulWalk, MeasureValue.Greatest, MeasuredPlaces.Step));

    /// <summary>A shape that climbs is stepped off at both ends.</summary>
    public static readonly Criterion FlightArrives = Report("flight arrives", CriteriaGroups.Pieces,
        "A drawn shape that climbs meets other ground within the limit at its low and its high end.", Subject.Each(PieceKinds.Shape), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Least, MeasuredPlaces.ShapeEnd));

    /// <summary>The ground beside an entry plate is within a step of it.</summary>
    public static readonly Criterion EntryPlateLevel = Report("entry plate level", CriteriaGroups.Pieces,
        "The flat entry plate of an enclosure lies on ground, and the ground beside it is within the limit of its height.", Subject.Region(PlayRegions.EntryPlate), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Greatest, MeasuredPlaces.Edge));

    /// <summary>A player leaves a spawn's room by steps within the limit.</summary>
    public static readonly Criterion SpawnExitWalked = Report("spawn exit walked", CriteriaGroups.Goals,
        "A way out of the room of each spawn climbs and falls within the limit at every step.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.WalkOnFoot, MeasureValue.Least, MeasuredPlaces.Step))
        with { Verdict = Severity.Complaint, Alias = LayoutRules.SpawnExitStep };

    /// <summary>Every criterion of a single step.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WayStepsWalked, FlightArrives, EntryPlateLevel, SpawnExitWalked];

    private static Criterion Report(string name, string group, string asks, Subject subject, MeasureAsked reads) =>
        new(name, group, asks, subject, reads, null, [Limit.Most(nameof(StepMost), StepMost, MeasureUnit.Blocks)]);
}
