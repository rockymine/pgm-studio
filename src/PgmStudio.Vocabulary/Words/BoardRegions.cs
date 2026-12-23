namespace PgmStudio.Vocabulary;

/// <summary>The regions a map's ground, build zones, spawns and wools make, one word each, as the glossary defines them.</summary>
public static class BoardRegions
{
    /// <summary>Ground crossed on foot without building; of the team whose spawn or wool stands on it.</summary>
    public const string Island = "island";

    /// <summary>An island with no spawn or wool; of the one team that reaches it, or shared.</summary>
    public const string SteppingStone = "stepping stone";

    /// <summary>One unbroken stretch of land beside a build zone; of the team it faces from.</summary>
    public const string FrontLine = "front line";

    /// <summary>Where the land of a team meets the build zone that joins the teams; of that team.</summary>
    public const string Crossing = "crossing";

    /// <summary>Ground past the first narrow place on the way to a wool room; of the wool's team.</summary>
    public const string Lane = "lane";

    /// <summary>A build zone inside one team's own side; of that team.</summary>
    public const string IsolationCut = "isolation cut";

    /// <summary>Void enclosed by ground or build zones; of no team.</summary>
    public const string Hole = "hole";

    /// <summary>Every build zone that joins the teams, as one region; of no team.</summary>
    public const string MiddleZone = "middle zone";

    /// <summary>Every region word.</summary>
    public static readonly string[] All = [Island, SteppingStone, FrontLine, Crossing, Lane, IsolationCut, Hole, MiddleZone];
}
