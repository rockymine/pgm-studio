namespace PgmStudio.Vocabulary;

/// <summary>What a rectangle is in the layout it is stated in.</summary>
public static class LayoutRoles
{
    /// <summary>A rectangle of a house.</summary>
    public const string Wing = "wing";

    /// <summary>The ground all wings of a house cover together.</summary>
    public const string HouseGround = "house ground";

    /// <summary>The wall of a house, from its floor up.</summary>
    public const string HouseWall = "house wall";

    /// <summary>The roof over a porch, with the air kept under it.</summary>
    public const string PorchRoof = "porch roof";

    /// <summary>The opening of a door, with its door head laid.</summary>
    public const string DoorOpening = "door opening";

    /// <summary>The ground the room of a spawn or wool stands on.</summary>
    public const string RoomPlan = "room plan";

    /// <summary>The inside of a room, up to its walls.</summary>
    public const string RoomInside = "room inside";

    /// <summary>The pad of a room, where its marker asks for it.</summary>
    public const string RoomPad = "room pad";

    /// <summary>The building over a room, from outermost wing to outermost wing.</summary>
    public const string RoomBuilding = "room building";

    /// <summary>A further wing of the building over a room.</summary>
    public const string RoomWing = "room wing";

    /// <summary>The shell of a room, from its floor to its highest course.</summary>
    public const string RoomShell = "room shell";

    /// <summary>A region protected round a spawn or wool.</summary>
    public const string RoomRegion = "room region";

    /// <summary>The point players of a team spawn at.</summary>
    public const string SpawnPlace = "spawn place";

    /// <summary>A monument or core, over the ground it hangs above.</summary>
    public const string GoalBody = "goal body";

    /// <summary>A monument that is no seal.</summary>
    public const string MonumentBody = "monument body";

    /// <summary>The lava inside a core.</summary>
    public const string CoreLava = "core lava";

    /// <summary>The ground plan of a placed house.</summary>
    public const string HousePlan = "house plan";

    /// <summary>The column a boulder is placed on.</summary>
    public const string BoulderSite = "boulder site";

    /// <summary>The highest course players build to.</summary>
    public const string BuildCeiling = "build ceiling";

    /// <summary>The floor an enclosure is grown outward from.</summary>
    public const string OriginFloor = "origin floor";

    /// <summary>The mouth of a form: the side of it a player comes in by.</summary>
    public const string Entry = "entry";

    /// <summary>The room at the end of a form.</summary>
    public const string FormRoom = "form room";

    /// <summary>The cells of a form along the side its hub lies at.</summary>
    public const string DockedSide = "docked side";

    /// <summary>The pad of a control point as its author stated it.</summary>
    public const string StatedPad = "stated control pad";

    /// <summary>The pad of a control point, or of one of its images.</summary>
    public const string BuiltPad = "built control pad";

    /// <summary>The square a control point states, however wide it is built.</summary>
    public const string StatedPointSize = "stated point size";

    /// <summary>The ground plan of a score box.</summary>
    public const string ScoreBoxPlan = "score box plan";

    /// <summary>A water lane.</summary>
    public const string LaneArea = "lane area";

    /// <summary>A build zone.</summary>
    public const string ZoneArea = "zone area";

    /// <summary>The columns in or beside the region protected round a spawn.</summary>
    public const string SpawnReach = "spawn reach";

    /// <summary>The ground one shape or room draws.</summary>
    public const string DrawnGround = "drawn ground";

    /// <summary>A hall under a roof a modifier raises the floor of, from that floor to the roof.</summary>
    public const string RaisedHall = "raised hall";

    /// <summary>Every role.</summary>
    public static readonly string[] All =
    [
        Wing, HouseGround, HouseWall, PorchRoof, DoorOpening, RoomPlan, RoomInside, RoomPad, RoomBuilding, RoomWing, RoomShell, RoomRegion,
        SpawnPlace, GoalBody, MonumentBody, CoreLava, OriginFloor, Entry, FormRoom, DockedSide, HousePlan, BoulderSite, BuildCeiling,
        StatedPad, BuiltPad, StatedPointSize, ScoreBoxPlan, LaneArea, ZoneArea, SpawnReach, DrawnGround, RaisedHall,
    ];
}
