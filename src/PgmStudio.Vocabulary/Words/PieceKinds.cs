namespace PgmStudio.Vocabulary;

/// <summary>What a thing on a board is: the one closed set every stamp id, play piece, piece and ground maker names its kind from.</summary>
public static class PieceKinds
{
    /// <summary>A team's spawn room.</summary>
    public const string Spawn = "spawn";

    /// <summary>A wool room.</summary>
    public const string WoolRoom = "woolRoom";

    /// <summary>A destroyable goal.</summary>
    public const string Destroyable = "destroyable";

    /// <summary>A core goal.</summary>
    public const string Core = "core";

    /// <summary>A control point: a pad a team holds by standing on it.</summary>
    public const string ControlPoint = "controlPoint";

    /// <summary>A flag's post.</summary>
    public const string FlagPost = "flagPost";

    /// <summary>A bedrock approach wall.</summary>
    public const string Wall = "wall";

    /// <summary>An entrance line of redstone.</summary>
    public const string RedstoneLine = "redstoneLine";

    /// <summary>An iron cube.</summary>
    public const string IronCube = "ironCube";

    /// <summary>A starting point of a map without teams.</summary>
    public const string Start = "start";

    /// <summary>An item spawner's pad.</summary>
    public const string Spawner = "spawner";

    /// <summary>A shop keeper, which holds the two blocks its body fills.</summary>
    public const string Keeper = "keeper";

    /// <summary>A goal's sky marker.</summary>
    public const string Marker = "marker";

    /// <summary>The build region's outline.</summary>
    public const string Outline = "outline";

    /// <summary>The water at y 0 under the build areas.</summary>
    public const string ZoneWater = "zoneWater";

    /// <summary>The observer's spawn and the stand it starts on.</summary>
    public const string Observer = "observer";

    /// <summary>The pedestal, cap and sign a wool is placed on.</summary>
    public const string WoolMonument = "woolMonument";

    /// <summary>A build area: ground over the void a player may build on.</summary>
    public const string BuildArea = "buildArea";

    /// <summary>A water lane: a gap that opens part-way through the match.</summary>
    public const string WaterLane = "waterLane";

    /// <summary>The point a spawn's team arrives at, inside its spawn room.</summary>
    public const string SpawnPoint = "spawnPoint";

    /// <summary>The point a wool is dispensed at, inside its wool room.</summary>
    public const string WoolSpawn = "woolSpawn";

    /// <summary>One chest, holding the items its author or its loadout states.</summary>
    public const string Chest = "chest";

    /// <summary>A paint rule labelled as a path: ground it colours, which stays the ground's.</summary>
    public const string Path = "path";

    /// <summary>A channel or pool of water or lava.</summary>
    public const string Fluid = "fluid";

    /// <summary>Scattered greenery: grass, flowers, the ground's own cover.</summary>
    public const string Flora = "flora";

    /// <summary>One tree, grown from a species or built block by block.</summary>
    public const string Tree = "tree";

    /// <summary>One boulder, bedded into the ground it stands on.</summary>
    public const string Boulder = "boulder";

    /// <summary>One building, a spawn or wool room where its use says so.</summary>
    public const string House = "house";

    /// <summary>One cumulus cloud in glass, floating at the height its author states.</summary>
    public const string Cloud = "cloud";

    /// <summary>Anything built that is no house, tree or boulder: a ship, a statue, an obelisk.</summary>
    public const string Object = "object";

    /// <summary>An enclosure: its lanes, ramp and plates, and the bedrock that closes them in.</summary>
    public const string Enclosure = "enclosure";

    /// <summary>A drawn shape of the sketch, the ground it lays.</summary>
    public const string Shape = "shape";

    /// <summary>A modifier of the sketch's stack.</summary>
    public const string Modifier = "modifier";

    /// <summary>A fix the sketch's ground takes after its shapes, the ground it lays.</summary>
    public const string Fix = "fix";

    /// <summary>A tunnel, chamber or shaft cut into the ground.</summary>
    public const string Carve = "carve";

    /// <summary>The play rooms stating a height, the ground they lay.</summary>
    public const string Room = "room";

    /// <summary>Ground left after every ground step, laid by none of them alone.</summary>
    public const string Ground = "ground";

    /// <summary>The paint of one theme over the ground.</summary>
    public const string Paint = "paint";

    /// <summary>The dirt a theme's grass turns to under what stands on it.</summary>
    public const string Soil = "soil";

    /// <summary>The biomes of the map, which lay no block.</summary>
    public const string Biome = "biome";

    /// <summary>A box a score is counted in, with its floor, door and wall.</summary>
    public const string ScoreBox = "scoreBox";

