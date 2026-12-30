using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Render.Eye;

/// <summary>What the blocks around a block decide of how it is drawn, in the words of the game's state
/// files.</summary>
public static class BlockNeighbours
{
    /// <summary>The data a block is drawn with and what its neighbours give it.</summary>
    public static (int Data, IReadOnlyDictionary<string, string>? Properties) Of(VoxelWorld world, int x, int y, int z,
                                                                               int id, int data) =>
        Asks(id, data) ? Read(world, x, y, z, id, data) : (data, null);

    private static bool Asks(int id, int data) =>
        Blocks.Is(id, BlockTag.Door | BlockTag.Stair | BlockTag.Fence | BlockTag.Pane | BlockTag.FenceGate)
        || id is Blocks.CobblestoneWall or Blocks.IronBars or Blocks.Grass or Blocks.Mycelium or Blocks.Vine
            or Blocks.PumpkinStem or Blocks.MelonStem or Blocks.Tripwire or Blocks.RedstoneWire or Blocks.Water
            or Blocks.StationaryWater or Blocks.Lava or Blocks.StationaryLava
        || id == Blocks.Dirt && (data & 3) == 2
        || id == Blocks.DoublePlant && (data & 8) != 0;

    private static (int Data, IReadOnlyDictionary<string, string>? Properties) Read(VoxelWorld world, int x, int y,
                                                                                  int z, int id, int data)
    {
        var at = new BlockPlace(x, y, z);
        (int Id, int Data) Block(BlockPlace place) => world.GetBlock(place.X, place.Y, place.Z);
        BlockPlace Beside(Side side) => at.Column.Toward(side) is var column ? (column.X, y, column.Z) : default;
        (int Id, int Data) Above() => Block((x, y + 1, z));
        (int Id, int Data) Below() => Block((x, y - 1, z));
        Dictionary<string, string> words = new(StringComparer.Ordinal);
        void Each(Func<Side, bool> joins)
        {
            foreach (var side in Sides.All) words[side.ToString().ToLowerInvariant()] = joins(side) ? "true" : "false";
        }

        if (Blocks.Is(id, BlockTag.Door))
        {
            var upper = (data & Blocks.DoorUpperHalf) != 0;
            var (otherId, otherData) = upper ? Below() : Above();
            var other = otherId == id ? otherData : 0;
            var (lower, hinge) = upper ? (other, data) : (data, other);
            words["facing"] = BlockStates.Of(id, lower & 7)!.Properties["facing"];
            words["open"] = (lower & 4) != 0 ? "true" : "false";
            words["hinge"] = (hinge & Blocks.DoorHingeRight) != 0 ? "right" : "left";
            return (data, words);
        }
        if (id == Blocks.DoublePlant && (data & 8) != 0) return (8 | (Below().Data & 7), null);
        if (Blocks.Is(id, BlockTag.Stair))
        {
            var shape = StairShape(data, side => Block(Beside(side)) is var (other, turned) && Blocks.Is(other, BlockTag.Stair)
                ? turned : null);
            if (shape != "straight") words["shape"] = shape;
        }
        else if (Blocks.Is(id, BlockTag.Fence) || id == Blocks.CobblestoneWall || Blocks.Is(id, BlockTag.Pane)
                 || id == Blocks.IronBars)
        {
            Each(side => Joins(id, Block(Beside(side))));
            if (id == Blocks.CobblestoneWall)
                words["up"] = RunsStraight(words) && Above().Id == Blocks.Air ? "false" : "true";
        }
        else if (Blocks.Is(id, BlockTag.FenceGate))
        {
            var alongX = (data & 1) == 0;
            var walled = (alongX ? (Side[])[Side.East, Side.West] : [Side.North, Side.South])
                .Any(side => Block(Beside(side)).Id == Blocks.CobblestoneWall);
            if (walled) words["in_wall"] = "true";
        }
        else if (id is Blocks.Water or Blocks.StationaryWater)
        {
            if (Above().Id is Blocks.Water or Blocks.StationaryWater) words["full"] = "true";
        }
        else if (id is Blocks.Lava or Blocks.StationaryLava)
        {
            if (Above().Id is Blocks.Lava or Blocks.StationaryLava) words["full"] = "true";
        }
        else if (id is Blocks.Grass or Blocks.Mycelium || id == Blocks.Dirt && (data & 3) == 2)
        {
            if (Above().Id is Blocks.SnowLayer or Blocks.SnowBlock) words["snowy"] = "true";
        }
        else if (id == Blocks.Vine)
        {
            if (Blocks.Is(Above().Id, Above().Data, BlockTag.Full)) words["up"] = "true";
        }
        else if (id is Blocks.PumpkinStem or Blocks.MelonStem && (data & 7) == 7)
        {
            var fruit = id == Blocks.PumpkinStem ? Blocks.Pumpkin : Blocks.Melon;
            foreach (var side in Sides.All)
                if (Block(Beside(side)).Id == fruit) words["facing"] = side.ToString().ToLowerInvariant();
        }
        else if (id == Blocks.Tripwire)
            Each(side => Block(Beside(side)).Id is Blocks.Tripwire or Blocks.TripwireHook);
        else if (id == Blocks.RedstoneWire)
        {
            var covered = Blocks.Is(Above().Id, Above().Data, BlockTag.Full);
            foreach (var side in Sides.All)
            {
                var (nextId, nextData) = Block(Beside(side));
                var next = Beside(side);
                var full = Blocks.Is(nextId, nextData, BlockTag.Full);
                words[side.ToString().ToLowerInvariant()] =
                    !covered && full && Block((next.X, y + 1, next.Z)).Id == Blocks.RedstoneWire ? "up"
                    : Conducts(nextId) || !full && Block((next.X, y - 1, next.Z)).Id == Blocks.RedstoneWire ? "side"
                    : "none";
            }
        }
        return (data, words.Count == 0 ? null : words);
    }

