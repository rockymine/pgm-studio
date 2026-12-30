namespace PgmStudio.Minecraft.Palette;

/// <summary>A block as the game's state files name it.</summary>
/// <param name="Name">The state file, such as <c>oak_stairs</c>.</param>
/// <param name="Properties">Properties by name, an empty value for a bare key.</param>
public sealed record GameState(string Name, IReadOnlyDictionary<string, string> Properties)
{
    /// <summary>The state file's key for these properties, or <c>normal</c> where there are none.</summary>
    public string Key => KeyOf(Properties);

    /// <summary>The key properties make: each <c>name=value</c>, ordered by name, joined by commas.</summary>
    public static string KeyOf(IReadOnlyDictionary<string, string> properties) => properties.Count == 0
        ? "normal"
        : string.Join(',', properties.OrderBy(property => property.Key, StringComparer.Ordinal)
            .Select(property => property.Value.Length == 0 ? property.Key : $"{property.Key}={property.Value}"));
}

/// <summary>Which state of the game's own files an id and its data are.</summary>
public static class BlockStates
{
    /// <summary>The six sides of a cell, in the order of a front's data.</summary>
    public static readonly string[] CellSides = ["down", "up", "north", "south", "west", "east"];

    private static readonly string[] Buttons =
        [CellSides[0], CellSides[5], CellSides[4], CellSides[3], CellSides[2], CellSides[1]];

    private static readonly string[] Quarters = ["south", "west", "north", "east"];
    private static readonly string[] Climbing = ["east", "west", "south", "north"];
    private static readonly string[] Mounts = ["up", "east", "west", "south", "north", "up"];
    private static readonly string[] Levers = ["down_x", "east", "west", "south", "north", "up_z", "up_x", "down_z"];
    private static readonly string[] DoorFacings = ["east", "south", "west", "north"];
    private static readonly string[] Traps = ["north", "south", "west", "east"];
    private static readonly string[] Rails =
    [
        "north_south", "east_west", "ascending_east", "ascending_west", "ascending_north", "ascending_south",
        "south_east", "south_west", "north_west", "north_east",
    ];

    private static readonly string[] Caps =
    [
        "all_inside", "north_west", "north", "north_east", "west", "center", "east", "south_west", "south",
        "south_east", "stem", "all_inside", "all_inside", "all_inside", "all_outside", "all_stem",
    ];

    /// <summary>The state of <paramref name="id"/>:<paramref name="data"/>, or null where none exists.</summary>
    /// <param name="id">The block's id.</param>
    /// <param name="data">Its data, with bit 8 on an upper plant half.</param>
    /// <param name="around">Properties its neighbours decide, replacing its data's.</param>
    public static GameState? Of(int id, int data, IReadOnlyDictionary<string, string>? around = null)
    {
        var quartzColumn = id == Blocks.QuartzBlock && data is >= 2 and <= 4;
        var kind = id == Blocks.DoublePlant ? data & 7 : id == Blocks.QuartzBlock && data > 4 ? 0 : data;
        var name = quartzColumn ? "quartz_column" : Blocks.At(id, kind)?.State;
        if (name is null) return null;

        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        Stated(id, data, properties);
        if (around is not null)
            foreach (var (property, value) in around) properties[property] = value;
        if (id is Blocks.PumpkinStem or Blocks.MelonStem && properties["facing"] != "up") properties.Remove("age");
        return new GameState(name, properties);
    }

