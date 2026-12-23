using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how many regions the board has, how wide they are and how long.</summary>
public static class LayoutCriteria
{
    /// <summary>The map has 0 to 3 crossings between the teams.</summary>
    public static readonly Criterion CrossingCount = Report("crossingCount", "The map has 0 to 3 crossings between the teams.",
        "extent count", BoardRegions.Crossing, new Limit("crossings", 0, 3, "regions"), LayoutRules.CrossingCount);

    /// <summary>The map has a limited number of stepping stones a team that both teams reach.</summary>
    public static readonly Criterion SharedSteppingStones = Report("sharedSteppingStones", "The map has a limited number of stepping stones a team that both teams reach.",
        "extent count shared", BoardRegions.SteppingStone, new Limit("shared stepping stones", 0, 4.5, "regions a team"), LayoutRules.SharedSteppingStones, "extent teams");

    /// <summary>Each team has 0 to 2 stepping stones that only it reaches.</summary>
    public static readonly Criterion TeamSteppingStones = Report("teamSteppingStones", "Each team has 0 to 2 stepping stones that only it reaches.",
        "extent count of each team", BoardRegions.SteppingStone, new Limit("team stepping stones", 0, 2, "regions"), LayoutRules.TeamSteppingStones);

    /// <summary>The map has 0 to 6 isolation cuts a team.</summary>
    public static readonly Criterion TeamSideCuts = Report("teamSideCuts", "The map has 0 to 6 isolation cuts a team.",
        "extent count", BoardRegions.IsolationCut, new Limit("isolation cuts", 0, 6, "regions a team"), LayoutRules.TeamSideCuts, "extent teams");

    /// <summary>The map has 0 to 15 holes.</summary>
    public static readonly Criterion HoleCount = Report("holeCount", "The map has 0 to 15 holes.",
        "extent count", BoardRegions.Hole, new Limit("holes", 0, 15, "regions"), LayoutRules.RotationHoles);

    /// <summary>A map with front lines has 1 to 8 of them a team.</summary>
    public static readonly Criterion FrontLineCount = Report("frontLineCount", "A map with front lines has 1 to 8 of them a team.",
        "extent count", BoardRegions.FrontLine, new Limit("front lines", 1, 8, "regions a team"), LayoutRules.FrontlineFaceCount, "extent teams");

    /// <summary>The widest front line of a map with wools is 5 to 80 blocks wide.</summary>
    public static readonly Criterion FrontLineWidth = Complaint("frontLineWidth", "The widest front line of a map with wools is 5 to 80 blocks wide.",
        "extent widest front line", new Limit("front line width", 5, 80, "blocks"), LayoutRules.FrontlineFaceWidth);

    /// <summary>Every front line is at least 15 blocks wide.</summary>
    public static readonly Criterion FrontLineNarrow = Complaint("frontLineNarrow", "Every front line is at least 15 blocks wide.",
        "extent front line width", Limit.Least("front line width", 15, "blocks"), LayoutRules.MinimumFrontline);

    /// <summary>Front lines of 10 blocks or more take a third of the open side of their island.</summary>
    public static readonly Criterion FrontLineShare = Complaint("frontLineShare", "Front lines of 10 blocks or more take at least a third of the open side of their island.",
        "extent front line share", Limit.Least("front line share", 0.333, "of the open side"), LayoutRules.FrontlineShare);

    /// <summary>A hole away from the rooms is at least 12 blocks across.</summary>
    public static readonly Criterion HoleWidth = Complaint("holeWidth", "A hole is at least 12 blocks across at its narrowest, unless a room stands there.",
        "extent hole width", Limit.Least("hole width", 12, "blocks"), LayoutRules.HoleWidth);

    /// <summary>The sides of the two teams of a wool map lie 15 to 40 blocks apart.</summary>
    public static readonly Criterion TeamGapWidth = Complaint("teamGapWidth", "The sides of the two teams of a wool map lie 15 to 40 blocks apart where one zone joins them alone.",
        "distance between teams", new Limit("team gap", 15, 40, "blocks"), LayoutRules.TeamGapWidth);

    /// <summary>Two islands one build zone joins lie 10 to 20 blocks apart.</summary>
    public static readonly Criterion VoidHop = Complaint("voidHop", "Two islands one build zone joins lie 10 to 20 blocks apart.",
        "distance between islands", new Limit("void hop", 10, 20, "blocks"), LayoutRules.VoidHop);

