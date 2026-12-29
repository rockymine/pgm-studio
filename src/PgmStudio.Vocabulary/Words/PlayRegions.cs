namespace PgmStudio.Vocabulary;

/// <summary>The regions a map's intent draws that pieces keep away from, one word each.</summary>
public static class PlayRegions
{
    /// <summary>Each spawn point and the protection drawn round it.</summary>
    public const string SpawnGround = "spawn ground";

    /// <summary>Each wool's spawn, its protection and its monuments.</summary>
    public const string WoolGround = "wool ground";

    /// <summary>The outermost blocks of each wool's protection that have ground outside it.</summary>
    public const string WoolEdge = "wool edge";

    /// <summary>The lane in front of each spawn room and wool room door.</summary>
    public const string DoorApproach = "door approach";

    /// <summary>The shapes a sketch marks as kept clear.</summary>
    public const string KeptClear = "kept clear";

    /// <summary>The columns the goals' structures cover.</summary>
    public const string Goal = "goal";

    /// <summary>The columns the goals' anchors stand in.</summary>
    public const string GoalMarker = "goal marker";

    /// <summary>The columns the goals' structures cover, the seals left out.</summary>
    public const string GoalNoSeal = "goal that is no seal";

    /// <summary>The columns the goals' anchors stand in, the seals left out.</summary>
    public const string GoalMarkerNoSeal = "marker of a goal that is no seal";

    /// <summary>A goal that is no seal and stands neither in nor against the walls of the piece asked.</summary>
    public const string GoalOutsideWalls = "goal outside its walls";

    /// <summary>The marker of a goal that is no seal and stands neither in nor against the walls of the piece asked.</summary>
    public const string GoalMarkerOutsideWalls = "marker of a goal outside its walls";

    /// <summary>The flat ground where the flights of an enclosure come out.</summary>
    public const string EntryPlate = "entry plate";

    /// <summary>The void beside the floor of each enclosure.</summary>
    public const string EnclosureVoid = "enclosure void";

    /// <summary>The columns a drawn object holds on the ground or over it.</summary>
    public const string DrawnObject = "drawn object";

    /// <summary>Every region word.</summary>
    public static readonly string[] All = [SpawnGround, WoolGround, WoolEdge, DoorApproach, KeptClear, Goal, GoalMarker, GoalNoSeal, GoalMarkerNoSeal, GoalOutsideWalls, GoalMarkerOutsideWalls, EntryPlate, EnclosureVoid, DrawnObject];
}
