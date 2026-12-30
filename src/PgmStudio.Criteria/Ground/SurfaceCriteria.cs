using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria over the blocks the ground shows: the snow on it.</summary>
public static class SurfaceCriteria
{
    /// <summary>The most blocks snow stands over each other.</summary>
    public const int SnowHeightMost = 2;

    /// <summary>No column of snow is higher than the limit.</summary>
    public static readonly Criterion SnowShallow = Criterion.Complaint("snow shallow", CriteriaGroups.Ground,
        "No column of the ground holds more than the limit of snow over each other.", Subject.Map,
        new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest), Limit.Most(nameof(SnowHeightMost), SnowHeightMost, MeasureUnit.Blocks))
        with { Against = BlockGroups.Snow, Fix = "For example, set the snow to at most 2 layers over each other." };

    /// <summary>Every surface criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SnowShallow];
}
