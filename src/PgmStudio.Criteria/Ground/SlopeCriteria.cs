using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on the angle of the ground a piece is placed on.</summary>
public static class SlopeCriteria
{
    /// <summary>The steepest ground a boulder lies on, in degrees.</summary>
    public const int BoulderMost = 60;

    /// <summary>The steepest ground a house stands on without a report, in degrees.</summary>
    public const int HouseMost = 20;

    private static readonly MeasureAsked GroundUnder = new(MeasureName.HeightDifference, MeasureWay.Underneath, MeasureValue.Greatest);

    /// <summary>A boulder lies on ground of at most 60 degrees, at every column under it.</summary>
    public static readonly Criterion BoulderOffSteepGround = new("boulder off steep ground", CriteriaGroups.Pieces,
        "The ground under every column of a boulder is inclined at most 60 degrees.", Subject.Region(LayoutRoles.BoulderSite), GroundUnder, Severity.Decline,
        [Limit.Most(nameof(BoulderMost), BoulderMost, MeasureUnit.Degrees)], Alias: DressingRules.BoulderOnAFace);

    /// <summary>A house stands on ground of at most 20 degrees; a report only.</summary>
    public static readonly Criterion HouseOnGentleGround = new("house on gentle ground", CriteriaGroups.Pieces,
        "The ground under a house is inclined at most 20 degrees.", Subject.Each(PieceKinds.House), GroundUnder, null,
        [Limit.Most(nameof(HouseMost), HouseMost, MeasureUnit.Degrees)]);

    private static readonly MeasureAsked RiseUnder = new(MeasureName.HeightDifference, MeasureWay.Underneath, MeasureValue.Spread);

    /// <summary>How far the ground rises under a house without a complaint, in blocks.</summary>
    public const int SettleMost = 3;

    /// <summary>The ground under a house rises less than the house is high.</summary>
    public static readonly Criterion HouseNotBuried = new("site not level", CriteriaGroups.Pieces,
        "The ground under a house rises less than the house is high.", Subject.Region(LayoutRoles.HousePlan), RiseUnder, Severity.Decline,
        [Limit.Most("house height", 0.999, MeasureUnit.Times)], Alias: DressingRules.SiteNotLevel, Over: new Divisor(new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest)));

    /// <summary>The ground under a house rises at most <see cref="SettleMost"/> blocks.</summary>
    public static readonly Criterion HouseNotDugDeep = Criterion.Complaint("site dug", CriteriaGroups.Pieces,
        "The ground under a house rises at most SettleMost blocks, which is how deep it digs.", Subject.Region(LayoutRoles.HousePlan), RiseUnder,
        Limit.Most(nameof(SettleMost), SettleMost, MeasureUnit.Blocks)) with { Alias = DressingRules.SiteDug };

    /// <summary>Every slope criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [BoulderOffSteepGround, HouseOnGentleGround, HouseNotBuried, HouseNotDugDeep];
}