    private static bool RunsStraight(Dictionary<string, string> words)
    {
        bool Set(string side) => words[side] == "true";
        return Set("north") == Set("south") && Set("east") == Set("west") && Set("north") != Set("east");
    }

    private static bool Conducts(int id) => id is Blocks.RedstoneWire or Blocks.RedstoneTorch or Blocks.RedstoneTorchOff
        or Blocks.Repeater or Blocks.RepeaterOff or Blocks.Comparator or Blocks.ComparatorOff or Blocks.RedstoneBlock
        or Blocks.Lever || Blocks.Is(id, BlockTag.Button | BlockTag.Plate);

    private static bool Joins(int id, (int Id, int Data) next)
    {
        var (other, data) = next;
        var glass = Blocks.Is(other, BlockTag.Glass);
        var pane = Blocks.Is(id, BlockTag.Pane) || id == Blocks.IronBars;
        if (pane && (Blocks.Is(other, BlockTag.Pane) || other == Blocks.IronBars || glass)) return true;
        if (id == Blocks.CobblestoneWall && other == id) return true;
        if (Blocks.Is(id, BlockTag.Fence) && Blocks.Is(other, BlockTag.Fence))
            return (id == Blocks.NetherBrickFence) == (other == Blocks.NetherBrickFence);
        if (!pane && Blocks.Is(other, BlockTag.FenceGate)) return true;
        if (other is Blocks.Pumpkin or Blocks.JackOLantern or Blocks.Melon) return false;
        return other != Blocks.Air && !glass && !Blocks.Is(other, BlockTag.Leaves | BlockTag.LookedPast)
            && Blocks.Is(other, data, BlockTag.Full);
    }

    private static string StairShape(int data, Func<Side, int?> stairAt)
    {
        var climbs = Climbs(data);
        if (TurnsTo(climbs) is { } outer && !RunsOn(outer.Opposite()))
            return outer == climbs.Turned(Turn.Anticlockwise) ? "outer_left" : "outer_right";
        if (TurnsTo(climbs.Opposite()) is { } inner && !RunsOn(inner))
            return inner == climbs.Turned(Turn.Anticlockwise) ? "inner_left" : "inner_right";
        return "straight";

        Side? TurnsTo(Side beside) => stairAt(beside) is { } other && ((other ^ data) & Blocks.StairUpsideDown) == 0
            && Climbs(other) is var turned && turned.AlongX() != climbs.AlongX() ? turned : null;
        bool RunsOn(Side beside) => stairAt(beside) is { } other && ((other ^ data) & 7) == 0;
    }

    private static Side Climbs(int data) => Sides.All.First(side => BlockGeometry.StairFacing(side) == (data & 3));
}
