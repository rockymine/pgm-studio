namespace PgmStudio.Minecraft.Palette;

/// <summary>One block of the catalogue: an id with the data that picks this kind of it.</summary>
/// <param name="Id">The numeric id.</param>
/// <param name="Data">The data value that picks the kind.</param>
/// <param name="Name">The game's name, unique in the catalogue.</param>
/// <param name="Material">The Bukkit name map.xml uses, one per id.</param>
/// <param name="Rgb">The colour seen from above.</param>
/// <param name="Tags">The groupings it belongs to.</param>
/// <param name="Meaning">What the rest of its data states.</param>
/// <param name="CutFrom">The material shared with its stair or slab, or null.</param>
/// <param name="Tint">The biome colour it takes.</param>
/// <param name="Drops">Items it yields that build nothing, by Bukkit name.</param>
/// <param name="State">Its state file's name, or null where the game has none.</param>
public sealed record Block(int Id, int Data, string Name, string Material, uint Rgb, BlockTag Tags, DataMeaning Meaning,
    string? CutFrom, TintChannel Tint, IReadOnlyList<string> Drops, string? State)
{
    /// <summary>The colour as <c>#rrggbb</c>.</summary>
    public string Hex { get; } = $"#{Rgb:x6}";
}

/// <summary>A grouping of blocks, where a union asks for any of its members.</summary>
[Flags]
public enum BlockTag
{
    None = 0,

    /// <summary>Water and lava.</summary>
    Liquid = 1 << 0,

    Log = 1 << 1,
    Leaves = 1 << 2,

    /// <summary>What grows on the ground: flowers, grass, crops, vines, cactus.</summary>
    Growing = 1 << 3,

    /// <summary>What an author stands on the ground: a fence, a torch, a rail, a chest, a carpet.</summary>
    Placed = 1 << 4,

    /// <summary>Earth, turf and sediment.</summary>
    Soil = 1 << 5,

    Ore = 1 << 6,

    /// <summary>Snow and ice.</summary>
    Frozen = 1 << 7,

    Stair = 1 << 8,

    /// <summary>A half height slab; a double slab is <see cref="DoubleSlab"/>.</summary>
    Slab = 1 << 9,

    DoubleSlab = 1 << 10,

    /// <summary>A full cube of glass, plain or stained.</summary>
    Glass = 1 << 11,

    Pane = 1 << 12,
    Fence = 1 << 13,
    FenceGate = 1 << 14,
    Door = 1 << 15,
    Trapdoor = 1 << 16,
    Rail = 1 << 17,
    Plate = 1 << 18,
    Button = 1 << 19,

    /// <summary>What a player climbs: a ladder and a vine.</summary>
    Climbable = 1 << 20,

    /// <summary>What fills its cube.</summary>
    Full = 1 << 21,

    /// <summary>What a player's body passes through on foot, air aside.</summary>
    Passed = 1 << 22,

    /// <summary>What a player's eye stops at.</summary>
    StopsSight = 1 << 23,

    /// <summary>What a world never puts on its own surface.</summary>
    Built = 1 << 24,

    /// <summary>What is only ever the top course of the ground: grass, podzol, mycelium, farmland.</summary>
    Surfacing = 1 << 25,

    /// <summary>What PGM repaints in a control point's display regions.</summary>
    Recoloured = 1 << 26,

    /// <summary>What states a dye colour as its data.</summary>
    Dyed = 1 << 27,

    /// <summary>What counts as a block to bridge with where a kit hands it out.</summary>
    Buildable = 1 << 28,

    /// <summary>A full cube light passes into, so no torch hangs on its side.</summary>
    Translucent = 1 << 29,

    /// <summary>What a camera looks past: neither in the way of sight nor carrying a player.</summary>
    LookedPast = 1 << 30,

    /// <summary>The wood and leaves of a tree.</summary>
    Tree = Log | Leaves,

    /// <summary>What stands on the ground.</summary>
    OnGround = Tree | Growing | Placed,

    /// <summary>What a pass reading the shape of a build looks through; a log is part of the build.</summary>
    SeenThrough = Leaves | Growing | Placed,

    /// <summary>What a player opens on foot; a closed trapdoor is as often a floor.</summary>
    Openable = Door | FenceGate,
}

/// <summary>What the data of a block states beyond which kind it is.</summary>
public enum DataMeaning
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Bits 4 and 8: 0 upright, 4 along x, 8 along z, 12 bark on every face.</summary>
    Axis,

    /// <summary>2 upright, 3 along x, 4 along z; 0 and 1 are kinds with no axis.</summary>
    PillarAxis,

    /// <summary>1 along x, 2 along z.</summary>
    PortalAxis,

    /// <summary>The side it climbs toward (0 east, 1 west, 2 south, 3 north), and bit 4 upside down.</summary>
    Stair,

    /// <summary>Bit 8 the upper half of its cube.</summary>
    Half,

    /// <summary>The side its front looks to: 0 down, 1 up, 2 north, 3 south, 4 west, 5 east.</summary>
    Front,

    /// <summary>Low two bits a quarter: 0 south, 1 west, 2 north, 3 east.</summary>
    Facing,

    /// <summary>The way it points from its holder: 0 down, 1 east, 2 west, 3 south, 4 north, 5 up.</summary>
    Mount,

    /// <summary><see cref="Mount"/> on a wall; 5 and 6 on the floor along z and x, 7 and 0 on the ceiling.</summary>
    Lever,

    /// <summary>Lower half 0 east, 1 south, 2 west, 3 north, bit 4 open; upper half bit 8, bit 1 hinge.</summary>
    Door,

    /// <summary>The side it hangs on (0 south, 1 north, 2 east, 3 west), bit 4 open, bit 8 upper half.</summary>
    Trapdoor,

    /// <summary>0 z, 1 x; 2 to 5 rise east, west, north, south; 6 to 9 bend SE, SW, NW, NE.</summary>
    Rail,

    /// <summary>Low three bits as the first six of <see cref="Rail"/>; bit 8 powered.</summary>
    PoweredRail,

    /// <summary>Sixteen steps clockwise from south.</summary>
    Rotation,

    /// <summary>A mask of the sides it clings to: 1 south, 2 west, 4 north, 8 east.</summary>
    Vine,

    /// <summary>1 to 9 the part of a cap, in rows from the north west; 0, 10, 14, 15 are kinds.</summary>
    CapFaces,

    /// <summary>How much of it there is: water, snow layers, bites of cake.</summary>
    Level,

    /// <summary>How far it has grown.</summary>
    Growth,

    /// <summary>How strongly it is powered.</summary>
    Power,

    /// <summary>A state with no direction, such as a leaf's decay or a primed trap.</summary>
    State,
}
