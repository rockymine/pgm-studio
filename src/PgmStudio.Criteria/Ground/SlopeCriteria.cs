using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on the angle of the ground a piece is placed on.</summary>
public static class SlopeCriteria
{
    /// <summary>The steepest ground a boulder lies on, in degrees.</summary>
    public const int BoulderMost = 45;

    /// <summary>The steepest ground a house stands on without a report, in degrees.</summary>
    public const int HouseMost = 20;

    /// <summary>The steepest ground that is no cliff where its theme states no angle, in degrees.</summary>
    public const int ThemeMost = 29;

    private static readonly MeasureAsked GroundUnder = new(MeasureName.HeightDifference, MeasureWay.Underneath, MeasureValue.Greatest);

    /// <summary>A boulder lies on ground of at most 45 degrees.</summary>
    public static readonly Criterion BoulderOffTheFace = new("boulder off the face", CriteriaGroups.Pieces,
        "The ground a boulder is placed on is inclined at most 45 degrees.", Subject.Region(LayoutRoles.BoulderSite), GroundUnder, Severity.Decline,
        [Limit.Most(nameof(BoulderMost), BoulderMost, MeasureUnit.Degrees)], Alias: DressingRules.BoulderOnAFace);

    /// <summary>A boulder lies on ground its theme does not paint as a cliff.</summary>
    /// <param name="most">The steepest ground the theme does not paint as a cliff, in degrees.</param>
    public static Criterion BoulderOffTheCliff(int most) => Criterion.Complaint("boulder off the cliff", CriteriaGroups.Pieces,
        "The ground a boulder is placed on is less inclined than what its theme paints as a cliff.", Subject.Region(LayoutRoles.BoulderSite), GroundUnder,
        Limit.Most(nameof(ThemeMost), most, MeasureUnit.Degrees)) with { Alias = DressingRules.BoulderOnAFace };

    /// <summary>A house stands on ground of at most 20 degrees; a report only.</summary>
    public static readonly Criterion HouseOnGentleGround = new("house on gentle ground", CriteriaGroups.Pieces,
        "The ground under a house is inclined at most 20 degrees.", Subject.Each(PieceKinds.House), GroundUnder, null,
        [Limit.Most(nameof(HouseMost), HouseMost, MeasureUnit.Degrees)]);

    /// <summary>Every slope criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [BoulderOffTheFace, BoulderOffTheCliff(ThemeMost), HouseOnGentleGround];
}
