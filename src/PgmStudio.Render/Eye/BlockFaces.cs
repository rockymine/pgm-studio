using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Eye;

/// <summary>How a block is drawn in a picture made with its sprites.</summary>
public enum FaceForm
{
    /// <summary>A cube: the top sprite on the faces seen from above and below, the side sprite on the four
    /// others — on the boxes <see cref="BlockShape"/> names, for a block that fills less than its cell.</summary>
    Cube,

    /// <summary>Two crossed quads through the cell's centre, the way a plant or a torch is drawn.</summary>
    Cross,

    /// <summary>Not drawn at all — a repeater, a comparator, a brewing stand, a tripwire, a fire, a
    /// portal: a block no shape here is named for, so the ray passes through it.</summary>
    Hidden,
}

/// <summary>Which way a block's grain runs: the axis out of whose two faces its end shows — a log's sawn
/// rings, a quartz pillar's cap.</summary>
public enum Grain
{
    Up,
    AlongX,
    AlongZ,
}

/// <summary>The sprites one block shows.</summary>
/// <param name="Top">The two ends, which its <paramref name="Grain"/> runs out of.</param>
/// <param name="Tint">A fixed multiplier, or null to take the biome's.</param>
/// <param name="SideOverlay">The mask a grass block's side is tinted through.</param>
/// <param name="Front">The sprite on the side <paramref name="Facing"/> names, or null.</param>
public readonly record struct BlockFaces(string Top, string Side, FaceForm Form, uint? Tint = null,
                                         string? SideOverlay = null, Grain Grain = Grain.Up,
                                         string? Front = null, Side Facing = Side.North)
{
    private static readonly string[] Woods = ["oak", "spruce", "birch", "jungle", "acacia", "big_oak"];

    private static readonly string[] Flowers =
    [
        "flower_rose", "flower_blue_orchid", "flower_allium", "flower_houstonia", "flower_tulip_red",
        "flower_tulip_orange", "flower_tulip_white", "flower_tulip_pink", "flower_oxeye_daisy",
    ];

    private static readonly string[] DoublePlants = ["sunflower", "syringa", "grass", "fern", "rose", "paeonia"];

    /// <summary>What nothing is drawn for.</summary>
    public static readonly BlockFaces None = new("", "", FaceForm.Hidden);

    private const uint Untinted = 0xFFFFFF;

    private static readonly HashSet<int> Thin =
    [
        Blocks.Air, Blocks.PistonMoving, Blocks.Fire, Blocks.NetherPortal, Blocks.RepeaterOff, Blocks.Repeater,
        Blocks.BrewingStand, Blocks.TripwireHook, Blocks.Tripwire, Blocks.ComparatorOff, Blocks.Comparator,
    ];

    /// <summary>The sprites <paramref name="id"/>:<paramref name="data"/> shows, or null for a block no sprite
    /// is named for — which a picture draws in its palette colour instead. A block the terrain palette offers
    /// answers the faces <see cref="BlockLook"/> measured, so a sprite name is stated once. A door's data is what
    /// <see cref="BlockShape.DoorData"/> resolves.</summary>
    public static BlockFaces? Of(int id, int data)
    {
        if (Thin.Contains(id)) return None;
        if (Plant(id, data) is { } plant) return plant;
        if (id == Blocks.Grass)
            return new BlockFaces("grass_top", "grass_side", FaceForm.Cube, SideOverlay: "grass_side_overlay");
        if (BlockLook.Top(id, data) is { } top && BlockLook.Side(id, data) is { } side)
            return Cube(top.Texture, side.Texture);
        return Other(id, data);
    }

    /// <summary>The top sprite of the plant a double plant's lower half is, for its upper half to take.</summary>
    public static BlockFaces UpperHalf(int lowerData)
    {
        var name = DoublePlants[Math.Clamp(lowerData & 7, 0, DoublePlants.Length - 1)];
        return new BlockFaces($"double_plant_{name}_top", "", FaceForm.Cross,
            Tint: name is "grass" or "fern" ? null : Untinted);
    }

    /// <summary>A banner's cloth in the wool sprite, dyed <paramref name="color"/>.</summary>
    public static BlockFaces Banner(string color) => Cube("wool_colored_white", "wool_colored_white",
        (uint)Blocks.PackedRgb(Blocks.Wool, WoolColors.DamageOf(color)));

    private static BlockFaces Cube(string top, string side, uint? tint = null) => new(top, side, FaceForm.Cube, tint);

    private static BlockFaces Cross(string sprite, uint? tint = Untinted) => new(sprite, "", FaceForm.Cross, tint);

    private static BlockFaces? Plant(int id, int data) => id switch
    {
        Blocks.Sapling => Cross($"sapling_{(data & 7) switch { 1 => "spruce", 2 => "birch", 3 => "jungle", 4 => "acacia", 5 => "roofed_oak", _ => "oak" }}"),
        Blocks.Cobweb => Cross("web"),
        Blocks.TallGrass => (data & 3) switch { 1 => Cross("tallgrass", null), 2 => Cross("fern", null), _ => Cross("deadbush") },
        Blocks.DeadBush => Cross("deadbush"),
        Blocks.Dandelion => Cross("flower_dandelion"),
        Blocks.Flower => Cross(Flowers[Math.Clamp(data, 0, Flowers.Length - 1)]),
        Blocks.BrownMushroom => Cross("mushroom_brown"),
        Blocks.RedMushroom => Cross("mushroom_red"),
        Blocks.Wheat => Cross("wheat_stage_7"),
        Blocks.SugarCane => Cross("reeds", null),
        Blocks.NetherWart => Cross("nether_wart_stage_2"),
        Blocks.Carrots => Cross("carrots_stage_3"),
        Blocks.Potatoes => Cross("potatoes_stage_3"),
        Blocks.DoublePlant when (data & 8) == 0 => new BlockFaces(
            $"double_plant_{DoublePlants[Math.Clamp(data & 7, 0, DoublePlants.Length - 1)]}_bottom", "",
            FaceForm.Cross, (data & 7) is 2 or 3 ? null : Untinted),
        _ => null,
    };

    private static BlockFaces? Other(int id, int data) => id switch
    {
        Blocks.Bedrock => Cube("bedrock", "bedrock"),
        Blocks.Water or Blocks.StationaryWater => Cube("water_still", "water_still"),
        Blocks.Lava or Blocks.StationaryLava => Cube("lava_still", "lava_still"),
        Blocks.GoldOre => Cube("gold_ore", "gold_ore"),
        Blocks.LapisLazuliOre => Cube("lapis_ore", "lapis_ore"),
        Blocks.DiamondOre => Cube("diamond_ore", "diamond_ore"),
        Blocks.RedstoneOre or Blocks.RedstoneOreLit => Cube("redstone_ore", "redstone_ore"),
        Blocks.EmeraldOre => Cube("emerald_ore", "emerald_ore"),
        Blocks.NetherQuartzOre => Cube("quartz_ore", "quartz_ore"),
        Blocks.GoldBlock => Cube("gold_block", "gold_block"),
        Blocks.DiamondBlock => Cube("diamond_block", "diamond_block"),
        Blocks.RedstoneBlock => Cube("redstone_block", "redstone_block"),
        Blocks.Log or Blocks.Log2 => Log(id, data),
        Blocks.Leaves or Blocks.Leaves2 => Leaves(id, data),
        Blocks.Glass or Blocks.GlassPane => Cube("glass", "glass"),
        Blocks.StainedGlass or Blocks.StainedGlassPane => Cube($"glass_{WoolColors.All[data & 15]}", $"glass_{WoolColors.All[data & 15]}"),
        Blocks.Wool => Cube($"wool_colored_{WoolColors.All[data & 15]}", $"wool_colored_{WoolColors.All[data & 15]}"),
        Blocks.StainedClay => Cube($"hardened_clay_stained_{WoolColors.All[data & 15]}", $"hardened_clay_stained_{WoolColors.All[data & 15]}"),
        Blocks.DoubleStoneSlab or Blocks.StoneSlab => Slab(data),
        Blocks.DoubleWoodenSlab or Blocks.WoodenSlab => Cube($"planks_{Woods[(data & 7) % Woods.Length]}", $"planks_{Woods[(data & 7) % Woods.Length]}"),
        Blocks.DoubleRedSandstoneSlab or Blocks.RedSandstoneSlab => Cube("red_sandstone_top", (id, data) == (Blocks.DoubleRedSandstoneSlab, 8) ? "red_sandstone_top" : "red_sandstone_normal"),
        Blocks.OakStairs or Blocks.OakFence or Blocks.OakFenceGate => Cube("planks_oak", "planks_oak"),
        Blocks.SpruceStairs or Blocks.SpruceFenceGate or Blocks.SpruceFence => Cube("planks_spruce", "planks_spruce"),
        Blocks.BirchStairs or Blocks.BirchFenceGate or Blocks.BirchFence => Cube("planks_birch", "planks_birch"),
        Blocks.JungleStairs or Blocks.JungleFenceGate or Blocks.JungleFence => Cube("planks_jungle", "planks_jungle"),
        Blocks.AcaciaStairs or Blocks.AcaciaFenceGate or Blocks.AcaciaFence => Cube("planks_acacia", "planks_acacia"),
        Blocks.DarkOakStairs or Blocks.DarkOakFenceGate or Blocks.DarkOakFence => Cube("planks_big_oak", "planks_big_oak"),
        Blocks.Chest => Chest("normal", data),
        Blocks.TrappedChest => Chest("trapped", data),
        Blocks.EnderChest => Chest("ender", data),
        Blocks.Torch => Cross("torch_on"),
        Blocks.RedstoneTorchOff => Cross("redstone_torch_off"),
        Blocks.RedstoneTorch => Cross("redstone_torch_on"),
        Blocks.RedstoneWire => new BlockFaces("redstone_dust_cross", "", FaceForm.Cube, Tint: RedstonePower(data)),
        Blocks.Ladder => Cube("ladder", "ladder"),
        Blocks.Vine => Cube("vine", "vine"),
        Blocks.LilyPad => Cube("waterlily", "waterlily", LilyPadGreen),
        Blocks.Carpet => Cube($"wool_colored_{WoolColors.All[data & 15]}", $"wool_colored_{WoolColors.All[data & 15]}"),
        Blocks.CobblestoneStairs => Cube("cobblestone", "cobblestone"),
        Blocks.BrickStairs => Cube("brick", "brick"),
        Blocks.StoneBrickStairs => Cube("stonebrick", "stonebrick"),
        Blocks.NetherBrickFence or Blocks.NetherBrickStairs => Cube("nether_brick", "nether_brick"),
        Blocks.SandstoneStairs => Cube("sandstone_top", "sandstone_normal"),
        Blocks.QuartzStairs => Cube("quartz_block_top", "quartz_block_side"),
        Blocks.RedSandstoneStairs => Cube("red_sandstone_top", "red_sandstone_normal"),
        Blocks.CobblestoneWall => (data & 1) == 1 ? Cube("cobblestone_mossy", "cobblestone_mossy") : Cube("cobblestone", "cobblestone"),
        Blocks.Sandstone => Cube("sandstone_top", (data & 3) switch { 1 => "sandstone_carved", 2 => "sandstone_smooth", _ => "sandstone_normal" }),
        Blocks.RedSandstone => Cube("red_sandstone_top", (data & 3) switch { 1 => "red_sandstone_carved", 2 => "red_sandstone_smooth", _ => "red_sandstone_normal" }),
        Blocks.QuartzBlock => (data & 7) switch
        {
            1 => Cube("quartz_block_chiseled_top", "quartz_block_chiseled"),
            3 => new BlockFaces("quartz_block_lines_top", "quartz_block_lines", FaceForm.Cube, Grain: Grain.AlongX),
            4 => new BlockFaces("quartz_block_lines_top", "quartz_block_lines", FaceForm.Cube, Grain: Grain.AlongZ),
            >= 2 => Cube("quartz_block_lines_top", "quartz_block_lines"),
            _ => Cube("quartz_block_top", "quartz_block_side"),
        },
        Blocks.StandingSign or Blocks.WallSign or Blocks.WoodenButton or Blocks.WoodenPressurePlate => Cube("planks_oak", "planks_oak"),
        Blocks.StandingBanner or Blocks.WallBanner => Banner("white"),
        Blocks.Lever => Cube("cobblestone", "cobblestone"),
        Blocks.StoneButton or Blocks.StonePressurePlate or Blocks.MobHead => Cube("stone", "stone"),
        Blocks.GoldPressurePlate => Cube("gold_block", "gold_block"),
        Blocks.IronPressurePlate => Cube("iron_block", "iron_block"),
        Blocks.Rail => Cube(data is >= 6 and <= 9 ? "rail_normal_turned" : "rail_normal", "rail_normal"),
        Blocks.PoweredRail => Rail("rail_golden", data),
        Blocks.DetectorRail => Rail("rail_detector", data),
        Blocks.ActivatorRail => Rail("rail_activator", data),
        Blocks.Trapdoor => Cube("trapdoor", "trapdoor"),
        Blocks.IronTrapdoor => Cube("iron_trapdoor", "iron_trapdoor"),
        Blocks.OakDoor => Door("wood", data),
        Blocks.IronDoor => Door("iron", data),
        Blocks.SpruceDoor => Door("spruce", data),
        Blocks.BirchDoor => Door("birch", data),
        Blocks.JungleDoor => Door("jungle", data),
        Blocks.AcaciaDoor => Door("acacia", data),
        Blocks.DarkOakDoor => Door("dark_oak", data),
        Blocks.IronBars => Cube("iron_bars", "iron_bars"),
        Blocks.FlowerPot => Cube("flower_pot", "flower_pot"),
        Blocks.Cauldron => Cube("cauldron_top", "cauldron_side"),
        Blocks.Hopper => Cube("hopper_top", "hopper_outside"),
        Blocks.DaylightSensor => Cube("daylight_detector_top", "daylight_detector_side"),
        Blocks.DaylightSensorInverted => Cube("daylight_detector_inverted_top", "daylight_detector_side"),
        Blocks.Anvil => Cube($"anvil_top_damaged_{Math.Min((data >> 2) & 3, 2)}", "anvil_base"),
        Blocks.EnchantingTable => Cube("enchanting_table_top", "enchanting_table_side"),
        Blocks.EndPortalFrame => Cube("endframe_top", "endframe_side"),
        Blocks.Cake => Cube("cake_top", "cake_side"),
        Blocks.Bed => (data & 8) != 0 ? Cube("bed_head_top", "bed_head_side") : Cube("bed_feet_top", "bed_feet_side"),
        Blocks.Tnt => Cube("tnt_top", "tnt_side"),
        Blocks.Bookshelf => Cube("planks_oak", "bookshelf"),
        Blocks.MobSpawner => Cube("mob_spawner", "mob_spawner"),
        Blocks.CraftingTable => Cube("crafting_table_top", "crafting_table_side"),
        Blocks.Furnace => Fronted("furnace_front_off", data),
        Blocks.FurnaceLit => Fronted("furnace_front_on", data),
        Blocks.Dispenser => Fronted("dispenser_front_horizontal", data),
        Blocks.Dropper => Fronted("dropper_front_horizontal", data),
        Blocks.SnowLayer or Blocks.SnowBlock => Cube("snow", "snow"),
        Blocks.Cactus => Cube("cactus_top", "cactus_side"),
        Blocks.Jukebox => Cube("jukebox_top", "jukebox_side"),
        Blocks.Pumpkin or Blocks.JackOLantern => Cube("pumpkin_top", "pumpkin_side"),
        Blocks.Netherrack => Cube("netherrack", "netherrack"),
        Blocks.Glowstone => Cube("glowstone", "glowstone"),
        Blocks.InfestedStone => (data & 7) switch
        {
            1 => Cube("cobblestone", "cobblestone"),
            2 => Cube("stonebrick", "stonebrick"),
            _ => Cube("stone", "stone"),
        },
        Blocks.BrownMushroomBlock => Mushroom("mushroom_block_skin_brown", data),
        Blocks.RedMushroomBlock => Mushroom("mushroom_block_skin_red", data),
        Blocks.RedstoneLampOff => Cube("redstone_lamp_off", "redstone_lamp_off"),
        Blocks.RedstoneLamp => Cube("redstone_lamp_on", "redstone_lamp_on"),
        Blocks.SeaLantern => Cube("sea_lantern", "sea_lantern"),
        Blocks.HayBale => (data & 12) switch
        {
            4 => new BlockFaces("hay_block_top", "hay_block_side", FaceForm.Cube, Grain: Grain.AlongX),
            8 => new BlockFaces("hay_block_top", "hay_block_side", FaceForm.Cube, Grain: Grain.AlongZ),
            _ => Cube("hay_block_top", "hay_block_side"),
        },
        _ => null,
    };

    /// <summary>A door half by the sprite of its wood and, from bit 3 of its data, which half it is.</summary>
    private static BlockFaces Door(string wood, int data)
    {
        var sprite = $"door_{wood}_{((data & 8) != 0 ? "upper" : "lower")}";
        return Cube(sprite, sprite);
    }

    /// <summary>A powered, detector or activator rail, in its lit sprite once bit 3 of its data says it is on.</summary>
    private static BlockFaces Rail(string sprite, int data) =>
        Cube((data & 8) != 0 ? $"{sprite}_powered" : sprite, sprite);

    /// <summary>A log by its axis bits: standing up, lying along x, lying along z, or bark on all six faces —
    /// the last is a tree's, and the only one that shows no sawn end.</summary>
    private static BlockFaces Log(int id, int data)
    {
        var wood = Woods[Math.Min((data & 3) + (id == Blocks.Log2 ? 4 : 0), Woods.Length - 1)];
        return (data & 12) switch
        {
            4 => new BlockFaces($"log_{wood}_top", $"log_{wood}", FaceForm.Cube, Grain: Grain.AlongX),
            8 => new BlockFaces($"log_{wood}_top", $"log_{wood}", FaceForm.Cube, Grain: Grain.AlongZ),
            12 => Cube($"log_{wood}", $"log_{wood}"),
            _ => Cube($"log_{wood}_top", $"log_{wood}"),
        };
    }

    /// <summary>A furnace, dispenser or dropper: furnace stone all round and <paramref name="front"/> on the
    /// side its data faces. One facing up or down shows no front, since its face is on the top or bottom.</summary>
    private static BlockFaces Fronted(string front, int data) => BlockGeometry.Front(data & 7) is { } facing
        ? new BlockFaces("furnace_top", "furnace_side", FaceForm.Cube, Front: front, Facing: facing)
        : Cube("furnace_top", "furnace_side");

    /// <summary>A chest, drawn from the faces <see cref="BlockTextureSet"/> cuts out of its entity texture,
    /// its latch on the side its data says it looks toward.</summary>
    private static BlockFaces Chest(string kind, int data) =>
        new($"chest_{kind}_top", $"chest_{kind}_side", FaceForm.Cube, Tint: Untinted, Front: $"chest_{kind}_front",
            Facing: BlockGeometry.Front(data) ?? PgmStudio.Geom.Side.North);

    /// <summary>The colour the game multiplies a lily pad by, the same in every biome.</summary>
    private const uint LilyPadGreen = 0x208030;

    /// <summary>The colour the game multiplies redstone wire's greyscale sprite by at a power of
    /// <paramref name="data"/>, from a dull red at none to a bright one at fifteen, in the game's own single
    /// precision.</summary>
    public static uint RedstonePower(int data)
    {
        var power = Math.Clamp(data, 0, 15);
        var share = power / 15f;
        var red = power == 0 ? 0.3f : share * 0.6f + 0.4f;
        var green = Math.Max(0f, share * share * 0.7f - 0.5f);
        var blue = Math.Max(0f, share * share * 0.6f - 0.7f);
        return ((uint)(red * 255f) << 16) | ((uint)(green * 255f) << 8) | (uint)(blue * 255f);
    }

    private static BlockFaces Leaves(int id, int data)
    {
        var kind = Math.Min((data & 3) + (id == Blocks.Leaves2 ? 4 : 0), Woods.Length - 1);
        var sprite = $"leaves_{Woods[kind]}";
        // Spruce and birch leaves are the one pair the game colours alike in every biome.
        return kind switch
        {
            1 => Cube(sprite, sprite, 0x619961),
            2 => Cube(sprite, sprite, 0x80A755),
            _ => Cube(sprite, sprite),
        };
    }

    /// <summary>A mushroom block, whose data says which faces show <paramref name="cap"/>, pore or stem: 0 pore
    /// all round, 10 stem sides under a pore top, 15 stem all round, and every other value cap on top.</summary>
    private static BlockFaces Mushroom(string cap, int data) => (data & 0xF) switch
    {
        0 => Cube("mushroom_block_inside", "mushroom_block_inside"),
        10 => Cube("mushroom_block_inside", "mushroom_block_skin_stem"),
        15 => Cube("mushroom_block_skin_stem", "mushroom_block_skin_stem"),
        _ => Cube(cap, cap),
    };

    private static BlockFaces Slab(int data) => (data & 7) switch
    {
        1 => Cube("sandstone_top", "sandstone_normal"),
        2 => Cube("planks_oak", "planks_oak"),
        3 => Cube("cobblestone", "cobblestone"),
        4 => Cube("brick", "brick"),
        5 => Cube("stonebrick", "stonebrick"),
        6 => Cube("nether_brick", "nether_brick"),
        7 => Cube("quartz_block_top", "quartz_block_side"),
        _ => Cube("stone_slab_top", "stone_slab_side"),
    };
}
