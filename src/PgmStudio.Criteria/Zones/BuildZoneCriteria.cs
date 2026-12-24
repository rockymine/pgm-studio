using PgmStudio.Geom.Algorithms;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a build zone is judged by over the built world and what the intent states.</summary>
public static class BuildZoneCriteria
{
    /// <summary>A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.</summary>
    public static readonly Criterion ZoneOverVoid = Criterion.Complaint("zone over void", CriteriaGroups.Zones,
        "A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.ZoneOverVoid));

    /// <summary>Two zone pieces never meet at a corner alone, which leaves no face to place a block against.</summary>
    public static readonly Criterion ZonesShareAFace = Criterion.Complaint("zones share a face", CriteriaGroups.Zones,
        "Two zone pieces never meet at a corner alone, which leaves no face to place a block against.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.Corner));

    /// <summary>The ground and zones that cross the front between two teams span at least <see cref="CrossedLeast"/> of it.</summary>
    public static readonly Criterion FrontIsCrossed = Criterion.Complaint("front is crossed", CriteriaGroups.Zones,
        "The ground and zones that cross the front between two teams span at least 60 percent of it.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Ratio, MeasuredPlaces.CrossedFront),
        Limit.Least(nameof(CrossedLeast), CrossedLeast, MeasureUnit.Share));

    /// <summary>A straight coast at the front faces land across a zone, save <see cref="OpenMost"/> blocks in a row.</summary>
    public static readonly Criterion StraightFrontCovered = Criterion.Complaint("straight front covered", CriteriaGroups.Zones,
        "A straight coast that a middle zone meets faces the land ahead across a zone, save 3 blocks in a row.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.OpenFront),
        Limit.Most(nameof(OpenMost), OpenMost, MeasureUnit.Blocks));

    /// <summary>A build zone ends where the land it touches ends.</summary>
    public static readonly Criterion ZoneEndsWithLand = Criterion.Complaint("zone ends with land", CriteriaGroups.Zones,
        "A build zone runs no block past the land it touches.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.PastTheLand),
        Limit.Most("past the land", 0, MeasureUnit.Blocks)) with { Alias = LayoutRules.ZoneOverhang };

    /// <summary>A player walks from some spawn to beside a zone piece without placing a block.</summary>
    public static readonly Criterion ZoneReachable = Criterion.Complaint("zone reachable", CriteriaGroups.Zones,
        "A player walks from some spawn to beside a zone piece without placing a block.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Least, MeasuredPlaces.ZoneEdge));

    /// <summary>A zone piece keeps void between itself and every spawn room, and a middle piece keeps clear of wool rooms.</summary>
    public static readonly Criterion ZoneOffObjectives = Criterion.Complaint("zone off objectives", CriteriaGroups.Zones,
        "A zone piece keeps void between itself and every spawn room, and a middle piece keeps clear of wool rooms.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.Room), Limit.Least(nameof(WoolClearance), WoolClearance, MeasureUnit.Blocks)) with { Against = Other.AnyOf(PieceKinds.HouseUses) };

    /// <summary>No void narrower than <see cref="ZoneGaps.Reach"/> parts a coast from a zone or a wool's room.</summary>
    public static readonly Criterion NoVoidSlit = Criterion.Complaint("no void slit", CriteriaGroups.Zones,
        "No strip of void where nobody may build, narrower than the gap reach, lies between a coast and a zone or a wool's room.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Slits),
        Limit.Least(nameof(ZoneGaps.Reach), ZoneGaps.Reach, MeasureUnit.Blocks));

    /// <summary>A pit of void closed in by ground lies wholly inside the build zone or wholly outside it.</summary>
    public static readonly Criterion PitWhollyZoned = Criterion.Complaint("pit wholly zoned", CriteriaGroups.Zones,
        "A pit of void closed in by ground lies wholly inside the build zone or wholly outside it.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Pits));

    /// <summary>The least share of the front from its first crossing to its last.</summary>
    public const double CrossedLeast = 0.6;

    /// <summary>The most blocks in a row of a straight front that may face land across no zone.</summary>
    public const int OpenMost = 3;

    /// <summary>How near a middle zone piece may come to a wool's room, in blocks.</summary>
    public const int WoolClearance = 10;

    /// <summary>Every build zone criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [ZoneOverVoid, ZonesShareAFace, FrontIsCrossed, StraightFrontCovered, ZoneEndsWithLand, ZoneReachable, ZoneOffObjectives, NoVoidSlit, PitWhollyZoned];
}
