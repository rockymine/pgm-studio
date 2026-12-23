namespace PgmStudio.Vocabulary;

/// <summary>The parts of a composed board a box or a size limit is for.</summary>
public static class TeamRoles
{
    /// <summary>The ground of a team every other part of it lies against.</summary>
    public const string Hub = "hub";

    /// <summary>The ground a team spawns on, with the way to its hub.</summary>
    public const string Spawn = "spawn";

    /// <summary>The ground of a wool, with the way to it.</summary>
    public const string Wool = "wool";

    /// <summary>The ground of a team nearest the enemy.</summary>
    public const string FrontLine = BoardRegions.FrontLine;

    /// <summary>All ground of one team.</summary>
    public const string Team = "team";

    /// <summary>The void between two teams, with the stones standing in it.</summary>
    public const string Crossing = BoardRegions.Crossing;
}
