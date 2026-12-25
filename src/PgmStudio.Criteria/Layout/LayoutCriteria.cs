using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how many regions the board has, how wide they are and how long.</summary>
public static class LayoutCriteria
{
    private static readonly MeasureAsked Regions = new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Regions);

    private static readonly Divisor Teams = new(new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Teams));

    private static readonly MeasureAsked Walked = new(MeasureName.Distance, MeasureWay.ShortestWalk, MeasureValue.Least);

    private static readonly Other OwnSpawn = new(PieceKinds.Spawn, Whose.Own);

    /// <summary>Two parts of the ground never meet at a corner alone.</summary>
    public static readonly Criterion LandMeetsByEdge = Criterion.Complaint("land meets by edge", CriteriaGroups.Layout,
        "Two parts of the ground never meet at a corner alone.", Subject.Region(BoardRegions.Island),
        new MeasureAsked(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.Corner), Limit.Most("corners met", 0, MeasureUnit.Count, "pieces"))
        with { Against = BoardRegions.Island, Alias = BoardRules.CornerContact };

    /// <summary>The map has 0 to 3 crossings between the teams.</summary>
    public static readonly Criterion CrossingCount = Report("crossing count", "The map has 0 to 3 crossings between the teams.",
        Regions, BoardRegions.Crossing, new Limit("crossings", 0, 3, MeasureUnit.Count, "regions"), LayoutRules.CrossingCount);

    /// <summary>The map has a limited number of stepping stones a team that both teams reach.</summary>
    public static readonly Criterion SharedSteppingStones = Report("shared stepping stones", "The map has a limited number of stepping stones a team that both teams reach.",
        Regions, new Other(BoardRegions.SteppingStone, Whose.Shared), new Limit("shared stepping stones a team", 0, 4.5, MeasureUnit.Times), LayoutRules.SharedSteppingStones, Teams);

    /// <summary>Each team has 0 to 2 stepping stones that only it reaches.</summary>
    public static readonly Criterion TeamSteppingStones = Report("team stepping stones", "Each team has 0 to 2 stepping stones that only it reaches.",
        Regions, new Other(BoardRegions.SteppingStone, Whose.Each), new Limit("team stepping stones", 0, 2, MeasureUnit.Count, "regions"), LayoutRules.TeamSteppingStones);

    /// <summary>The map has 0 to 6 isolation cuts a team.</summary>
    public static readonly Criterion TeamSideCuts = Report("team side cuts", "The map has 0 to 6 isolation cuts a team.",
        Regions, BoardRegions.IsolationCut, new Limit("isolation cuts a team", 0, 6, MeasureUnit.Times), LayoutRules.TeamSideCuts, Teams);

    /// <summary>The map has 0 to 15 holes.</summary>
    public static readonly Criterion HoleCount = Report("hole count", "The map has 0 to 15 holes.",
        Regions, BoardRegions.Hole, new Limit("holes", 0, 15, MeasureUnit.Count, "regions"), LayoutRules.RotationHoles);

    /// <summary>A map with front lines has 1 to 8 of them a team.</summary>
    public static readonly Criterion FrontLineCount = Report("front line count", "A map with front lines has 1 to 8 of them a team.",
        Regions, BoardRegions.FrontLine, new Limit("front lines a team", 1, 8, MeasureUnit.Times), LayoutRules.FrontlineFaceCount, Teams);

    /// <summary>The widest front line of a map with wools is 5 to 80 blocks wide.</summary>
    public static readonly Criterion FrontLineWidth = Complaint("front line width", "The widest front line of a map with wools is 5 to 80 blocks wide.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.FrontLine), new Limit("front line width", 5, 80, MeasureUnit.Blocks), LayoutRules.FrontlineFaceWidth);

    /// <summary>Every front line is at least 15 blocks wide, unless it faces a wider one of another team.</summary>
    public static readonly Criterion FrontLineNarrow = Complaint("front line narrow", "Every front line is at least 15 blocks wide, unless it faces a wider one of another team.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Least, MeasuredPlaces.FrontLine), Limit.Least("front line width", 15, MeasureUnit.Blocks), LayoutRules.MinimumFrontline);

    /// <summary>Front lines of 10 blocks or more take a third of the open side of their island.</summary>
    public static readonly Criterion FrontLineShare = Complaint("front line share", "Front lines of 10 blocks or more take at least a third of the open side of their island.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Ratio, MeasuredPlaces.FrontLine), Limit.Least("front line share", 0.333, MeasureUnit.Share), LayoutRules.FrontlineShare);

    /// <summary>A hole away from the rooms is at least 12 blocks across.</summary>
    public static readonly Criterion HoleWidth = Complaint("hole width", "A hole is at least 12 blocks across at its narrowest, unless a room stands there.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Hole), Limit.Least("hole width", 12, MeasureUnit.Blocks), LayoutRules.HoleWidth);

    /// <summary>The sides of the two teams of a wool map lie 15 to 40 blocks apart.</summary>
    public static readonly Criterion TeamGapWidth = Complaint("team gap width", "The sides of the two teams of a wool map lie 15 to 40 blocks apart where one zone joins them alone.",
        new MeasureAsked(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.TeamGap), new Limit("team gap", 15, 40, MeasureUnit.Blocks), LayoutRules.TeamGapWidth);

    /// <summary>Two islands one build zone joins lie 10 to 20 blocks apart.</summary>
    public static readonly Criterion VoidHop = Complaint("void hop", "Two islands one build zone joins lie 10 to 20 blocks apart.",
        new MeasureAsked(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.VoidHop), new Limit("void hop", 10, 20, MeasureUnit.Blocks), LayoutRules.VoidHop);

    /// <summary>The narrowest lane to a wool room is 10 to 30 blocks wide.</summary>
    public static readonly Criterion LaneWidth = Complaint("lane width", "The narrowest lane to a wool room is 10 to 30 blocks wide.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Lane), new Limit("lane width", 10, 30, MeasureUnit.Blocks), LayoutRules.LaneWidth);

    /// <summary>The longest lane to a wool room is 20 to 60 blocks long.</summary>
    public static readonly Criterion LaneLength = Complaint("lane length", "The longest lane to a wool room is 20 to 60 blocks long.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.Lane), new Limit("lane length", 20, 60, MeasureUnit.Blocks), LayoutRules.LaneLength);

    /// <summary>The middle zone is at least as wide as the players of the map need.</summary>
    public static readonly Criterion MiddleZoneWidth = Complaint("middle zone width", "The middle zone is at least as wide as the players of the map need.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.MiddleZone), Limit.Least("middle zone over needed width", 1, MeasureUnit.Times), LayoutRules.ThinMiddle, new Divisor(new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.NeededWidth)));

    /// <summary>The middle zone is at most 2 times as long as it is wide.</summary>
    public static readonly Criterion MiddleZoneLength = Complaint("middle zone length", "The middle zone is at most 2 times as long as it is wide.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.MiddleZone), Limit.Most("middle zone length over width", 2, MeasureUnit.Times), LayoutRules.LongMiddle, new Divisor(new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.MiddleZone)));

    /// <summary>A build region or water lane is at least 10 blocks wide.</summary>
    public static readonly Criterion CorridorWidth = Complaint("corridor width", "Every build region and water lane is at least 10 blocks across its shorter side.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.StatedZone), Limit.Least("corridor width", 10, MeasureUnit.Blocks), LayoutRules.CorridorWidth);

    /// <summary>An approach wall closes 10 to 20 blocks of ground.</summary>
    public static readonly Criterion ApproachWallMouth = Complaint("approach wall mouth", "An approach wall closes a way 10 to 20 blocks wide.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.WallMouth), new Limit("approach wall mouth", 10, 20, MeasureUnit.Blocks), LayoutRules.ApproachWallEdgeLength);

    /// <summary>The nearest spawn is at least 55 blocks of walk from the crossing.</summary>
    public static readonly Criterion SpawnFromCrossing = Walk("spawn from crossing", "The spawn nearest to the crossing is at least 55 blocks of walk from it.",
        PieceKinds.Spawn, MeasureValue.Least, BoardRegions.Crossing, Limit.Least("spawn to crossing", 55, MeasureUnit.Blocks), LayoutRules.SpawnFrontDistance);

    /// <summary>The nearest wool is at least 59 blocks of walk from the crossing.</summary>
    public static readonly Criterion WoolOffCrossing = Walk("wool off crossing", "The wool nearest to the crossing of a composed board is at least 59 blocks of walk from it.",
        PieceKinds.WoolRoom, MeasureValue.Least, BoardRegions.Crossing, Limit.Least("wool to crossing", 59, MeasureUnit.Blocks), LayoutRules.WoolFrontFloor);

    /// <summary>The nearest wool is at least 20 blocks of walk from its team's spawn.</summary>
    public static readonly Criterion WoolOffSpawn = Walk("wool off spawn", "The wool nearest to its team's spawn is at least 20 blocks of walk from it.",
        PieceKinds.WoolRoom, MeasureValue.Least, OwnSpawn, Limit.Least("wool to own spawn", 20, MeasureUnit.Blocks), LayoutRules.WoolSpawnFloor);

    /// <summary>The middle zone keeps 10 blocks to every wool's room.</summary>
    public static readonly Criterion MiddleZoneOffWoolRooms = Complaint("middle zone off wool rooms", "The middle zone comes no nearer than 10 blocks to a wool's room.",
        new MeasureAsked(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.Room), Limit.Least("middle zone to wool room", WoolClearance, MeasureUnit.Blocks),
        LayoutRules.MidZoneNearWool) with { Subject = Subject.Region(PieceKinds.BuildArea), Against = PieceKinds.WoolRoom };

    /// <summary>A gap at a wool room toward the front is at least 14 blocks wide.</summary>
    public static readonly Criterion WoolRoomFrontGap = Gap("wool room front gap", "A gap at a wool room toward the front is at least 14 blocks wide.",
        PieceKinds.WoolRoom, MeasuredPlaces.GapTowardFront, FrontGap, LayoutRules.RoomFrontGapWidth);

    /// <summary>A gap at a wool room toward its own side is at least 12 blocks wide.</summary>
    public static readonly Criterion WoolRoomHomeGap = Gap("wool room home gap", "A gap at a wool room toward its own side is at least 12 blocks wide.",
        PieceKinds.WoolRoom, MeasuredPlaces.GapTowardHome, HomeGap, LayoutRules.RoomHomeGapWidth);

    /// <summary>A gap at a spawn toward the front is at least 14 blocks wide.</summary>
    public static readonly Criterion SpawnFrontGap = Gap("spawn front gap", "A gap at a spawn toward the front is at least 14 blocks wide.",
        PieceKinds.Spawn, MeasuredPlaces.GapTowardFront, FrontGap, LayoutRules.RoomFrontGapWidth);

    /// <summary>A gap at a spawn toward its own side is at least 12 blocks wide.</summary>
    public static readonly Criterion SpawnHomeGap = Gap("spawn home gap", "A gap at a spawn toward its own side is at least 12 blocks wide.",
        PieceKinds.Spawn, MeasuredPlaces.GapTowardHome, HomeGap, LayoutRules.RoomHomeGapWidth);

    /// <summary>The nearest wool is 22 to 147 blocks of walk from the crossing.</summary>
    public static readonly Criterion WoolFromCrossing = Walk("wool from crossing", "The wool nearest to the crossing is 22 to 147 blocks of walk from it.",
        PieceKinds.WoolRoom, MeasureValue.Least, BoardRegions.Crossing, new Limit("wool to crossing", 22, 147, MeasureUnit.Blocks), LayoutRules.WoolFrontDistance);

    /// <summary>The farthest wool is 25 to 130 blocks of walk from the crossing.</summary>
    public static readonly Criterion FarthestWoolFromCrossing = Walk("farthest wool from crossing", "The wool farthest from the crossing is 25 to 130 blocks of walk from it.",
        PieceKinds.WoolRoom, MeasureValue.Greatest, BoardRegions.Crossing, new Limit("farthest wool to crossing", 25, 130, MeasureUnit.Blocks), LayoutRules.WoolRemoteness);

    /// <summary>The farthest wool of a team walks at most 1.44 times as far to the crossing as its nearest.</summary>
    public static readonly Criterion WoolCrossingRatio = Walk("wool crossing ratio", "The walk from the crossing to a team's farthest wool over that to its nearest lies within the limit.",
        PieceKinds.WoolRoom, MeasureValue.Greatest, BoardRegions.Crossing, new Limit("farthest over nearest wool", 1, 1.439025, MeasureUnit.Times), LayoutRules.WoolFrontRatio) with { Over = new(Walked, BoardRegions.Crossing) };

    /// <summary>The farthest wool of a team is at most 1.22 times as far from its spawn as its nearest.</summary>
    public static readonly Criterion WoolSpawnRatio = Walk("wool spawn ratio", "The walk from a team's spawn to its farthest wool over that to its nearest lies within the limit.",
        PieceKinds.WoolRoom, MeasureValue.Greatest, OwnSpawn, new Limit("farthest over nearest wool", 1, 1.220339, MeasureUnit.Times), LayoutRules.WoolSpawnRatio) with { Over = new(Walked, OwnSpawn) };

    /// <summary>The farthest wool of a team is at most 73 blocks farther from its spawn than its nearest.</summary>
    public static readonly Criterion WoolSpawnSpread = Walk("wool spawn spread", "The walk from a team's spawn to its farthest wool is at most 73 blocks longer than that to its nearest.",
        PieceKinds.WoolRoom, MeasureValue.Spread, OwnSpawn, new Limit("wool to spawn spread", 0, 73, MeasureUnit.Blocks), LayoutRules.WoolSpawnSpread);

    /// <summary>The walk to the spawn less that to the crossing differs by at most 116 blocks between a team's wools.</summary>
    public static readonly Criterion WoolFrontBalance = Walk("wool front balance", "The walk to the spawn less that to the crossing differs by at most 116 blocks between the wools of a team.",
        PieceKinds.WoolRoom, MeasureValue.Spread, OwnSpawn, new Limit("wool front balance", 0, 116, MeasureUnit.Blocks), LayoutRules.WoolFrontBalance, MeasuredPlaces.PastTheCrossing);

    /// <summary>At most 12 percent of the ground lies on no way between two spawns or goals.</summary>
    public static readonly Criterion GroundOffWays = Complaint("ground off ways", "At most 12 percent of the ground lies on no way between two spawns or goals.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.OffEveryWay), new Limit("ground off every way", 0, 0.120438, MeasureUnit.Share), LayoutRules.GroundOffRoutes);

    /// <summary>The attackers walk on at most 87.5 percent of the defenders' way to a wool, averaged over the wools.</summary>
    public static readonly Criterion SharedAttackWay = Complaint("shared attack way", "The attackers walk on a limited share of the defenders' way to a wool, averaged over the wools.",
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.EnemyWay), new Limit("shared way", 0, 0.875, MeasureUnit.Share), LayoutRules.SharedAttackRoute) with { Subject = Subject.Region(PieceKinds.WoolRoom) };

    /// <summary>Every criterion on the regions of the board.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        LandMeetsByEdge, CrossingCount, SharedSteppingStones, TeamSteppingStones, TeamSideCuts, HoleCount, FrontLineCount,
        FrontLineWidth, LaneWidth, LaneLength, MiddleZoneWidth, MiddleZoneLength,
        FrontLineNarrow, FrontLineShare, HoleWidth, TeamGapWidth, VoidHop, CorridorWidth, ApproachWallMouth,
        SpawnFromCrossing, WoolOffCrossing, WoolOffSpawn, MiddleZoneOffWoolRooms, WoolRoomFrontGap, WoolRoomHomeGap, SpawnFrontGap, SpawnHomeGap, WoolFromCrossing, FarthestWoolFromCrossing, WoolCrossingRatio,
        WoolSpawnRatio, WoolSpawnSpread, WoolFrontBalance, GroundOffWays, SharedAttackWay,
    ];

    private const int WoolClearance = 10;

    private const int FrontGap = 14;

    private const int HomeGap = 12;

    private static Criterion Gap(string name, string asks, string room, string found, int least, string alias) =>
        Complaint(name, asks, new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, found), Limit.Least("gap at a room", least, MeasureUnit.Blocks), alias)
            with { Subject = Subject.Region(room) };

    private static Criterion Report(string name, string asks, MeasureAsked reads, Other against, Limit limit, string alias, Divisor? over = null) =>
        new(name, CriteriaGroups.Layout, asks, Subject.Map, reads, null, [limit], against, Alias: alias, Over: over);

    private static Criterion Complaint(string name, string asks, MeasureAsked reads, Limit limit, string alias, Divisor? over = null) =>
        new(name, CriteriaGroups.Layout, asks, Subject.Map, reads, Severity.Complaint, [limit], Alias: alias, Over: over);

    private static Criterion Walk(string name, string asks, string from, MeasureValue value, Other to, Limit limit, string alias, string? found = null) =>
        Complaint(name, asks, Walked with { Value = value, Found = found }, limit, alias) with { Subject = Subject.Region(from), Against = to };
}