    private static void Stated(int id, int data, Dictionary<string, string> p)
    {
        void Set(string name, string value) => p[name] = value;
        void Flag(string name, bool value) => Set(name, value ? "true" : "false");
        void Number(string name, int value) => Set(name, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        void Pick(string name, string[] words, int at) => Set(name, words[Math.Clamp(at, 0, words.Length - 1)]);
        void Sides(string value)
        {
            foreach (var side in (string[])["north", "east", "south", "west"]) Set(side, value);
        }

        switch (Blocks.MeaningOf(id))
        {
            case DataMeaning.Stair:
                Pick("facing", Climbing, data & 3);
                Set("half", (data & Blocks.StairUpsideDown) != 0 ? "top" : "bottom");
                Set("shape", "straight");
                break;
            case DataMeaning.Half:
                Set("half", (data & Blocks.SlabUpperHalf) != 0 ? "top" : "bottom");
                break;
            case DataMeaning.Door:
                Set("half", (data & Blocks.DoorUpperHalf) != 0 ? "upper" : "lower");
                Pick("facing", DoorFacings, data & 3);
                Flag("open", (data & 4) != 0);
                Set("hinge", (data & Blocks.DoorUpperHalf) != 0 && (data & Blocks.DoorHingeRight) != 0 ? "right" : "left");
                break;
            case DataMeaning.Trapdoor:
                Pick("facing", Traps, data & 3);
                Set("half", (data & 8) != 0 ? "top" : "bottom");
                Flag("open", (data & 4) != 0);
                break;
            case DataMeaning.Rail:
                Pick("shape", Rails, data);
                break;
            case DataMeaning.PoweredRail:
                Pick("shape", Rails[..6], data & 7);
                Flag("powered", (data & 8) != 0);
                break;
            case DataMeaning.Lever:
                Pick("facing", Levers, data & 7);
                Flag("powered", (data & 8) != 0);
                break;
            case DataMeaning.Axis:
                Set("axis", (data & 12) switch { 4 => "x", 8 => "z", 12 when id != Blocks.HayBale => "none", _ => "y" });
                break;
            case DataMeaning.PillarAxis when data is >= 2 and <= 4:
                Set("axis", data switch { 3 => "x", 4 => "z", _ => "y" });
                break;
            case DataMeaning.PortalAxis:
                Set("axis", (data & 3) == 2 ? "z" : "x");
                break;
            case DataMeaning.Vine:
                foreach (var side in Geom.Sides.All)
                    Flag(side.ToString().ToLowerInvariant(), BlockGeometry.ClingsTo(data).Contains(side));
                Flag("up", data == 0);
                break;
            case DataMeaning.CapFaces:
                Pick("variant", Caps, data & 15);
                break;
        }

        switch (id)
        {
            case Blocks.Torch or Blocks.RedstoneTorch or Blocks.RedstoneTorchOff:
                Pick("facing", Mounts, data & 7);
                break;
            case Blocks.StoneButton or Blocks.WoodenButton:
                Pick("facing", Buttons, data & 7);
                Flag("powered", (data & 8) != 0);
                break;
            case Blocks.Furnace or Blocks.FurnaceLit or Blocks.Ladder:
                Pick("facing", CellSides, Math.Max(data & 7, 2));
                break;
            case Blocks.Dispenser or Blocks.Dropper:
                Pick("facing", CellSides, data & 7);
                break;
            case Blocks.Hopper:
                Pick("facing", CellSides, (data & 7) == 1 ? 0 : data & 7);
                break;
            case Blocks.Piston or Blocks.StickyPiston:
                Pick("facing", CellSides, data & 7);
                Flag("extended", (data & 8) != 0);
                break;
            case Blocks.PistonHead:
                Pick("facing", CellSides, data & 7);
                Set("type", (data & 8) != 0 ? "sticky" : "normal");
                Flag("short", false);
                break;
            case Blocks.Pumpkin or Blocks.JackOLantern:
                Pick("facing", Quarters, data & 3);
                break;
            case Blocks.Bed:
                Pick("facing", Quarters, data & 3);
                Set("part", (data & 8) != 0 ? "head" : "foot");
                break;
            case Blocks.Anvil:
                Pick("facing", Quarters, data & 3);
                Number("damage", Math.Min(data >> 2, 2));
                break;
            case Blocks.OakFenceGate or Blocks.SpruceFenceGate or Blocks.BirchFenceGate or Blocks.JungleFenceGate
                or Blocks.DarkOakFenceGate or Blocks.AcaciaFenceGate:
                Pick("facing", Quarters, data & 3);
                Flag("open", (data & 4) != 0);
                Flag("in_wall", false);
                break;
            case Blocks.RepeaterOff or Blocks.Repeater:
                Pick("facing", Quarters, data & 3);
                Number("delay", (data >> 2) + 1);
                Flag("locked", false);
                break;
            case Blocks.ComparatorOff or Blocks.Comparator:
                Pick("facing", Quarters, data & 3);
                Set("mode", (data & 4) != 0 ? "subtract" : "compare");
                Flag("powered", (data & 8) != 0);
                break;
            case Blocks.Cocoa:
                Pick("facing", Quarters, data & 3);
                Number("age", Math.Min((data >> 2) & 3, 2));
                break;
            case Blocks.TripwireHook:
                Pick("facing", Quarters, data & 3);
                Flag("attached", (data & 4) != 0);
                Flag("powered", (data & 8) != 0);
                Flag("suspended", false);
                break;
            case Blocks.Tripwire:
                Flag("attached", (data & 4) != 0);
                Flag("suspended", (data & 2) != 0);
                Sides("false");
                break;
            case Blocks.EndPortalFrame:
                Pick("facing", Quarters, data & 3);
                Flag("eye", (data & 4) != 0);
                break;
            case Blocks.RedstoneWire:
                Sides("none");
                break;
            case Blocks.Fire:
                Sides("false");
                Flag("alt", false);
                Flag("flip", false);
                Number("upper", 0);
                break;
            case Blocks.Grass or Blocks.Mycelium:
                Flag("snowy", false);
                break;
            case Blocks.Dirt when (data & 3) == 2:
                Flag("snowy", false);
                break;
            case Blocks.DoubleStoneSlab or Blocks.DoubleRedSandstoneSlab when (data & 8) != 0:
                Set("all", "");
                break;
            case Blocks.SnowLayer:
                Number("layers", (data & 7) + 1);
                break;
            case Blocks.Cake:
                Number("bites", Math.Min(data & 7, 6));
                break;
            case Blocks.Cauldron:
                Number("level", Math.Min(data & 3, 3));
                break;
            case Blocks.DaylightSensor or Blocks.DaylightSensorInverted or Blocks.GoldPressurePlate
                or Blocks.IronPressurePlate:
                Number("power", data & 15);
                break;
            case Blocks.StonePressurePlate or Blocks.WoodenPressurePlate:
                Flag("powered", data != 0);
                break;
            case Blocks.Farmland:
                Number("moisture", data & 7);
                break;
            case Blocks.Wheat or Blocks.Carrots or Blocks.Potatoes:
                Number("age", data & 7);
                break;
            case Blocks.PumpkinStem or Blocks.MelonStem:
                Number("age", data & 7);
                Set("facing", "up");
                break;
            case Blocks.NetherWart:
                Number("age", data & 3);
                break;
            case Blocks.Sapling:
                Number("stage", (data >> 3) & 1);
                break;
            case Blocks.Sponge:
                Flag("wet", (data & 1) != 0);
                break;
            case Blocks.BrewingStand:
                for (var bottle = 0; bottle < 3; bottle++) Flag($"has_bottle_{bottle}", (data & (1 << bottle)) != 0);
                break;
            case Blocks.FlowerPot:
                Set("contents", "empty");
                break;
            case Blocks.DoublePlant:
                Set("half", (data & 8) != 0 ? "upper" : "lower");
                break;
        }

        if (Blocks.Is(id, BlockTag.Fence | BlockTag.Pane) || id == Blocks.IronBars) Sides("false");
        if (id == Blocks.CobblestoneWall)
        {
            Sides("false");
            Flag("up", true);
        }
    }
}
