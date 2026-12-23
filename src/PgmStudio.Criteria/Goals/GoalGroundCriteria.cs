using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on what lies under a monument and under a wool monument.</summary>
public static class GoalGroundCriteria
{
    /// <summary>A monument that floats has its bedrock plate under it.</summary>
    public static readonly Criterion MonumentOverPlate = new("monument over plate", CriteriaGroups.Goals,
        "A monument that floats has a 5 by 5 bedrock plate 3 blocks under the top block of its ground.", Subject.Map,
        new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.MonumentPlate), null, [Limit.Most("blocks missing", 0, MeasureUnit.Count, "blocks")], Alias: LayoutRules.MonumentPlatform);

    /// <summary>The ground between a monument and its plate is solid.</summary>
    public static readonly Criterion MonumentOnSolidGround = new("monument on solid ground", CriteriaGroups.Goals,
        "No air or fluid lies between the plate of a monument and the top of its ground.", Subject.Map,
        new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.OverThePlate), null, [Limit.Most("blocks hollow", 0, MeasureUnit.Count, "blocks")], Alias: LayoutRules.MonumentPlatform);

    /// <summary>A wool monument stands over ground.</summary>
    public static readonly Criterion WoolMonumentOverGround = new("wool monument over ground", CriteriaGroups.Goals,
        "A wool monument has ground in its column.", Subject.Each(PieceKinds.WoolMonument, StampParts.Pedestal),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Void), Severity.Refusal, [Limit.Most("columns over void", 0, MeasureUnit.Columns)], Alias: ObjectiveRules.WoolMonumentOverVoid);

    /// <summary>Every criterion on the ground under a goal.</summary>
    public static readonly IReadOnlyList<Criterion> All = [MonumentOverPlate, MonumentOnSolidGround, WoolMonumentOverGround];
}