    /// <summary>What a house may be used for.</summary>
    public static readonly string[] HouseUses = [Spawn, WoolRoom];

    /// <summary>The kinds laid into the floor of a house and measured as part of it.</summary>
    public static readonly string[] Pads = [SpawnPoint, WoolSpawn];

    /// <summary>The kinds a team starts from, plays for or brings something to.</summary>
    public static readonly string[] Objectives = [Spawn, WoolRoom, WoolMonument, Destroyable, Core, ControlPoint, FlagPost];

    /// <summary>The kinds a sketch draws as play pieces.</summary>
    public static readonly string[] PlayPieces =
        [Spawn, WoolRoom, Destroyable, Core, BuildArea, WaterLane, IronCube, ControlPoint, Wall, Chest, Observer, SpawnPoint, WoolSpawn];

    /// <summary>The kinds a dressing placement is, each its own record.</summary>
    public static readonly string[] Placed = [Fluid, Tree, Boulder, House, Chest, Cloud, Object];

    /// <summary>The pieces whose document states one point they stand at.</summary>
    public static readonly string[] AtAPoint = [Tree, Boulder, Chest, Cloud, Object];

    /// <summary>The pieces a player sees as placed on the ground, without water, flora, chests and clouds.</summary>
    public static readonly string[] PlacedOnGround = [Path, Tree, Boulder, House, Object];

    /// <summary>The <see cref="PlacedOnGround"/> kinds that rise from the ground, without paths.</summary>
    public static readonly string[] StandingOnGround = [Tree, Boulder, House, Object];

    /// <summary>The kinds that lay no block and hold columns, stated in the map.xml.</summary>
    public static readonly string[] OfTheXml = [Keeper];

    /// <summary>The kinds that lay a sketch's ground.</summary>
    public static readonly string[] OfTheGround = [Shape, Modifier, Fix, Carve, Room, Ground];

    /// <summary>The kinds a road paves: the ground, the banks of a fluid but no water or lava, and other roads.</summary>
    public static readonly string[] Paved = [.. OfTheGround, Fluid, Path];

    /// <summary>The dressing kinds grown from their variables over the ground, whose blocks read by their material.</summary>
    public static readonly string[] Grown = [Fluid, Path, Flora, Tree, Boulder, Cloud];

    /// <summary>Every kind.</summary>
    public static readonly string[] All =
        [Spawn, WoolRoom, Destroyable, Core, ControlPoint, FlagPost, Wall, RedstoneLine, IronCube, Spawner, Keeper, Marker, Outline, ZoneWater,
         Observer, WoolMonument, BuildArea, WaterLane, SpawnPoint, WoolSpawn, Chest, Path, Fluid, Flora, Tree, Boulder,
         House, Cloud, Object, Enclosure, Shape, Modifier, Fix, Carve, Room, Ground,
         Paint, Soil, Biome, ScoreBox, Start];

    /// <summary>The columns without any block, which a paint rule looks for beside the ground.</summary>
    public const string Void = "void";

    /// <summary>The places a mask reads across the ground.</summary>
    public static readonly string[] Places = [.. PlayRegions.All, BuildStages.GamePieces];

    /// <summary>The kinds a paint rule paints block for block, one by its id or every one by the kind.</summary>
    public static readonly string[] PaintedByParts = [.. StandingOnGround, Cloud];

    /// <summary>The kinds a paint rule may look for: ground, what lies with it, placed pieces.</summary>
    public static readonly string[] Painted = [.. OfTheGround, Fluid, Path, Enclosure, Void, .. PaintedByParts];

    /// <summary>The walls and rooms a mask looks for by their own blocks, as it does goals.</summary>
    public static readonly string[] OwnPlace = [Wall, Spawn, WoolRoom];

    /// <summary>Every word: the kinds, the uses and the places.</summary>
    public static readonly string[] Words = [.. All.Union(Places).Append(StatedRecipes.Bridge).Append(Void)];

    /// <summary>A placement line's word for every piece but the piece itself and the ground.</summary>
    public const string OtherPieces = "other pieces";

    /// <summary>A placement line's word for every block of the piece.</summary>
    public const string Whole = "whole";

    /// <summary>Whether <paramref name="word"/> is one of the lists' words.</summary>
    public static bool Listed(string word) => Array.IndexOf(Words, word) >= 0;

    /// <summary>Whether a place a paint rule may read stands before the ground is painted.</summary>
    public static bool PaintedPlace(string word) => word != PlayRegions.DrawnObject && Array.IndexOf(PlayRegions.All, word) >= 0;
}
