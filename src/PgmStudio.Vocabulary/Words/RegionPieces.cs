namespace PgmStudio.Vocabulary;

/// <summary>The piece kinds and house uses a region word of a rule is part of.</summary>
public static class RegionPieces
{
    private static readonly string[] House = [PieceKinds.House];
    private static readonly string[] Rooms = [PieceKinds.Spawn, PieceKinds.WoolRoom];
    private static readonly string[] Goals = [PieceKinds.Destroyable, PieceKinds.Core];

    /// <summary>Each region word with its kinds; a word with no clear piece is absent.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> ByWord = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        [PlayRegions.Goal] = Goals,
        [LayoutRoles.GoalBody] = Goals,
        [LayoutRoles.MonumentBody] = [PieceKinds.Destroyable],
        [LayoutRoles.CoreLava] = [PieceKinds.Core],
        [LayoutRoles.Wing] = House,
        [LayoutRoles.HousePlan] = House,
        [LayoutRoles.HouseGround] = House,
        [LayoutRoles.HouseWall] = House,
        [LayoutRoles.PorchRoof] = House,
        [LayoutRoles.DoorOpening] = House,
        [PlayRegions.DoorApproach] = Rooms,
        [LayoutRoles.RoomPlan] = Rooms,
        [LayoutRoles.RoomPad] = Rooms,
        [LayoutRoles.RoomBuilding] = Rooms,
        [LayoutRoles.RoomWing] = Rooms,
        [LayoutRoles.RoomShell] = Rooms,
        [LayoutRoles.RoomRegion] = Rooms,
        [LayoutRoles.SpawnPlace] = [PieceKinds.Spawn],
        [LayoutRoles.BoulderSite] = [PieceKinds.Boulder],
        [LayoutRoles.ControlPad] = [PieceKinds.ControlPoint],
        [LayoutRoles.StatedPointSize] = [PieceKinds.ControlPoint],
        [LayoutRoles.ScoreBoxPlan] = [PieceKinds.ScoreBox],
        [LayoutRoles.LaneArea] = [PieceKinds.WaterLane],
        [LayoutRoles.ZoneArea] = [PieceKinds.BuildArea],
        [PlayRegions.EntryPlate] = [PieceKinds.Enclosure],
    };
}