    /// <summary>The narrowest lane to a wool room is 10 to 30 blocks wide.</summary>
    public static readonly Criterion LaneWidth = Complaint("laneWidth", "The narrowest lane to a wool room is 10 to 30 blocks wide.",
        "extent narrowest lane", new Limit("lane width", 10, 30, "blocks"), LayoutRules.LaneWidth);

    /// <summary>The longest lane to a wool room is 20 to 60 blocks long.</summary>
    public static readonly Criterion LaneLength = Complaint("laneLength", "The longest lane to a wool room is 20 to 60 blocks long.",
        "extent longest lane", new Limit("lane length", 20, 60, "blocks"), LayoutRules.LaneLength);

    /// <summary>The middle zone is at least as wide as the players of the map need.</summary>
    public static readonly Criterion MiddleZoneWidth = Complaint("middleZoneWidth", "The middle zone is at least as wide as the players of the map need.",
        "extent middle zone across", Limit.Least("middle zone over needed width", 1, "times"), LayoutRules.ThinMiddle, "extent middle zone needed");

    /// <summary>The middle zone is at most 2 times as long as it is wide.</summary>
    public static readonly Criterion MiddleZoneLength = Complaint("middleZoneLength", "The middle zone is at most 2 times as long as it is wide.",
        "extent middle zone along", Limit.Most("middle zone length over width", 2, "times"), LayoutRules.LongMiddle, "extent middle zone across");

    /// <summary>A build region or water lane is at least 10 blocks wide.</summary>
    public static readonly Criterion CorridorWidth = Complaint("corridorWidth", "Every build region and water lane is at least 10 blocks across its shorter side.",
        "extent zone width", Limit.Least("corridor width", 10, "blocks"), LayoutRules.CorridorWidth);

    /// <summary>An approach wall closes 10 to 20 blocks of ground.</summary>
    public static readonly Criterion ApproachWallMouth = Complaint("approachWallMouth", "An approach wall closes a way 10 to 20 blocks wide.",
        "extent wall mouth", new Limit("approach wall mouth", 10, 20, "blocks"), LayoutRules.ApproachWallEdgeLength);

    /// <summary>The nearest spawn is at least 55 blocks of walk from the crossing.</summary>
    public static readonly Criterion SpawnFromCrossing = Complaint("spawnFromCrossing", "The spawn nearest to the crossing is at least 55 blocks of walk from it.",
        "distance walked to crossing", Limit.Least("spawn to crossing", 55, "blocks"), LayoutRules.SpawnFrontDistance) with { Against = PieceKinds.Spawn };

    /// <summary>The nearest wool is at least 59 blocks of walk from the crossing.</summary>
    public static readonly Criterion WoolOffCrossing = Complaint("woolOffCrossing", "The wool nearest to the crossing of a composed board is at least 59 blocks of walk from it.",
        "distance walked to crossing", Limit.Least("wool to crossing", 59, "blocks"), LayoutRules.WoolFrontFloor) with { Against = PieceKinds.WoolRoom };

    /// <summary>The nearest wool is 22 to 147 blocks of walk from the crossing.</summary>
    public static readonly Criterion WoolFromCrossing = Complaint("woolFromCrossing", "The wool nearest to the crossing is 22 to 147 blocks of walk from it.",
        "distance walked to crossing", new Limit("wool to crossing", 22, 147, "blocks"), LayoutRules.WoolFrontDistance) with { Against = PieceKinds.WoolRoom };

    /// <summary>Every criterion on the regions of the board.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        CrossingCount, SharedSteppingStones, TeamSteppingStones, TeamSideCuts, HoleCount, FrontLineCount,
        FrontLineWidth, LaneWidth, LaneLength, MiddleZoneWidth, MiddleZoneLength,
        FrontLineNarrow, FrontLineShare, HoleWidth, TeamGapWidth, VoidHop, CorridorWidth, ApproachWallMouth,
        SpawnFromCrossing, WoolOffCrossing, WoolFromCrossing,
    ];

    private static Criterion Report(string name, string asks, string reads, string word, Limit limit, string alias, string? over = null) =>
        new(name, CriteriaGroups.Layout, asks, Subject.Map, reads, null, [limit], word, Alias: alias, Over: over);

    private static Criterion Complaint(string name, string asks, string reads, Limit limit, string alias, string? over = null) =>
        new(name, CriteriaGroups.Layout, asks, Subject.Map, reads, Severity.Complaint, [limit], Alias: alias, Over: over);
}
