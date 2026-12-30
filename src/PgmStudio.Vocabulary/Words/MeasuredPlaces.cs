namespace PgmStudio.Vocabulary;

/// <summary>What a measure looks for by itself, where no criterion can name it yet.</summary>
public static class MeasuredPlaces
{
    /// <summary>The blocks a player places on a walk.</summary>
    public const string PlacedBlocks = "blocks placed";

    /// <summary>What a team has to reach and does not.</summary>
    public const string Unreached = "unreached";

    /// <summary>What a team does not reach and wins without.</summary>
    public const string SpareUnreached = "unreached but not needed";

    /// <summary>What takes more blocks than a kit holds.</summary>
    public const string BeyondTheKit = "beyond the kit";

    /// <summary>The walk left once a piece is taken out of the ground.</summary>
    public const string WayRound = "way round";

    /// <summary>How much farther a thing lies than the crossing.</summary>
    public const string PastTheCrossing = "farther than the crossing";

    /// <summary>Ground on no way between two spawns or goals.</summary>
    public const string OffEveryWay = "off every way";

    /// <summary>The part of a team's way the enemy walks too.</summary>
    public const string EnemyWay = "way of the enemy";

    /// <summary>The centre line of a laid line.</summary>
    public const string Line = "centre line";

    /// <summary>The doors of a room.</summary>
    public const string Door = "door";

    /// <summary>The nearest place under open sky.</summary>
    public const string OpenSky = "open sky";

    /// <summary>The other copies of a recipe.</summary>
    public const string Copy = "copy";

    /// <summary>Blocks no face joins to the floor.</summary>
    public const string LooseBlocks = "loose blocks";

    /// <summary>Loose blocks that touch held ones at an edge or corner.</summary>
    public const string HeldAtCorner = "held at a corner";

    /// <summary>The places a player stands on a shape.</summary>
    public const string StandingPlaces = "places to stand";

    /// <summary>Where two pieces meet at a corner alone.</summary>
    public const string Corner = "corner";

    /// <summary>The columns beside a build zone.</summary>
    public const string ZoneEdge = "edge of the zone";

    /// <summary>The rooms near a build zone.</summary>
    public const string Room = "room";

    /// <summary>The void between the islands of two teams.</summary>
    public const string TeamGap = "team gap";

    /// <summary>The void between two islands a zone joins.</summary>
    public const string VoidHop = "void hop";

    /// <summary>The single steps of a walk.</summary>
    public const string Step = "step";

    /// <summary>The single steps up of a walk off the doors of a room; falls are left out.</summary>
    public const string StepUp = "step up";

    /// <summary>The low and the high end of a climbing shape.</summary>
    public const string ShapeEnd = "end of the shape";

    /// <summary>The edge of a region or a floor.</summary>
    public const string Edge = "edge";

    /// <summary>A harsh join of shaped to natural ground.</summary>
    public const string Lip = "lip";

    /// <summary>A straight drop at the side of flat ground.</summary>
    public const string FlatJoin = "flat join";

    /// <summary>The narrowest place on a way.</summary>
    public const string Neck = "neck";

    /// <summary>The land of one team, from front to back.</summary>
    public const string TeamLand = "land of the team";

    /// <summary>The floor under a thing.</summary>
    public const string Floor = "floor";

    /// <summary>Void closed in by ground.</summary>
    public const string Pits = "pits";

    /// <summary>Columns with no ground.</summary>
    public const string Void = "void";

    /// <summary>The part of a zone over void.</summary>
    public const string ZoneOverVoid = "zone over void";

    /// <summary>Narrow void beside a zone.</summary>
    public const string Slits = "slits";

    /// <summary>The part of the front that ground joins or a zone spans.</summary>
    public const string CrossedFront = "crossed front";

    /// <summary>The rows of a zone past the land it touches.</summary>
    public const string PastTheLand = "past the land";

    /// <summary>The part of a straight coast at the front that faces land across no zone.</summary>
    public const string OpenFront = "open front";

    /// <summary>The land beside a goal over the void.</summary>
    public const string LandBeside = "land beside";

    /// <summary>The land on the second nearest side.</summary>
    public const string SecondLand = "land on a second side";

    /// <summary>The void in front of a door.</summary>
    public const string VoidAhead = "void ahead of a door";

    /// <summary>The columns straight ahead of the doors of a room.</summary>
    public const string AheadOfDoor = "ahead of a door";

    /// <summary>The gap at a room toward the front.</summary>
    public const string GapTowardFront = "gap toward the front";

    /// <summary>The gap at a room toward its own side.</summary>
    public const string GapTowardHome = "gap toward home";

    /// <summary>The sides of a room on the void.</summary>
    public const string FacesOnVoid = "faces on the void";

