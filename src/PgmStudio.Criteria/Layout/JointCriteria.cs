using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that two rectangles of one house meet as a hall and a wing.</summary>
public static class JointCriteria
{
    private static readonly MeasureAsked Ridges = new(MeasureName.Extent, MeasureWay.Contact, MeasureValue.Count);

    /// <summary>Two wings of a house share no block.</summary>
    public static readonly Criterion WingsShareNoBlock = Criterion.Complaint("wings share no block", CriteriaGroups.Layout,
        "Two wings of a house share no block.", Subject.Region(LayoutRoles.Wing), new MeasureAsked(MeasureName.Extent, MeasureWay.Overlap, MeasureValue.Count),
        Limit.Most("columns shared", 0, MeasureUnit.Columns)) with { Against = LayoutRoles.Wing, Alias = WingJointRules.Overlapping };

    /// <summary>Two wings that touch do so over the whole of the shorter side.</summary>
    public static readonly Criterion WingsShareAWholeSide = Criterion.Complaint("wings share a whole side", CriteriaGroups.Layout,
        "Two wings of a house that touch do so over the whole of the shorter side.", Subject.Region(LayoutRoles.Wing), new MeasureAsked(MeasureName.Extent, MeasureWay.Contact, MeasureValue.Ratio),
        Limit.Least("side shared", 1, MeasureUnit.Share)) with { Against = LayoutRoles.Wing, Alias = WingJointRules.PartialEdge };

    /// <summary>The ridges of two wings that touch do not both run along the shared side.</summary>
    public static readonly Criterion RidgesNotSideBySide = Criterion.Complaint("ridges not side by side", CriteriaGroups.Layout,
        "The ridges of two wings that touch do not both run along the shared side.", Subject.Region(LayoutRoles.Wing), Ridges,
        Limit.Most("ridges along the side", 1, MeasureUnit.Count, "ridges")) with { Against = LayoutRoles.Wing, Alias = WingJointRules.SideBySide };

    /// <summary>The ridges of two wings that touch do not both run into the shared side.</summary>
    public static readonly Criterion RidgesNotEndToEnd = Criterion.Complaint("ridges not end to end", CriteriaGroups.Layout,
        "The ridges of two wings that touch do not both run into the shared side.", Subject.Region(LayoutRoles.Wing), Ridges,
        Limit.Least("ridges along the side", 1, MeasureUnit.Count, "ridges")) with { Against = LayoutRoles.Wing, Alias = WingJointRules.EndToEnd };

    /// <summary>A wing is at most as long along the shared side as its hall is deep behind it.</summary>
    public static readonly Criterion WingNoLongerThanItsHall = Criterion.Complaint("wing no longer than its hall", CriteriaGroups.Layout,
        "A wing is at most as long along the side it shares with its hall as the hall is deep behind that side.", Subject.Region(LayoutRoles.Wing),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Contact, MeasureValue.Greatest), Limit.Most("wing over hall", 1, MeasureUnit.Times)) with
    {
        Against = LayoutRoles.Hall, Over = new Divisor(new MeasureAsked(MeasureName.Extent, MeasureWay.Depth, MeasureValue.Greatest), LayoutRoles.Hall),
        Alias = WingJointRules.WingOvertops,
    };

    /// <summary>Every joint criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WingsShareNoBlock, WingsShareAWholeSide, RidgesNotSideBySide, RidgesNotEndToEnd, WingNoLongerThanItsHall];
}
