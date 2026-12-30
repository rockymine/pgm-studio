using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that the ways between spawns and goals are wide enough and ask little climbing.</summary>
public static class WayCriteria
{
    /// <summary>The blocks across a way is wide.</summary>
    public const int WidthLeast = 4;

    /// <summary>The most blocks placed at one place of a way.</summary>
    public const int ClimbMost = 3;

    /// <summary>Every way from a spawn to a goal, and between a team's own goals, is as wide as the limit.</summary>
    public static readonly Criterion WayWideEnough = Criterion.Complaint("way wide enough", CriteriaGroups.Goals,
        "A way from a spawn or goal, 3 blocks high, is as wide as the limit.", Subject.Map,
        new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Way),
        Limit.Least(nameof(WidthLeast), WidthLeast, MeasureUnit.Blocks)) with { Ways = WayQuestion.Studio, Fix = "For example, widen the ground at the narrowest place of the way." };

    /// <summary>No place of a way between spawns and goals takes more blocks than allowed.</summary>
    public static readonly Criterion WayClimbsLittle = Criterion.Complaint("way climbs little", CriteriaGroups.Goals,
        "The blocks placed at one place of a way stay within the limit.", Subject.Map,
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Greatest, MeasuredPlaces.OnePlaceOnAWay),
        Limit.Most(nameof(ClimbMost), ClimbMost, MeasureUnit.Count, "blocks")) with { Ways = WayQuestion.Studio, Fix = "For example, add a stair at the place where the way takes the most blocks." };

    /// <summary>Every criterion on the ways.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WayWideEnough, WayClimbsLittle];
}
