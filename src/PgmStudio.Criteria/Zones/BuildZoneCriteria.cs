using PgmStudio.Geom.Algorithms;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a build zone is judged by over the built world and what the intent states.</summary>
public static class BuildZoneCriteria
{
    /// <summary>A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.</summary>
    public static readonly Criterion ZoneOverVoid = Criterion.Complaint("zoneOverVoid", CriteriaGroups.Zones,
        "A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.ZoneOverVoid));

    /// <summary>Two zone pieces never meet at a corner alone, which leaves no face to place a block against.</summary>
    public static readonly Criterion ZonesShareAFace = Criterion.Complaint("zonesShareAFace", CriteriaGroups.Zones,
        "Two zone pieces never meet at a corner alone, which leaves no face to place a block against.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.Corner));

    /// <summary>Each end of the middle zone reaches the front's end, or lines up with a mid island's edge.</summary>
    public static readonly Criterion ZoneClosesFront = Criterion.Complaint("zoneClosesFront", CriteriaGroups.Zones,
        "Each end of the middle zone reaches the front's end, or lines up with a mid island's edge.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.ZoneEnds),
        Limit.Most(nameof(ZoneFront.EndSlack), ZoneFront.EndSlack, MeasureUnit.Blocks));

    /// <summary>Coasts facing each other over the front's rows have a zone across the void between them.</summary>
    public static readonly Criterion CrossingHasZone = Criterion.Complaint("crossingHasZone", CriteriaGroups.Zones,
        "Coasts facing each other over the front's rows have a zone across the void between them.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.Coasts),
        Limit.Most(nameof(ZoneFront.CrossingRows), ZoneFront.CrossingRows - 1, MeasureUnit.Blocks));

    /// <summary>A player walks from some spawn to beside a zone piece without placing a block.</summary>
    public static readonly Criterion ZoneReachable = Criterion.Complaint("zoneReachable", CriteriaGroups.Zones,
        "A player walks from some spawn to beside a zone piece without placing a block.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Distance, MeasureWay.Walk, MeasureValue.Least, MeasuredPlaces.ZoneEdge));

    /// <summary>A zone piece keeps void between itself and every spawn room, and a middle piece keeps clear of wool rooms.</summary>
    public static readonly Criterion ZoneOffObjectives = Criterion.Complaint("zoneOffObjectives", CriteriaGroups.Zones,
        "A zone piece keeps void between itself and every spawn room, and a middle piece keeps clear of wool rooms.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.Room), Limit.Least(nameof(WoolClearance), WoolClearance, MeasureUnit.Blocks));

    /// <summary>No strip of void narrower than <see cref="ZoneGaps.Reach"/> lies between a coast and a zone where nobody may build.</summary>
    public static readonly Criterion NoVoidSlit = Criterion.Complaint("noVoidSlit", CriteriaGroups.Zones,
        "No strip of void narrower than the gap reach lies between a coast and a zone where nobody may build.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Slits),
        Limit.Least(nameof(ZoneGaps.Reach), ZoneGaps.Reach, MeasureUnit.Blocks));

    /// <summary>A pit of void closed in by ground lies wholly inside the build zone or wholly outside it.</summary>
    public static readonly Criterion PitWhollyZoned = Criterion.Complaint("pitWhollyZoned", CriteriaGroups.Zones,
        "A pit of void closed in by ground lies wholly inside the build zone or wholly outside it.", Subject.Region(PieceKinds.BuildArea), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Pits));

    /// <summary>How near a middle zone piece may come to a wool's room, in blocks.</summary>
    public const int WoolClearance = 10;

    /// <summary>Every build zone criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [ZoneOverVoid, ZonesShareAFace, ZoneClosesFront, CrossingHasZone, ZoneReachable, ZoneOffObjectives, NoVoidSlit, PitWhollyZoned];
}
