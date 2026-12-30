using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Palette;

/// <summary>Which way a block is turned, as its data states it, and the data of its image under a turn.</summary>
public static class BlockGeometry
{
    /// <summary>The two bits naming the side of its cube a stair's raised half sits on — the direction it
    /// climbs <em>toward</em>. A stair counts them from its own corner (east 0, west 1, south 2, north 3) and
    /// shares them with nothing else, which is why <see cref="Fronting"/> is a separate four numbers.</summary>
    public static int StairFacing(Side toward) => toward switch
    {
        Side.West => Blocks.StairWest,
        Side.East => Blocks.StairEast,
        Side.North => Blocks.StairNorth,
        _ => Blocks.StairSouth,
    };

    /// <summary>The nibble a block mounted with a front takes so that front looks <paramref name="toward"/> —
    /// north 2, south 3, west 4, east 5. A wall sign, a ladder, a chest and a furnace all read the same four
    /// numbers, so this is one table rather than one per block; a stair reads
    /// <see cref="StairFacing"/> instead.
    ///
    /// <para>What a block hangs <em>on</em> is the opposite of what it looks toward — the block behind a
    /// ladder is what holds it up — so a caller that has the wall rather than the view passes
    /// <see cref="Sides.Opposite"/>.</para></summary>
    public static int Fronting(Side toward) => toward switch
    {
        Side.North => 2,
        Side.South => 3,
        Side.West => 4,
        _ => 5,
    };

    /// <summary>The data of a standing banner turned to <paramref name="yaw"/>, in degrees clockwise from south.</summary>
    public static int Standing(double yaw) => (int)Math.Round((yaw % 360 + 360) % 360 / 22.5) % 16;

    /// <summary>A door's lower block, closed and facing <paramref name="toward"/> — east 0, south 1, west 2,
    /// north 3, the direction a player placing it looks.</summary>
    public static int DoorLower(Side toward) => toward switch
    {
        Side.East => 0,
        Side.South => 1,
        Side.West => 2,
        _ => 3,
    };

    /// <summary>A door's upper block, hinged on the right of the way it faces or on the left.</summary>
    public static int DoorUpper(bool hingeRight) => Blocks.DoorUpperHalf | (hingeRight ? Blocks.DoorHingeRight : 0);

    /// <summary>A stair turned to climb toward <paramref name="toward"/>, upright or hung upside down.
    ///
    /// <para>A stair's whole data value is geometry — two bits of facing and the upside-down flag — so it
    /// carries no variant nibble of its own, and which wood or stone it is, is which block id it is.</para></summary>
    public static int Stair(Side toward, bool upsideDown = false) =>
        StairFacing(toward) | (upsideDown ? Blocks.StairUpsideDown : 0);

    /// <summary>The data of a log or a pillar lying with an end toward a side, or standing upright.</summary>
    /// <param name="id">The block's id.</param>
    /// <param name="data">The data that names its species.</param>
    /// <param name="toward">A side one end faces; null stands it upright.</param>
    public static int Log(int id, int data, Side? toward)
    {
        var axis = toward is not { } side ? 0 : side.AlongX() ? 2 : 1;
        return Blocks.MeaningOf(id) == DataMeaning.PillarAxis ? 2 + axis : (data & 3) | (axis << 2);
    }

    /// <summary>A block's data with every direction it states turned; other bits and other blocks keep theirs.</summary>
    /// <param name="id">The block's id.</param>
    /// <param name="data">The data as authored.</param>
    /// <param name="turn">The turn of the image the block is laid in.</param>
    public static int Turned(int id, int data, Turn turn) => turn == Turn.None ? data : Blocks.MeaningOf(id) switch
    {
        DataMeaning.Axis when turn.Transposes() && (data & 12) is 4 or 8 => data ^ 12,
        DataMeaning.PillarAxis when turn.Transposes() && data is 3 or 4 => 7 - data,
        DataMeaning.PortalAxis when turn.Transposes() && data is 1 or 2 => 3 - data,
        DataMeaning.Stair => Turned(data, 3, 0, StairSides, turn),
        DataMeaning.Front => Turned(data, 7, 2, FrontSides, turn),
        DataMeaning.Facing => Turned(data, 3, 0, Quarters, turn),
        DataMeaning.Mount => Turned(data, 7, 1, StairSides, turn),
        DataMeaning.Lever => turn.Transposes() && (data & 7) is 0 or 5 or 6 or 7
            ? (data & 8) | LeverAcross[data & 7]
            : Turned(data, 7, 1, StairSides, turn),
        DataMeaning.Door when (data & Blocks.DoorUpperHalf) != 0 => turn.Reflects() ? data ^ Blocks.DoorHingeRight : data,
        DataMeaning.Door => Turned(data, 3, 0, DoorSides, turn),
        DataMeaning.Trapdoor => Turned(data, 3, 0, TrapdoorSides, turn),
        DataMeaning.Rail => TurnedRail(data, 15, turn),
        DataMeaning.PoweredRail when (data & 7) <= 5 => TurnedRail(data, 7, turn),
        DataMeaning.Rotation => TurnedStep(data, turn),
        DataMeaning.Vine => ClingsTo(data).Sum(side => VineSides.First(one => one.Edge == side.Turned(turn)).Bit),
        DataMeaning.CapFaces => Turned(data, 15, 1, CapParts, turn),
        _ => data,
    };

