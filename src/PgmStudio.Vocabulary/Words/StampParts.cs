namespace PgmStudio.Vocabulary;

/// <summary>The part names a stamp lays its blocks under, which the builder writes and the criteria read back.</summary>
public static class StampParts
{
    /// <summary>The blocks a path colours.</summary>
    public const string Paving = "paving";

    /// <summary>The lowest blocks of a tree, boulder, schematic or chest, which it stands on.</summary>
    public const string Foot = "foot";

    /// <summary>The wood that carries a tree from its foot up.</summary>
    public const string Trunk = "trunk";

    /// <summary>The leaves of a tree, with the wood that branches among them.</summary>
    public const string Crown = "crown";

    /// <summary>The blocks of a boulder that lie in the ground, over its foot, or what a fluid lies on.</summary>
    public const string Bed = "bed";

    /// <summary>The blocks of a boulder over its bed.</summary>
    public const string Rock = "rock";

    /// <summary>The lobes of a cloud, each a part under this name with its number.</summary>
    public const string Lobe = "lobe";

    /// <summary>A chest, or a stack of chests in a wool room.</summary>
    public const string Chest = "chest";

    /// <summary>The air over a defence chest.</summary>
    public const string Lid = "lid";

    /// <summary>The lower chest of a wool room.</summary>
    public const string Lower = "lower";

    /// <summary>The upper chest of a wool room.</summary>
    public const string Upper = "upper";

    /// <summary>A house, whose own parts carry its name before theirs.</summary>
    public const string House = "house";

    /// <summary>The stone a structure stands on, or the plate a house stands on.</summary>
    public const string Foundation = "foundation";

    /// <summary>An entrance line.</summary>
    public const string Line = "line";

    /// <summary>A resource cube.</summary>
    public const string Cube = "cube";

    /// <summary>A goal's plate.</summary>
    public const string Plate = "plate";

    /// <summary>A defence wall, or the wall courses of a house.</summary>
    public const string Wall = "wall";

    /// <summary>A flag's banner.</summary>
    public const string Banner = "banner";

    /// <summary>A sky marker.</summary>
    public const string Marker = "marker";

    /// <summary>A destroyable's breakable blocks, or an object that states no other part.</summary>
    public const string Body = "body";

    /// <summary>A destroyable's bedrock centre.</summary>
    public const string Core = "core";

    /// <summary>A core's casing.</summary>
    public const string Casing = "casing";

    /// <summary>A core's lava.</summary>
    public const string Lava = "lava";

    /// <summary>The bedrock a wool monument's wool is placed on.</summary>
    public const string Pedestal = "pedestal";

    /// <summary>The block over a wool monument's cell.</summary>
    public const string Cap = "cap";

    /// <summary>A wool monument's sign.</summary>
    public const string Sign = "sign";

    /// <summary>A build zone's outline.</summary>
    public const string Outline = "outline";

    /// <summary>The water at y 0 under the build areas.</summary>
    public const string Water = "water";

    /// <summary>A pad's top course, under a control point or a pad stamp.</summary>
    public const string Pad = "pad";

    /// <summary>The cleared air a player captures a control point in.</summary>
    public const string Air = "air";

    /// <summary>The courses under a control point's pad down to the ground.</summary>
    public const string Skirt = "skirt";

    /// <summary>An enclosure's treads and the cheek walls past its surround.</summary>
    public const string Treads = "treads";

    /// <summary>An enclosure's flat entry plates.</summary>
    public const string Plates = "plates";

    /// <summary>An enclosure's lane floor with its air, an observer stand's bedrock pad, or a floor of a house or cave.</summary>
    public const string Floor = "floor";

    /// <summary>The void beside an enclosure's floor.</summary>
    public const string Void = "void";

    /// <summary>An enclosure's fill and bedrock ring.</summary>
    public const string Surround = "surround";

    /// <summary>An enclosure's bedrock: the ring round it and the slab of its roof.</summary>
    public const string Rim = "rim";

    /// <summary>An enclosure's roof slab with its cover, passages and lips, or the roof of a house.</summary>
    public const string Roof = "roof";

    /// <summary>An enclosure's treads cut open to the sky, with the entry plate past each.</summary>
    public const string Flights = "flights";

    /// <summary>The cheek walls beside each enclosure flight that climbs out.</summary>
    public const string Cheeks = "cheeks";

    /// <summary>The default platform round an observer stand.</summary>
    public const string Platform = "platform";

    /// <summary>An observer stand's sign holders.</summary>
    public const string Holders = "holders";

    /// <summary>An observer stand's signs.</summary>
    public const string Signs = "signs";

    /// <summary>The blocks across an opening a player walks through, with the head over a house's.</summary>
    public const string Door = "door";

    /// <summary>The course round a house's plate at the floor.</summary>
    public const string Footing = "footing";

