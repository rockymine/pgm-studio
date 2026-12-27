using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on the pieces a match is played on, over what is stated of them.</summary>
public static class PlayCriteria
{
    private static readonly MeasureAsked Shared = new(MeasureName.Extent, MeasureWay.Overlap, MeasureValue.Count);

    private static readonly Limit NoColumn = Limit.Most("shared ground", 0, MeasureUnit.Columns);

    /// <summary>Two control points share no column.</summary>
    public static readonly Criterion PointsApart = Criterion.Complaint("points share ground", CriteriaGroups.Goals,
        "Two control points share no column.", Subject.Region(LayoutRoles.ControlPad), Shared, NoColumn)
        with { Against = LayoutRoles.ControlPad, Alias = ObjectiveRules.PointsShareGround };

    /// <summary>A score box stands on no control point.</summary>
    public static readonly Criterion ScoreBoxOffPoints = Criterion.Complaint("score box on a point", CriteriaGroups.Goals,
        "A score box stands on no control point.", Subject.Region(LayoutRoles.ScoreBoxPlan), Shared, NoColumn)
        with { Against = LayoutRoles.ControlPad, Alias = ObjectiveRules.ScoreBoxOnPoint };

    /// <summary>A water lane covers no drawn ground.</summary>
    public static readonly Criterion LaneOverVoid = Criterion.Complaint("water lane over ground", CriteriaGroups.Zones,
        "A water lane covers no drawn ground.", Subject.Region(LayoutRoles.LaneArea), Shared, NoColumn)
        with { Against = LayoutRoles.DrawnGround, Alias = LayoutRules.WaterLaneOverGround };

    /// <summary>A build zone neither covers nor abuts the region of a spawn.</summary>
    public static readonly Criterion ZoneOffSpawns = Criterion.Complaint("zone touches a spawn", CriteriaGroups.Zones,
        "A build zone or water lane neither covers nor abuts the region of a spawn.", Subject.Region(LayoutRoles.ZoneArea), Shared, NoColumn)
        with { Against = LayoutRoles.SpawnReach, Alias = LayoutRules.ZoneTouchesSpawn };

    /// <summary>A control point is 3 to 15 blocks across.</summary>
    public static readonly Criterion PointSize = Criterion.Complaint("point size", CriteriaGroups.Goals,
        "A control point is 3 to 15 blocks across.", Subject.Region(LayoutRoles.StatedPointSize), new MeasureAsked(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest),
        new Limit("point size", ObjectiveDefaults.MinControlPointSize, ObjectiveDefaults.MaxControlPointSize, MeasureUnit.Blocks))
        with { Alias = ObjectiveRules.PointSize };

    /// <summary>A floor raised in a hall keeps 3 blocks to the roof.</summary>
    public static readonly Criterion RaisedFloorUnderRoof = new("floor too near the roof", CriteriaGroups.Ground,
        "A floor raised in a hall keeps 3 blocks to the roof.", Subject.Region(LayoutRoles.RaisedHall), new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest),
        Severity.Refusal, [EnclosureLimits.LowerClearance], Alias: SketchRules.FloorNearsRoof);

    /// <summary>Every one of them.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PointsApart, ScoreBoxOffPoints, LaneOverVoid, ZoneOffSpawns, PointSize, RaisedFloorUnderRoof];
}
