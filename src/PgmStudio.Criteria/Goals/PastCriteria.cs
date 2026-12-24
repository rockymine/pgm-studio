using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that players walk past a building and past a spawn, each asked with its columns taken out of the ground.</summary>
public static class PastCriteria
{
    /// <summary>The most blocks a way may grow by round a building.</summary>
    public const int LongerMost = Walk.Detour;

    /// <summary>The narrowest way past a building, in blocks.</summary>
    public const int WideLeast = 8;

    /// <summary>The narrowest way to a wool past a spawn's room, in blocks.</summary>
    public const int SpawnWideLeast = 10;

    /// <summary>No building closes a way or makes it longer than the limit.</summary>
    public static readonly Criterion WayStaysOpen = new("way stays open", CriteriaGroups.Pieces,
        "Each way of a team that leads through a building that is no spawn or wool room has another way round it, longer by no more than the limit.", Subject.Building, new MeasureAsked(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Greatest, MeasuredPlaces.WayRound),
        Severity.Decline, [Limit.Most(nameof(LongerMost), LongerMost, MeasureUnit.Blocks)], Alias: DressingRules.WayThrough);

    /// <summary>The way round a building asks for no block.</summary>
    public static readonly Criterion LandLeadsPast = Criterion.Complaint("land leads past", CriteriaGroups.Pieces,
        "The way round a building that is no spawn or wool room asks a team for no more blocks than the way through it.", Subject.Building, new MeasureAsked(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.WayRound)) with { Alias = DressingRules.SpansTheLand };

    /// <summary>The way past a building is as wide as the limit.</summary>
    public static readonly Criterion WayPastWide = Criterion.Complaint("way past wide", CriteriaGroups.Pieces,
        "Each way of a team that leads past a building that is no spawn or wool room is as wide beside it as the limit.", Subject.Building, new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.WayRound),
        Limit.Least(nameof(WideLeast), WideLeast, MeasureUnit.Blocks)) with { Alias = DressingRules.PassAround };

    /// <summary>The way to a wool past a spawn is as wide as the limit.</summary>
    public static readonly Criterion SpawnOffWoolWay = Criterion.Complaint("spawn off wool way", CriteriaGroups.Goals,
        "Each way to a wool that leads past the room of a spawn is as wide beside it as the limit.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.WayRound),
        Limit.Least(nameof(SpawnWideLeast), SpawnWideLeast, MeasureUnit.Blocks)) with { Against = PieceKinds.WoolRoom, Alias = LayoutRules.SpawnOnWoolRoute };

    /// <summary>Every criterion of the way past a piece.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WayStaysOpen, LandLeadsPast, WayPastWide, SpawnOffWoolWay];
}
