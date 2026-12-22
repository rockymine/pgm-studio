using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a monument or core stands in no room whose protection keeps players from breaking it.</summary>
public static class GoalPlaceCriteria
{
    /// <summary>No column of a goal lies in a spawn room.</summary>
    public static readonly Criterion GoalOutsideSpawns = Outside("goalOutsideSpawns", "No column of a monument or core lies in a spawn room.", PieceKinds.Spawn);

    /// <summary>No column of a goal lies in a wool room.</summary>
    public static readonly Criterion GoalOutsideWoolRooms = Outside("goalOutsideWoolRooms", "No column of a monument or core lies in a wool room.", PieceKinds.WoolRoom);

    /// <summary>Every criterion on where a goal may stand.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GoalOutsideSpawns, GoalOutsideWoolRooms];

    private static Criterion Outside(string name, string asks, string room) =>
        new(name, CriteriaGroups.Goals, asks, Subject.Region(PlayRegions.Goal), "extent within", Severity.Refusal,
            [Limit.Most("columns inside", 0, "columns")], room, Alias: ObjectiveRules.GoalInARoom);
}