    /// <summary>The rings of a house's floor along its walls.</summary>
    public const string Border = "border";

    /// <summary>The middle of a house's floor inside its border.</summary>
    public const string Inlay = "inlay";

    /// <summary>The course that closes the wall of a storey at its top.</summary>
    public const string Head = "head";

    /// <summary>The posts at the corners of a house.</summary>
    public const string Post = "post";

    /// <summary>The posts between the corners of a house.</summary>
    public const string Bay = "bay";

    /// <summary>The beam ends that run out past the corners of a house.</summary>
    public const string Beam = "beam";

    /// <summary>The windows in the walls of a house.</summary>
    public const string Window = "window";

    /// <summary>The ladder between the storeys of a house.</summary>
    public const string WayUp = "wayUp";

    /// <summary>The walls of a house over its wall top.</summary>
    public const string Gable = "gable";

    /// <summary>The windows in the gables of a house.</summary>
    public const string GableWindow = "gableWindow";

    /// <summary>The edge of a house's roof, with its ridge where that is capped.</summary>
    public const string Verge = "verge";

    /// <summary>The roof over a porch.</summary>
    public const string Canopy = "canopy";

    /// <summary>The edge of the roof over a porch.</summary>
    public const string CanopyVerge = "canopyVerge";

    /// <summary>The posts that carry the roof over a porch.</summary>
    public const string PorchPost = "porchPost";

    /// <summary>The rail round a porch.</summary>
    public const string Rail = "rail";

    /// <summary>The air inside a house, from its floor to its roof.</summary>
    public const string Inside = "inside";

    /// <summary>The ground a tunnel, a chamber, a shaft or a fluid opens.</summary>
    public const string Opened = "opened";

    /// <summary>The water or lava of a fluid.</summary>
    public const string Fluid = "fluid";

    /// <summary>The water that falls past the edge of the ground.</summary>
    public const string Fall = "fall";

    /// <summary>The ladder up a shaft.</summary>
    public const string Ladder = "ladder";

    /// <summary>The blocks lying loose on the floor of a cave.</summary>
    public const string Loose = "loose";

    /// <summary>The mushrooms of a cave.</summary>
    public const string Mushrooms = "mushrooms";

    /// <summary>What hangs from the roof of a cave.</summary>
    public const string Stalactites = "stalactites";

    /// <summary>The ore in the walls and the roof of a cave.</summary>
    public const string Ore = "ore";

    /// <summary>The parts a house built from a style lays blocks under, each recorded under <see cref="House"/>.</summary>
    public static readonly string[] OfHouse = [Foundation, Footing, Floor, Border, Inlay, Wall, Head, Post, Bay, Beam, Door, Window,
        Roof, Verge, Gable, GableWindow, Canopy, CanopyVerge, PorchPost, Rail, WayUp];

    /// <summary>What a piece of <paramref name="kind"/> calls the part an author names <paramref name="word"/>.</summary>
    public static string Of(string kind, string word) => kind == PieceKinds.House && Array.IndexOf(OfHouse, word) >= 0 ? $"{House}/{word}" : word;

    /// <summary>The name of the stamp <paramref name="part"/> was set in under, or null for a part of the piece itself.</summary>
    public static string? Outer(string part) => part.IndexOf('/') is var end and > 0 ? part[..end] : null;

    /// <summary>The base a room's house levels its ground with; its top is the floor.</summary>
    public const string HouseFoundation = $"{House}/{Foundation}";

    /// <summary>The doorways of a house, filled or open, with the head over each.</summary>
    public const string HouseDoor = $"{House}/{Door}";

    /// <summary>What closes a house at the ground: its walls and posts, with the openings in them.</summary>
    public static readonly string[] HouseRing = [$"{House}/{Wall}", $"{House}/{Head}", HouseDoor, $"{House}/{Window}", $"{House}/{Post}", $"{House}/{Bay}", $"{House}/{Beam}"];

    /// <summary>The parts whose cleared cells take no block of another piece.</summary>
    public static readonly string[] KeptClear = [Inside, Door];

    /// <summary>Whether <paramref name="part"/>, or the part it ends in, is one of <see cref="KeptClear"/>.</summary>
    public static bool KeepsClear(string? part) => part is not null && Array.IndexOf(KeptClear, part[(part.LastIndexOf('/') + 1)..]) >= 0;

    /// <summary>Whether a piece may stand in a cell another keeps clear: what the match is played with, or a chest.</summary>
    public static bool StandsInside(string stage, string kind) => stage == BuildStages.GamePieces || kind == PieceKinds.Chest;

    /// <summary>Whether <paramref name="part"/> is <paramref name="whole"/> or a part of a stamp set in under that name.</summary>
    public static bool Within(string? part, string whole) =>
        part is not null && part.StartsWith(whole, StringComparison.Ordinal) && (part.Length == whole.Length || part[whole.Length] == '/');
}
