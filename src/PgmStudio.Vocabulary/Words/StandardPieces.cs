namespace PgmStudio.Vocabulary;

/// <summary>The pieces every map lays in a standard form, which a recipe of the map's own can replace.</summary>
public static class StandardPieces
{
    /// <summary>A goal's marker in the sky.</summary>
    public const string GoalMarker = "goal marker";

    /// <summary>The pad under the point a team arrives at.</summary>
    public const string SpawnPoint = "spawn point";

    /// <summary>The pad under the point a wool arrives at.</summary>
    public const string WoolSpawn = "wool spawn";

    /// <summary>The floor of the observer stand, under its signs.</summary>
    public const string Observer = "observer";

    /// <summary>Every standard piece a map can replace.</summary>
    public static readonly IReadOnlyList<string> All = [GoalMarker, SpawnPoint, WoolSpawn, Observer];
}