    private static readonly (int X, int Z)[]
        StairSides = [(1, 0), (-1, 0), (0, 1), (0, -1)],
        FrontSides = [(0, -1), (0, 1), (-1, 0), (1, 0)],
        Quarters = [(0, 1), (-1, 0), (0, -1), (1, 0)],
        DoorSides = [(1, 0), (0, 1), (-1, 0), (0, -1)],
        TrapdoorSides = [(0, 1), (0, -1), (1, 0), (-1, 0)],
        RailRises = [(1, 0), (-1, 0), (0, -1), (0, 1)],
        RailBends = [(1, 1), (-1, 1), (-1, -1), (1, -1)],
        CapParts = [(-1, -1), (0, -1), (1, -1), (-1, 0), (0, 0), (1, 0), (-1, 1), (0, 1), (1, 1)];

    private static readonly Dictionary<int, int> LeverAcross = new() { [0] = 7, [7] = 0, [5] = 6, [6] = 5 };

    private static int Turned(int data, int bits, int first, (int X, int Z)[] directions, Turn turn)
    {
        var stated = (data & bits) - first;
        if (stated < 0 || stated >= directions.Length) return data;
        return (data & ~bits) | (first + Array.IndexOf(directions, turn.Direction(directions[stated].X, directions[stated].Z)));
    }

    private static int TurnedRail(int data, int bits, Turn turn) => (data & bits) switch
    {
        0 or 1 => turn.Transposes() ? data ^ 1 : data,
        <= 5 => Turned(data, bits, 2, RailRises, turn),
        _ => Turned(data, bits, 6, RailBends, turn),
    };

    /// <summary>A floor head's rotation, 0 north and clockwise in sixteenths, once turned.</summary>
    public static int TurnedSkull(int rotation, Turn turn) => (TurnedStep((rotation + 8) & 15, turn) + 8) & 15;

    private static int TurnedStep(int data, Turn turn)
    {
        var south = 4 * Array.IndexOf(Quarters, turn.Direction(0, 1));
        return (south + (turn.Reflects() ? -data : data)) & 15;
    }

    /// <summary>The way a fronted block's data says it looks — the reading of <see cref="Fronting"/> — or
    /// null for a front facing up or down.</summary>
    public static Side? Front(int data) =>
        Sides.All.Cast<Side?>().FirstOrDefault(edge => Fronting(edge!.Value) == (data & 7));

    /// <summary>The sides of its own cell a vine's mask says it clings to, each the side the block holding it
    /// up stands on. A vine hanging from the block above clings to none of them.</summary>
    public static IEnumerable<Side> ClingsTo(int vineData) =>
        VineSides.Where(side => (vineData & side.Bit) != 0).Select(side => side.Edge);

    /// <summary>Which side of its own block a vine clings to, as the bit and the offset to the block holding
    /// it up.</summary>
    private const int VineSouth = 1, VineWest = 2, VineNorth = 4, VineEast = 8;

    private static readonly (int Bit, Side Edge)[] VineSides =
        [(VineSouth, Side.South), (VineWest, Side.West), (VineNorth, Side.North), (VineEast, Side.East)];

    /// <summary>A slab in the upper or lower half of its cube, keeping the three low bits that say what it is
    /// made of. An upper slab is the lintel over an opening and the underside of a course; a lower one is the
    /// sill beneath it and the tread of a step.</summary>
    public static int Slab(int variant, bool upper) =>
        (variant & 0x7) | (upper ? Blocks.SlabUpperHalf : 0);

    /// <summary>
    /// Which way the stair at one end of a <b>run</b> faces so its raised half is on the outside of the pair.
    ///
    /// <para>Two stairs turned back to back are the shape a great deal of this world is built from: the top
    /// corners of an arch, the four quarters of a lattice, the ends of a moulding. The pair is always the
    /// same — each stair climbing toward its own end of the run, so the quarter each is missing faces the
    /// other — and the only thing that varies is which axis the run lies on.</para>
    /// </summary>
    /// <param name="alongX">Whether the run's along axis is x, as a wall facing ±z has.</param>
    /// <param name="atLowEnd">Whether this is the low end of the run rather than the high one.</param>
    public static Side Outward(bool alongX, bool atLowEnd) => alongX
        ? atLowEnd ? Side.West : Side.East
        : atLowEnd ? Side.North : Side.South;

    /// <summary>The stair at one end of a run, turned outward and hung upside down — the corner of an arched
    /// head, and of the upper course of a lattice.</summary>
    public static int CornerStair(bool alongX, bool atLowEnd, bool upsideDown = true) =>
        Stair(Outward(alongX, atLowEnd), upsideDown);
}
