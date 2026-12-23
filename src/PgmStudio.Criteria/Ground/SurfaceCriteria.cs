using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria over the blocks the ground shows: the snow on it and the team colours in it.</summary>
public static class SurfaceCriteria
{
    /// <summary>The least share of the blocks under snow that snow may lie on.</summary>
    public const int SnowCarriedLeast = 1;

    /// <summary>The most blocks snow stands over each other.</summary>
    public const int SnowHeightMost = 2;

    /// <summary>The largest share of shared ground in the colour of a team.</summary>
    public const double TeamColourMost = 0.05;

    /// <summary>Snow lies on whole blocks or on snow.</summary>
    public static readonly Criterion SnowCarried = Criterion.Complaint("snow carried", CriteriaGroups.Ground,
        "Snow lies on blocks that fill their cube, leaves among them, or on snow, and on no fluid.", Subject.Each(PieceKinds.Snow),
        new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Ratio), Limit.Least(nameof(SnowCarriedLeast), SnowCarriedLeast, MeasureUnit.Share))
        with { Against = BlockGroups.CarriesSnow };

    /// <summary>No column of snow is higher than the limit.</summary>
    public static readonly Criterion SnowShallow = Criterion.Complaint("snow shallow", CriteriaGroups.Ground,
        "No column of the ground holds more than the limit of snow over each other.", Subject.Map,
        new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest), Limit.Most(nameof(SnowHeightMost), SnowHeightMost, MeasureUnit.Blocks))
        with { Against = BlockGroups.Snow };

    /// <summary>Ground more than one team spawns on wears no team's colour.</summary>
    public static readonly Criterion SharedGroundNeutral = Criterion.Complaint("shared ground neutral", CriteriaGroups.Ground,
        "An island with the spawns of more than one team shows at most the limit of blocks in the colour of a team.", Subject.Region(PlayRegions.SharedGround),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio), Limit.Most(nameof(TeamColourMost), TeamColourMost, MeasureUnit.Share))
        with { Against = new Other(BlockGroups.TeamColours, Whose.Each) };

    /// <summary>Every surface criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SnowCarried, SnowShallow, SharedGroundNeutral];
}
