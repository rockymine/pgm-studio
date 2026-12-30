using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criterion that the land on an attacker's way to a wool narrows to no neck far thinner than the land beyond it.</summary>
public static class NeckCriteria
{
    /// <summary>The land beyond a neck at fault is at least this many times as wide as the neck.</summary>
    public const int Contrast = 6;

    /// <summary>No neck on the way to a wool, off the build zone, is a sixth of the land beyond.</summary>
    public static readonly Criterion WoolNeckContrast = Criterion.Complaint("wool neck contrast", CriteriaGroups.Zones,
        "No neck on the way to a wool, off the build zone, is a sixth of the land beyond.", Subject.Each(PieceKinds.WoolRoom), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Ratio, MeasuredPlaces.Neck),
        Limit.Most(nameof(Contrast), Contrast - 1, MeasureUnit.Times)) with { Against = new Other(PieceKinds.Spawn, Whose.Enemy), Fix = "For example, widen the ground at the neck." };

    /// <summary>Every neck criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WoolNeckContrast];
}
