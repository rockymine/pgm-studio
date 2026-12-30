using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a form lies against its hub by its entries and by nothing else that matters.</summary>
public static class DockCriteria
{
    private static readonly MeasureAsked Shared = new(MeasureName.Extent, MeasureWay.Overlap, MeasureValue.Count);

    /// <summary>Every entry of a form lies on the side its hub lies at.</summary>
    public static readonly Criterion EntryAtTheHub = Criterion.Complaint("entry at the hub", CriteriaGroups.Layout,
        "Every entry of a form lies on the side its hub lies at.", Subject.Region(LayoutRoles.Entry), Shared,
        Limit.Least("columns shared", 1, MeasureUnit.Columns)) with { Against = LayoutRoles.DockedSide, Fix = "For example, turn the form until its entry lies on the hub's side." };

    /// <summary>The room of a form keeps off the side its hub lies at.</summary>
    public static readonly Criterion RoomOffTheHub = Criterion.Complaint("room off the hub", CriteriaGroups.Layout,
        "The room of a form keeps off the side its hub lies at.", Subject.Region(LayoutRoles.FormRoom), Shared,
        Limit.Most("columns shared", 0, MeasureUnit.Columns)) with { Against = LayoutRoles.DockedSide, Fix = "For example, move the room to a side of the form away from the hub." };

    /// <summary>Every dock criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [EntryAtTheHub, RoomOffTheHub];
}