    /// <summary>Blocks a piece lost to another.</summary>
    public const string Lost = "lost";

    /// <summary>Blocks a tree, boulder, house, object or cloud lost to a piece that is no ground.</summary>
    public const string LostByAPiece = "lost by a piece";

    /// <summary>Blocks of other pieces in cells a piece keeps clear.</summary>
    public const string Foreign = "foreign";

    /// <summary>Blocks a piece states that the world does not hold.</summary>
    public const string Missing = "missing";

    /// <summary>The footprint without its outer ring.</summary>
    public const string InsideWalls = "inside the walls";

    /// <summary>Blocks of a goal's material in its region.</summary>
    public const string OwnMaterial = "own material";

    /// <summary>Blocks of a goal another goal took.</summary>
    public const string LostToAGoal = "lost to a goal";

    /// <summary>Blocks of a goal another piece took.</summary>
    public const string LostByAGoal = "lost by a goal";

    /// <summary>Columns that differ from their symmetry image.</summary>
    public const string UnlikeItsImage = "unlike its image";

    /// <summary>The regions of one word.</summary>
    public const string Regions = "regions";

    /// <summary>The teams of the map.</summary>
    public const string Teams = "teams";

    /// <summary>The front lines.</summary>
    public const string FrontLine = BoardRegions.FrontLine;

    /// <summary>The holes.</summary>
    public const string Hole = BoardRegions.Hole;

    /// <summary>The build regions and water lanes as stated.</summary>
    public const string StatedZone = "stated zone";

    /// <summary>The way an approach wall closes.</summary>
    public const string WallMouth = "wall mouth";

    /// <summary>Void beside an enclosure with a block under the roof.</summary>
    public const string ClosedVoid = "closed void";

    /// <summary>The lanes.</summary>
    public const string Lane = BoardRegions.Lane;

    /// <summary>The middle zone.</summary>
    public const string MiddleZone = BoardRegions.MiddleZone;

    /// <summary>The width the players of a map need.</summary>
    public const string NeededWidth = "needed width";

    /// <summary>The chests of the world.</summary>
    public const string Chest = "chest";

    /// <summary>The separate groups of a part.</summary>
    public const string Parts = "parts";

    /// <summary>Turns no copy shows.</summary>
    public const string UnusedTurns = "unused turns";

    /// <summary>Ground no player may edit.</summary>
    public const string Uneditable = "uneditable ground";

    /// <summary>The nearest way out of the spawn rooms.</summary>
    public const string WayOut = "way out";

    /// <summary>The bedrock plate under a monument that floats.</summary>
    public const string MonumentPlate = "plate of a monument";

    /// <summary>The ground between a monument and its bedrock plate.</summary>
    public const string OverThePlate = "ground over the plate of a monument";

    /// <summary>The bedrock ring, the roof slab and the fill of an enclosure.</summary>
    public const string EnclosureRim = "rim of an enclosure";

    /// <summary>The part of a road's stated width a player walks on.</summary>
    public const string RoadLeft = "road left to walk";

    /// <summary>The share of a climbing shape's sides where land stands higher on both sides.</summary>
    public const string LandBothSides = "land both sides";

    /// <summary>The other starting points of a map without teams.</summary>
    public const string OtherStart = "other start";

    /// <summary>The way from one place to another.</summary>
    public const string Way = "way";

    /// <summary>The one place of a way that takes the most blocks.</summary>
    public const string OnePlaceOnAWay = "one place on a way";

    /// <summary>Every place.</summary>
    public static readonly string[] All =
    [
        PlacedBlocks, Unreached, SpareUnreached, BeyondTheKit, WayRound, PastTheCrossing, OffEveryWay, EnemyWay, Line,
        Door, OpenSky, Copy, LooseBlocks, HeldAtCorner, StandingPlaces, Corner,
        ZoneEdge, Room, TeamGap, VoidHop, Step, StepUp, ShapeEnd, Edge,
        Lip, FlatJoin, Neck, TeamLand, Floor, Pits, Void,
        ZoneOverVoid, Slits, CrossedFront, PastTheLand, OpenFront, LandBeside, SecondLand, VoidAhead, AheadOfDoor, GapTowardFront, GapTowardHome, FacesOnVoid, Lost,
        LostByAPiece, Foreign, Missing, InsideWalls, OwnMaterial, LostToAGoal, LostByAGoal, UnlikeItsImage, Regions,
        Teams, FrontLine, Hole, StatedZone, WallMouth, ClosedVoid, Lane,
        MiddleZone, NeededWidth, Chest, Parts, UnusedTurns, Uneditable, WayOut, MonumentPlate, OverThePlate, EnclosureRim, RoadLeft, LandBothSides, OtherStart, Way, OnePlaceOnAWay,
    ];
}
