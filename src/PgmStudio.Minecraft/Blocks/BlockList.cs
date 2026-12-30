using PgmStudio.Vocabulary;
using Means = PgmStudio.Minecraft.Palette.DataMeaning;
using Tag = PgmStudio.Minecraft.Palette.BlockTag;

namespace PgmStudio.Minecraft.Palette;

/// <summary>The rows of the catalogue: every id from 0 to 197 once, with every kind its data picks.</summary>
public static partial class Blocks
{
    private const Tag Cube = Tag.Full | Tag.StopsSight;

    internal static readonly string[] Woods = ["oak", "spruce", "birch", "jungle", "acacia", "dark_oak"];

    private static readonly IReadOnlyList<Row> Rows =
    [
        One(Air, "Air", "AIR", 0x000000, Means.None, Tag.None),
        Kinds(Stone, "STONE", Means.None, Cube | Tag.Buildable, kindBits: 7, kinds:
        [
            new(0, "Stone", 0x7E7E7E, State: "stone", CutFrom: "stone"),
            new(1, "Granite", 0x997162, State: "granite", CutFrom: "granite"),
            new(2, "Polished Granite", 0x9C6C5B, State: "smooth_granite", CutFrom: "granite"),
            new(3, "Diorite", 0xACACAE, State: "diorite", CutFrom: "diorite"),
            new(4, "Polished Diorite", 0xB7B7B9, State: "smooth_diorite", CutFrom: "diorite"),
            new(5, "Andesite", 0x8A8A8D, State: "andesite", CutFrom: "andesite"),
            new(6, "Polished Andesite", 0x8E8E91, State: "smooth_andesite", CutFrom: "andesite"),
        ]),
        One(Grass, "Grass Block", "GRASS", 0x79C05A, Means.None, Cube | Tag.Soil | Tag.Surfacing | Tag.Buildable, tint: TintChannel.Grass, state: "grass"),
        Kinds(Dirt, "DIRT", Means.None, Cube | Tag.Soil | Tag.Buildable, kindBits: 3, kinds:
        [
            new(0, "Dirt", 0x866043, State: "dirt"),
            new(1, "Coarse Dirt", 0x7E5A3C, State: "coarse_dirt"),
            new(2, "Podzol", 0x5D421F, State: "podzol", Tags: Tag.Surfacing),
        ]),
        One(Cobblestone, "Cobblestone", "COBBLESTONE", 0x7A7A7A, Means.None, Cube | Tag.Buildable, cutFrom: "cobblestone", state: "cobblestone"),
        Kinds(Planks, "WOOD", Means.None, Cube | Tag.Built | Tag.Buildable, kindBits: 7, state: "{wood}_planks", kinds:
        [
            new(0, "Oak Planks", 0xA2814E, CutFrom: "oak"),
            new(1, "Spruce Planks", 0x725430, CutFrom: "spruce"),
            new(2, "Birch Planks", 0xC4B078, CutFrom: "birch"),
            new(3, "Jungle Planks", 0x9A6E4D, CutFrom: "jungle"),
            new(4, "Acacia Planks", 0xA95C33, CutFrom: "acacia"),
            new(5, "Dark Oak Planks", 0x422B14, CutFrom: "dark oak"),
        ]),
        Kinds(Sapling, "SAPLING", Means.Growth, Tag.Growing | Tag.Passed | Tag.LookedPast, kindBits: 7, drops: ["sapling"], state: "{wood}_sapling", kinds:
        [
            new(0, "Oak Sapling", 0x4E6F37),
            new(1, "Spruce Sapling", 0x3F5A32),
            new(2, "Birch Sapling", 0x7F9B62),
            new(3, "Jungle Sapling", 0x386E2A),
            new(4, "Acacia Sapling", 0x77872E),
            new(5, "Dark Oak Sapling", 0x40602A),
        ]),
        One(Bedrock, "Bedrock", "BEDROCK", 0x565656, Means.None, Cube | Tag.Buildable, state: "bedrock"),
        One(Water, "Water (flowing)", "WATER", 0x3F76E4, Means.Level, Tag.Liquid, tint: TintChannel.Water),
        One(StationaryWater, "Water", "STATIONARY_WATER", 0x3F76E4, Means.Level, Tag.Liquid, tint: TintChannel.Water),
        One(Lava, "Lava (flowing)", "LAVA", 0xD45A12, Means.Level, Tag.StopsSight | Tag.Liquid),
        One(StationaryLava, "Lava", "STATIONARY_LAVA", 0xD45A12, Means.Level, Tag.StopsSight | Tag.Liquid),
        Kinds(Sand, "SAND", Means.None, Cube | Tag.Soil | Tag.Buildable, kindBits: 1, kinds:
        [
            new(0, "Sand", 0xDBD3A0, State: "sand"),
            new(1, "Red Sand", 0xA95821, State: "red_sand"),
        ]),
        One(Gravel, "Gravel", "GRAVEL", 0x837F7E, Means.None, Cube | Tag.Soil | Tag.Buildable, drops: ["flint"], state: "gravel"),
        One(GoldOre, "Gold Ore", "GOLD_ORE", 0xE7B33B, Means.None, Cube | Tag.Ore, state: "gold_ore"),
        One(IronOre, "Iron Ore", "IRON_ORE", 0xD8AF93, Means.None, Cube | Tag.Ore, state: "iron_ore"),
        One(CoalOre, "Coal Ore", "COAL_ORE", 0x373737, Means.None, Cube | Tag.Ore, drops: ["coal"], state: "coal_ore"),
        Kinds(Log, "LOG", Means.Axis, Cube | Tag.Log | Tag.Buildable, kindBits: 3, state: "{wood}_log", kinds:
        [
            new(0, "Oak Log", 0x9C7F4E, CutFrom: "oak"),
            new(1, "Spruce Log", 0x6C4D2D, CutFrom: "spruce"),
            new(2, "Birch Log", 0xB8A679, CutFrom: "birch"),
            new(3, "Jungle Log", 0x9A7248, CutFrom: "jungle"),
        ]),
        Kinds(Leaves, "LEAVES", Means.State, Cube | Tag.Leaves | Tag.Buildable | Tag.Translucent, kindBits: 3, drops: ["sapling", "apple"], state: "{wood}_leaves", kinds:
        [
            new(0, "Oak Leaves", 0x3F7C22, Tint: TintChannel.Foliage),
            new(1, "Spruce Leaves", 0x33582F),
            new(2, "Birch Leaves", 0x6E8C49),
            new(3, "Jungle Leaves", 0x438224, Tint: TintChannel.Foliage),
        ]),
        Kinds(Sponge, "SPONGE", Means.None, Cube | Tag.Buildable, kindBits: 1, kinds:
        [
            new(0, "Sponge", 0xC2BE49, State: "sponge"),
            new(1, "Wet Sponge", 0xA5A63C, State: "sponge"),
        ]),
        One(Glass, "Glass", "GLASS", 0xC0DCE0, Means.None, Tag.Full | Tag.Built | Tag.Glass | Tag.Buildable | Tag.Translucent, state: "glass"),
        One(LapisLazuliOre, "Lapis Lazuli Ore", "LAPIS_ORE", 0x2B5CB8, Means.None, Cube | Tag.Ore, drops: ["ink sack"], state: "lapis_ore"),
        One(LapisLazuliBlock, "Lapis Lazuli Block", "LAPIS_BLOCK", 0x1E438C, Means.None, Cube | Tag.Buildable, state: "lapis_block"),
        One(Dispenser, "Dispenser", "DISPENSER", 0x6F6F6F, Means.Front, Cube | Tag.Placed, state: "dispenser"),
        Kinds(Sandstone, "SANDSTONE", Means.None, Cube | Tag.Built | Tag.Buildable, kindBits: 3, kinds:
        [
            new(0, "Sandstone", 0xD9CFA1, State: "sandstone", CutFrom: "sandstone"),
            new(1, "Chiseled Sandstone", 0xD6CB9C, State: "chiseled_sandstone", CutFrom: "sandstone"),
            new(2, "Smooth Sandstone", 0xD8CEA0, State: "smooth_sandstone", CutFrom: "sandstone"),
        ]),
        One(NoteBlock, "Note Block", "NOTE_BLOCK", 0x66432D, Means.None, Cube, state: "noteblock"),
        One(Bed, "Bed", "BED_BLOCK", 0x9B322D, Means.Facing, Tag.Placed, drops: ["bed"], state: "bed"),
        One(PoweredRail, "Powered Rail", "POWERED_RAIL", 0x8B7B55, Means.PoweredRail, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["powered rail"], state: "golden_rail"),
        One(DetectorRail, "Detector Rail", "DETECTOR_RAIL", 0x7E7156, Means.PoweredRail, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["detector rail"], state: "detector_rail"),
        One(StickyPiston, "Sticky Piston", "PISTON_STICKY_BASE", 0x7C8B54, Means.Front, Cube | Tag.Placed, state: "sticky_piston"),
        One(Cobweb, "Cobweb", "WEB", 0xE0E0E0, Means.None, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["string", "web"], state: "web"),
        Kinds(TallGrass, "LONG_GRASS", Means.None, Tag.Growing | Tag.Passed | Tag.LookedPast, kindBits: 3, family: ("Grass", 0x6EA83E), drops: ["seeds", "long grass"], tint: TintChannel.Grass, kinds:
        [
            new(0, "Shrub", 0x7A6A3D, State: "dead_bush"),
            new(1, "Grass", 0x6EA83E, State: "tall_grass"),
            new(2, "Fern", 0x5E9B36, State: "fern"),
        ]),
        One(DeadBush, "Dead Bush", "DEAD_BUSH", 0x946428, Means.None, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["dead bush"], state: "dead_bush"),
        One(Piston, "Piston", "PISTON_BASE", 0x9C8151, Means.Front, Cube | Tag.Placed, state: "piston"),
        One(PistonHead, "Piston Head", "PISTON_EXTENSION", 0x9C8151, Means.Front, Tag.Placed, state: "piston_head"),
        Kinds(Wool, "WOOL", Means.None, Cube | Tag.Built | Tag.Recoloured | Tag.Dyed | Tag.Buildable, kindBits: 15, family: ("Wool", 0xDDDDDD), state: "{dye}_wool", kinds:
        [
            new(0, "White Wool", 0xDDDDDD),
            new(1, "Orange Wool", 0xDB7D3E),
            new(2, "Magenta Wool", 0xB350BC),
            new(3, "Light Blue Wool", 0x6A8AC9),
            new(4, "Yellow Wool", 0xB1A627),
            new(5, "Lime Wool", 0x41AE38),
            new(6, "Pink Wool", 0xD08499),
            new(7, "Gray Wool", 0x404040),
            new(8, "Light Gray Wool", 0x9AA1A1),
            new(9, "Cyan Wool", 0x2E6E89),
            new(10, "Purple Wool", 0x7E3DB5),
            new(11, "Blue Wool", 0x2E388D),
            new(12, "Brown Wool", 0x4F321F),
            new(13, "Green Wool", 0x35461B),
            new(14, "Red Wool", 0x963430),
            new(15, "Black Wool", 0x191616),
        ]),
        One(PistonMoving, "Moving Piston", "PISTON_MOVING_PIECE", 0x9C8151, Means.Front, Tag.Placed | Tag.Passed | Tag.LookedPast),
        One(Dandelion, "Dandelion", "YELLOW_FLOWER", 0xD3D82F, Means.None, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["yellow flower"], state: "dandelion"),
        Kinds(Flower, "RED_ROSE", Means.None, Tag.Growing | Tag.Passed | Tag.LookedPast, kindBits: 15, family: ("Flower", 0xB02A20), drops: ["red rose"], kinds:
        [
            new(0, "Poppy", 0xB02A20, State: "poppy"),
            new(1, "Blue Orchid", 0x2E8FBB, State: "blue_orchid"),
            new(2, "Allium", 0xA97BC6, State: "allium"),
            new(3, "Azure Bluet", 0xDDE0E3, State: "houstonia"),
            new(4, "Red Tulip", 0xB32A25, State: "red_tulip"),
            new(5, "Orange Tulip", 0xC87018, State: "orange_tulip"),
            new(6, "White Tulip", 0xD8DCD8, State: "white_tulip"),
            new(7, "Pink Tulip", 0xD69ABF, State: "pink_tulip"),
            new(8, "Oxeye Daisy", 0xE0E2C6, State: "oxeye_daisy"),
        ]),
        One(BrownMushroom, "Brown Mushroom", "BROWN_MUSHROOM", 0x9A7458, Means.None, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["brown mushroom"], state: "brown_mushroom"),
        One(RedMushroom, "Red Mushroom", "RED_MUSHROOM", 0xC6423B, Means.None, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["red mushroom"], state: "red_mushroom"),
        One(GoldBlock, "Gold Block", "GOLD_BLOCK", 0xF9EC4E, Means.None, Cube | Tag.Buildable, state: "gold_block"),
        One(IronBlock, "Iron Block", "IRON_BLOCK", 0xDBDBDB, Means.None, Cube | Tag.Buildable, state: "iron_block"),
        Kinds(DoubleStoneSlab, "DOUBLE_STEP", Means.State, Cube | Tag.DoubleSlab | Tag.Built | Tag.Buildable, kindBits: 7, kinds:
        [
            new(0, "Double Stone Slab", 0xA8A8A8, State: "stone_double_slab", CutFrom: "stone"),
            new(1, "Double Sandstone Slab", 0xD9CFA1, State: "sandstone_double_slab", CutFrom: "sandstone"),
            new(2, "Double Wooden Slab", 0xA2814E, State: "wood_old_double_slab", CutFrom: "oak"),
            new(3, "Double Cobblestone Slab", 0x7A7A7A, State: "cobblestone_double_slab", CutFrom: "cobblestone"),
            new(4, "Double Brick Slab", 0x96604D, State: "brick_double_slab", CutFrom: "brick"),
            new(5, "Double Stone Brick Slab", 0x7A7A7A, State: "stone_brick_double_slab", CutFrom: "stone brick"),
            new(6, "Double Nether Brick Slab", 0x2D171B, State: "nether_brick_double_slab", CutFrom: "nether brick"),
            new(7, "Double Quartz Slab", 0xECE9E2, State: "quartz_double_slab", CutFrom: "quartz"),
        ]),
        Kinds(StoneSlab, "STEP", Means.Half, Tag.StopsSight | Tag.Built | Tag.Buildable, kindBits: 7, drops: ["step"], kinds:
        [
            new(0, "Stone Slab", 0xA8A8A8, State: "stone_slab", CutFrom: "stone"),
            new(1, "Sandstone Slab", 0xD9CFA1, State: "sandstone_slab", CutFrom: "sandstone"),
            new(2, "Wooden Slab", 0xA2814E, State: "wood_old_slab", CutFrom: "oak"),
            new(3, "Cobblestone Slab", 0x7A7A7A, State: "cobblestone_slab", CutFrom: "cobblestone"),
            new(4, "Brick Slab", 0x96604D, State: "brick_slab", CutFrom: "brick"),
            new(5, "Stone Brick Slab", 0x7A7A7A, State: "stone_brick_slab", CutFrom: "stone brick"),
            new(6, "Nether Brick Slab", 0x2D171B, State: "nether_brick_slab", CutFrom: "nether brick"),
            new(7, "Quartz Slab", 0xECE9E2, State: "quartz_slab", CutFrom: "quartz"),
        ]),
        One(Bricks, "Bricks", "BRICK", 0x96604D, Means.None, Cube | Tag.Built | Tag.Buildable, cutFrom: "brick", state: "brick_block"),
        One(Tnt, "TNT", "TNT", 0xA03B2E, Means.State, Cube | Tag.Translucent, state: "tnt"),
        One(Bookshelf, "Bookshelf", "BOOKSHELF", 0x6E563A, Means.None, Cube | Tag.Built | Tag.Buildable, drops: ["book"], state: "bookshelf"),
        One(MossyCobblestone, "Mossy Cobblestone", "MOSSY_COBBLESTONE", 0x6E7B62, Means.None, Cube | Tag.Buildable, cutFrom: "mossy cobblestone", state: "mossy_cobblestone"),
        One(Obsidian, "Obsidian", "OBSIDIAN", 0x15121F, Means.None, Cube | Tag.Buildable, state: "obsidian"),
        One(Torch, "Torch", "TORCH", 0xDFAF4A, Means.Mount, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["torch"], state: "torch"),
        One(Fire, "Fire", "FIRE", 0xDB7A18, Means.State, Tag.Placed | Tag.LookedPast, state: "fire"),
        One(MobSpawner, "Mob Spawner", "MOB_SPAWNER", 0x1E2A34, Means.None, Cube | Tag.Placed, state: "mob_spawner"),
        One(OakStairs, "Oak Stairs", "WOOD_STAIRS", 0xA2814E, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "oak", drops: ["wood stairs"], state: "oak_stairs"),
        One(Chest, "Chest", "CHEST", 0xA2763C, Means.Front, Tag.Placed | Tag.Built, drops: ["chest"]),
        One(RedstoneWire, "Redstone Wire", "REDSTONE_WIRE", 0xA01A0F, Means.Power, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["redstone"], state: "redstone_wire"),
        One(DiamondOre, "Diamond Ore", "DIAMOND_ORE", 0x45DDD2, Means.None, Cube | Tag.Ore, drops: ["diamond"], state: "diamond_ore"),
        One(DiamondBlock, "Diamond Block", "DIAMOND_BLOCK", 0x62DBD6, Means.None, Cube | Tag.Built | Tag.Buildable, state: "diamond_block"),
        One(CraftingTable, "Crafting Table", "WORKBENCH", 0x6B472A, Means.None, Cube | Tag.Built, state: "crafting_table"),
        One(Wheat, "Wheat", "CROPS", 0xA89B3E, Means.Growth, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["wheat", "seeds"], state: "wheat"),
        One(Farmland, "Farmland", "SOIL", 0x6A4A2C, Means.Level, Cube | Tag.Soil | Tag.Surfacing, state: "farmland"),
        One(Furnace, "Furnace", "FURNACE", 0x6F6F6F, Means.Front, Cube | Tag.Built, state: "furnace"),
        One(FurnaceLit, "Furnace (lit)", "BURNING_FURNACE", 0x6F6F6F, Means.Front, Cube | Tag.Built, state: "lit_furnace"),
        One(StandingSign, "Sign", "SIGN_POST", 0xA2814E, Means.Rotation, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["sign"]),
        One(OakDoor, "Oak Door", "WOODEN_DOOR", 0x86653A, Means.Door, Tag.StopsSight | Tag.Placed | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["wood door"], state: "wooden_door"),
        One(Ladder, "Ladder", "LADDER", 0x8A6B3F, Means.Front, Tag.Placed | Tag.Climbable | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["ladder"], state: "ladder"),
        One(Rail, "Rail", "RAILS", 0x8B7B55, Means.Rail, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["rails"], state: "rail"),
        One(CobblestoneStairs, "Cobblestone Stairs", "COBBLESTONE_STAIRS", 0x7A7A7A, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "cobblestone", drops: ["cobblestone stairs"], state: "stone_stairs"),
        One(WallSign, "Wall Sign", "WALL_SIGN", 0xA2814E, Means.Front, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["sign"]),
        One(Lever, "Lever", "LEVER", 0x7C6647, Means.Lever, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["lever"], state: "lever"),
        One(StonePressurePlate, "Stone Pressure Plate", "STONE_PLATE", 0x7E7E7E, Means.Power, Tag.Placed | Tag.Passed | Tag.Plate | Tag.LookedPast, drops: ["stone plate"], state: "stone_pressure_plate"),
        One(IronDoor, "Iron Door", "IRON_DOOR_BLOCK", 0xC4C4C4, Means.Door, Tag.StopsSight | Tag.Placed | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["iron door"], state: "iron_door"),
        One(WoodenPressurePlate, "Wooden Pressure Plate", "WOOD_PLATE", 0xA2814E, Means.Power, Tag.Placed | Tag.Passed | Tag.Plate | Tag.LookedPast, drops: ["wood plate"], state: "wooden_pressure_plate"),
        One(RedstoneOre, "Redstone Ore", "REDSTONE_ORE", 0xAA1E1E, Means.None, Cube | Tag.Ore, drops: ["redstone"], state: "redstone_ore"),
        One(RedstoneOreLit, "Redstone Ore (lit)", "GLOWING_REDSTONE_ORE", 0xC42222, Means.None, Cube | Tag.Ore, drops: ["redstone"], state: "lit_redstone_ore"),
        One(RedstoneTorchOff, "Redstone Torch (off)", "REDSTONE_TORCH_OFF", 0x5C1E14, Means.Mount, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["redstone torch on"], state: "unlit_redstone_torch"),
        One(RedstoneTorch, "Redstone Torch", "REDSTONE_TORCH_ON", 0xC42B1D, Means.Mount, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["redstone torch on"], state: "redstone_torch"),
        One(StoneButton, "Stone Button", "STONE_BUTTON", 0x7E7E7E, Means.Mount, Tag.Placed | Tag.Passed | Tag.Button | Tag.LookedPast, drops: ["stone button"], state: "stone_button"),
        One(SnowLayer, "Snow Layer", "SNOW", 0xF5FAFA, Means.Level, Tag.Placed | Tag.Frozen | Tag.Passed, drops: ["snow ball"], state: "snow_layer"),
        One(Ice, "Ice", "ICE", 0x91B7FB, Means.None, Cube | Tag.Frozen | Tag.Buildable | Tag.Translucent, state: "ice"),
        One(SnowBlock, "Snow Block", "SNOW_BLOCK", 0xF5FAFA, Means.None, Cube | Tag.Frozen | Tag.Built | Tag.Buildable, drops: ["snow ball"], state: "snow"),
        One(Cactus, "Cactus", "CACTUS", 0x557F30, Means.Growth, Tag.Growing, drops: ["cactus"], state: "cactus"),
        One(Clay, "Clay", "CLAY", 0xA4A8B8, Means.None, Cube | Tag.Built | Tag.Buildable, drops: ["clay ball"], state: "clay"),
        One(SugarCane, "Sugar Cane", "SUGAR_CANE_BLOCK", 0x82B563, Means.Growth, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["sugar cane"], tint: TintChannel.Grass, state: "reeds"),
        One(Jukebox, "Jukebox", "JUKEBOX", 0x6B4A2E, Means.State, Cube | Tag.Built, state: "jukebox"),
        One(OakFence, "Oak Fence", "FENCE", 0xA2814E, Means.None, Tag.Placed | Tag.Fence, drops: ["fence"], state: "fence"),
        One(Pumpkin, "Pumpkin", "PUMPKIN", 0xC07615, Means.Facing, Cube | Tag.Buildable, state: "pumpkin"),
        One(Netherrack, "Netherrack", "NETHERRACK", 0x6F3634, Means.None, Cube | Tag.Built | Tag.Buildable, state: "netherrack"),
        One(SoulSand, "Soul Sand", "SOUL_SAND", 0x52403A, Means.None, Cube | Tag.Buildable, state: "soul_sand"),
        One(Glowstone, "Glowstone", "GLOWSTONE", 0x8F7645, Means.None, Cube | Tag.Built | Tag.Buildable | Tag.Translucent, drops: ["glowstone dust"], state: "glowstone"),
        One(NetherPortal, "Nether Portal", "PORTAL", 0x691FA5, Means.PortalAxis, Cube | Tag.LookedPast, state: "portal"),
        One(JackOLantern, "Jack o'Lantern", "JACK_O_LANTERN", 0xC98A21, Means.Facing, Cube | Tag.Built, state: "lit_pumpkin"),
        One(Cake, "Cake", "CAKE_BLOCK", 0xEEDECD, Means.Level, Tag.Placed, state: "cake"),
        One(RepeaterOff, "Repeater (off)", "DIODE_BLOCK_OFF", 0xA8A8A8, Means.Facing, Tag.Placed | Tag.LookedPast, drops: ["diode"], state: "unpowered_repeater"),
        One(Repeater, "Repeater", "DIODE_BLOCK_ON", 0xAEA8A8, Means.Facing, Tag.Placed | Tag.LookedPast, drops: ["diode"], state: "powered_repeater"),
        Kinds(StainedGlass, "STAINED_GLASS", Means.None, Tag.Full | Tag.Built | Tag.Recoloured | Tag.Dyed | Tag.Glass | Tag.Buildable | Tag.Translucent, kindBits: 15, family: ("Stained Glass", 0xFFFFFF), state: "{dye}_stained_glass", kinds:
        [
            new(0, "White Stained Glass", 0xFFFFFF),
            new(1, "Orange Stained Glass", 0xD87F33),
            new(2, "Magenta Stained Glass", 0xB24CD8),
            new(3, "Light Blue Stained Glass", 0x6699D8),
            new(4, "Yellow Stained Glass", 0xE5E533),
            new(5, "Lime Stained Glass", 0x7FCC19),
            new(6, "Pink Stained Glass", 0xF27FA5),
            new(7, "Gray Stained Glass", 0x4C4C4C),
            new(8, "Light Gray Stained Glass", 0x999999),
            new(9, "Cyan Stained Glass", 0x4C7F99),
            new(10, "Purple Stained Glass", 0x7F3FB2),
            new(11, "Blue Stained Glass", 0x334CB2),
            new(12, "Brown Stained Glass", 0x664C33),
            new(13, "Green Stained Glass", 0x667F33),
            new(14, "Red Stained Glass", 0x993333),
            new(15, "Black Stained Glass", 0x191919),
        ]),
        One(Trapdoor, "Trapdoor", "TRAP_DOOR", 0x7C6037, Means.Trapdoor, Tag.StopsSight | Tag.Placed | Tag.Built | Tag.LookedPast, drops: ["trap door"], state: "trapdoor"),
        Kinds(InfestedStone, "MONSTER_EGGS", Means.None, Cube, kindBits: 7, kinds:
        [
            new(0, "Infested Stone", 0x7E7E7E, State: "stone_monster_egg"),
            new(1, "Infested Cobblestone", 0x7A7A7A, State: "cobblestone_monster_egg"),
            new(2, "Infested Stone Bricks", 0x7A7A7A, State: "stone_brick_monster_egg"),
            new(3, "Infested Mossy Stone Bricks", 0x74796A, State: "mossy_brick_monster_egg"),
            new(4, "Infested Cracked Stone Bricks", 0x767676, State: "cracked_brick_monster_egg"),
            new(5, "Infested Chiseled Stone Bricks", 0x797979, State: "chiseled_brick_monster_egg"),
        ]),
        Kinds(StoneBricks, "SMOOTH_BRICK", Means.None, Cube | Tag.Built | Tag.Buildable, kindBits: 3, kinds:
        [
            new(0, "Stone Bricks", 0x7A7A7A, State: "stonebrick", CutFrom: "stone brick"),
            new(1, "Mossy Stone Bricks", 0x74796A, State: "mossy_stonebrick", CutFrom: "mossy stone brick"),
            new(2, "Cracked Stone Bricks", 0x767676, State: "cracked_stonebrick", CutFrom: "stone brick"),
            new(3, "Chiseled Stone Bricks", 0x797979, State: "chiseled_stonebrick", CutFrom: "stone brick"),
        ]),
        Kinds(BrownMushroomBlock, "HUGE_MUSHROOM_1", Means.CapFaces, Cube, kindBits: 15, family: ("Brown Mushroom Block", 0x8E6B53), drops: ["brown mushroom"], kinds:
        [
            new(0, "Brown Mushroom Pores", 0xCBAB79, State: "brown_mushroom_block"),
            new(10, "Brown Mushroom Stem", 0xCBAB79, State: "brown_mushroom_block"),
            new(14, "Brown Mushroom Cap", 0x8E6B53, State: "brown_mushroom_block"),
            new(15, "Brown Mushroom Stem (all sides)", 0xD0CCC2, State: "brown_mushroom_block"),
        ]),
        Kinds(RedMushroomBlock, "HUGE_MUSHROOM_2", Means.CapFaces, Cube, kindBits: 15, family: ("Red Mushroom Block", 0xB72624), drops: ["red mushroom"], kinds:
        [
            new(0, "Red Mushroom Pores", 0xCBAB79, State: "red_mushroom_block"),
            new(10, "Red Mushroom Stem", 0xCBAB79, State: "red_mushroom_block"),
            new(14, "Red Mushroom Cap", 0xB72624, State: "red_mushroom_block"),
            new(15, "Red Mushroom Stem (all sides)", 0xD0CCC2, State: "red_mushroom_block"),
        ]),
        One(IronBars, "Iron Bars", "IRON_FENCE", 0xA5A5A5, Means.None, Tag.Placed | Tag.Built, drops: ["iron fence"], state: "iron_bars"),
        One(GlassPane, "Glass Pane", "THIN_GLASS", 0xC0DCE0, Means.None, Tag.Pane | Tag.Built | Tag.Buildable, drops: ["thin glass"], state: "glass_pane"),
        One(Melon, "Melon", "MELON_BLOCK", 0x979924, Means.None, Cube | Tag.Buildable, drops: ["melon", "melon seeds"], state: "melon_block"),
        One(PumpkinStem, "Pumpkin Stem", "PUMPKIN_STEM", 0x74923D, Means.Growth, Tag.Growing | Tag.Passed, drops: ["pumpkin seeds"], state: "pumpkin_stem"),
        One(MelonStem, "Melon Stem", "MELON_STEM", 0x74923D, Means.Growth, Tag.Growing | Tag.Passed, drops: ["melon seeds"], state: "melon_stem"),
        One(Vine, "Vines", "VINE", 0x34661C, Means.Vine, Tag.Growing | Tag.Climbable | Tag.Passed | Tag.LookedPast, drops: ["vine"], tint: TintChannel.Foliage, state: "vine"),
        One(OakFenceGate, "Oak Fence Gate", "FENCE_GATE", 0xA2814E, Means.Facing, Tag.Placed | Tag.Passed | Tag.FenceGate, drops: ["fence gate"], state: "fence_gate"),
        One(BrickStairs, "Brick Stairs", "BRICK_STAIRS", 0x96604D, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "brick", drops: ["brick stairs"], state: "brick_stairs"),
        One(StoneBrickStairs, "Stone Brick Stairs", "SMOOTH_STAIRS", 0x7A7A7A, Means.Stair, Tag.StopsSight | Tag.Built | Tag.Buildable, cutFrom: "stone brick", drops: ["smooth stairs"], state: "stone_brick_stairs"),
        One(Mycelium, "Mycelium", "MYCEL", 0x6F6265, Means.None, Cube | Tag.Soil | Tag.Surfacing | Tag.Buildable, state: "mycelium"),
        One(LilyPad, "Lily Pad", "WATER_LILY", 0x2C6B1E, Means.None, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["water lily"], state: "waterlily"),
        One(NetherBricks, "Nether Bricks", "NETHER_BRICK", 0x2D171B, Means.None, Cube | Tag.Built | Tag.Buildable, cutFrom: "nether brick", state: "nether_brick"),
        One(NetherBrickFence, "Nether Brick Fence", "NETHER_FENCE", 0x2D171B, Means.None, Tag.Placed | Tag.Fence, drops: ["nether fence"], state: "nether_brick_fence"),
        One(NetherBrickStairs, "Nether Brick Stairs", "NETHER_BRICK_STAIRS", 0x2D171B, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "nether brick", drops: ["nether brick stairs"], state: "nether_brick_stairs"),
        One(NetherWart, "Nether Wart", "NETHER_WARTS", 0x6E1417, Means.Growth, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["nether stalk"], state: "nether_wart"),
        One(EnchantingTable, "Enchanting Table", "ENCHANTMENT_TABLE", 0x96413F, Means.None, Tag.Placed | Tag.Built, drops: ["enchantment table"], state: "enchanting_table"),
        One(BrewingStand, "Brewing Stand", "BREWING_STAND", 0x7C6A55, Means.State, Tag.Placed | Tag.Built | Tag.LookedPast, drops: ["brewing stand item"], state: "brewing_stand"),
        One(Cauldron, "Cauldron", "CAULDRON", 0x4A4A4A, Means.Level, Tag.Placed | Tag.Built, drops: ["cauldron item"], state: "cauldron"),
        One(EndPortal, "End Portal", "ENDER_PORTAL", 0x0C0C14, Means.None, Tag.Placed),
        One(EndPortalFrame, "End Portal Frame", "ENDER_PORTAL_FRAME", 0x567C65, Means.Facing, Tag.Placed | Tag.Built, state: "end_portal_frame"),
        One(EndStone, "End Stone", "ENDER_STONE", 0xDDDCA5, Means.None, Cube | Tag.Buildable, state: "end_stone"),
        One(DragonEgg, "Dragon Egg", "DRAGON_EGG", 0x12101A, Means.None, Tag.Placed, state: "dragon_egg"),
        One(RedstoneLampOff, "Redstone Lamp (off)", "REDSTONE_LAMP_OFF", 0x6F4823, Means.None, Cube, state: "redstone_lamp"),
        One(RedstoneLamp, "Redstone Lamp", "REDSTONE_LAMP_ON", 0xB78453, Means.None, Cube, state: "lit_redstone_lamp"),
        Kinds(DoubleWoodenSlab, "WOOD_DOUBLE_STEP", Means.State, Cube | Tag.DoubleSlab | Tag.Built | Tag.Buildable, kindBits: 7, state: "{wood}_double_slab", kinds:
        [
            new(0, "Double Oak Wood Slab", 0xA2814E, CutFrom: "oak"),
            new(1, "Double Spruce Wood Slab", 0x725430, CutFrom: "spruce"),
            new(2, "Double Birch Wood Slab", 0xC4B078, CutFrom: "birch"),
            new(3, "Double Jungle Wood Slab", 0x9A6E4D, CutFrom: "jungle"),
            new(4, "Double Acacia Wood Slab", 0xA95C33, CutFrom: "acacia"),
            new(5, "Double Dark Oak Wood Slab", 0x422B14, CutFrom: "dark oak"),
        ]),
        Kinds(WoodenSlab, "WOOD_STEP", Means.Half, Tag.StopsSight | Tag.Built | Tag.Buildable, kindBits: 7, drops: ["wood step"], state: "{wood}_slab", kinds:
        [
            new(0, "Oak Wood Slab", 0xA2814E, CutFrom: "oak"),
            new(1, "Spruce Wood Slab", 0x725430, CutFrom: "spruce"),
            new(2, "Birch Wood Slab", 0xC4B078, CutFrom: "birch"),
            new(3, "Jungle Wood Slab", 0x9A6E4D, CutFrom: "jungle"),
            new(4, "Acacia Wood Slab", 0xA95C33, CutFrom: "acacia"),
            new(5, "Dark Oak Wood Slab", 0x422B14, CutFrom: "dark oak"),
        ]),
        One(Cocoa, "Cocoa", "COCOA", 0x9C5B22, Means.Facing, Tag.Growing | Tag.Passed, drops: ["ink sack"], state: "cocoa"),
        One(SandstoneStairs, "Sandstone Stairs", "SANDSTONE_STAIRS", 0xD9CFA1, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "sandstone", drops: ["sandstone stairs"], state: "sandstone_stairs"),
        One(EmeraldOre, "Emerald Ore", "EMERALD_ORE", 0x17C25A, Means.None, Cube | Tag.Ore, drops: ["emerald"], state: "emerald_ore"),
        One(EnderChest, "Ender Chest", "ENDER_CHEST", 0x23383A, Means.Front, Tag.Placed),
        One(TripwireHook, "Tripwire Hook", "TRIPWIRE_HOOK", 0x8A7754, Means.Facing, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["tripwire hook"], state: "tripwire_hook"),
        One(Tripwire, "Tripwire", "TRIPWIRE", 0x7A7A7A, Means.State, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["string"], state: "tripwire"),
        One(EmeraldBlock, "Emerald Block", "EMERALD_BLOCK", 0x51D975, Means.None, Cube | Tag.Built | Tag.Buildable, state: "emerald_block"),
        One(SpruceStairs, "Spruce Stairs", "SPRUCE_WOOD_STAIRS", 0x725430, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "spruce", drops: ["spruce wood stairs"], state: "spruce_stairs"),
        One(BirchStairs, "Birch Stairs", "BIRCH_WOOD_STAIRS", 0xC4B078, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "birch", drops: ["birch wood stairs"], state: "birch_stairs"),
        One(JungleStairs, "Jungle Stairs", "JUNGLE_WOOD_STAIRS", 0x9A6E4D, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "jungle", drops: ["jungle wood stairs"], state: "jungle_stairs"),
        One(CommandBlock, "Command Block", "COMMAND", 0xB0865B, Means.State, Cube | Tag.Placed, state: "command_block"),
        One(Beacon, "Beacon", "BEACON", 0x79E0DA, Means.None, Cube | Tag.Placed | Tag.Built | Tag.Translucent, state: "beacon"),
        Kinds(CobblestoneWall, "COBBLE_WALL", Means.None, Tag.Placed, kindBits: 1, drops: ["cobble wall"], kinds:
        [
            new(0, "Cobblestone Wall", 0x7A7A7A, State: "cobblestone_wall"),
            new(1, "Mossy Cobblestone Wall", 0x6E7B62, State: "mossy_cobblestone_wall"),
        ]),
        One(FlowerPot, "Flower Pot", "FLOWER_POT", 0x7A4A3A, Means.None, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["flower pot item"], state: "flower_pot"),
        One(Carrots, "Carrots", "CARROT", 0x4E8A2C, Means.Growth, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["carrot item"], state: "carrots"),
        One(Potatoes, "Potatoes", "POTATO", 0x57922F, Means.Growth, Tag.Growing | Tag.Passed | Tag.LookedPast, drops: ["potato item"], state: "potatoes"),
        One(WoodenButton, "Wooden Button", "WOOD_BUTTON", 0xA2814E, Means.Mount, Tag.Placed | Tag.Passed | Tag.Button | Tag.LookedPast, drops: ["wood button"], state: "wooden_button"),
        One(MobHead, "Mob Head", "SKULL", 0x8A8A8A, Means.Front, Tag.Placed, drops: ["skull item"]),
        Kinds(Anvil, "ANVIL", Means.Facing, Tag.Placed | Tag.Built, kindBits: 12, family: ("Anvil", 0x4A4A4A), drops: ["anvil"], kinds:
        [
            new(0, "Anvil", 0x4C4C4C, State: "anvil"),
            new(4, "Chipped Anvil", 0x494949, State: "anvil"),
            new(8, "Damaged Anvil", 0x464646, State: "anvil"),
        ]),
        One(TrappedChest, "Trapped Chest", "TRAPPED_CHEST", 0xA2763C, Means.Front, Tag.Placed | Tag.Built, drops: ["trapped chest"]),
        One(GoldPressurePlate, "Weighted Pressure Plate (Light)", "GOLD_PLATE", 0xF9EC4E, Means.Power, Tag.Placed | Tag.Passed | Tag.Plate | Tag.LookedPast, drops: ["gold plate"], state: "light_weighted_pressure_plate"),
        One(IronPressurePlate, "Weighted Pressure Plate (Heavy)", "IRON_PLATE", 0xDBDBDB, Means.Power, Tag.Placed | Tag.Passed | Tag.Plate | Tag.LookedPast, drops: ["iron plate"], state: "heavy_weighted_pressure_plate"),
        One(ComparatorOff, "Comparator (off)", "REDSTONE_COMPARATOR_OFF", 0xA8A8A8, Means.Facing, Tag.Placed | Tag.LookedPast, drops: ["redstone comparator"], state: "unpowered_comparator"),
        One(Comparator, "Comparator", "REDSTONE_COMPARATOR_ON", 0xB4A8A8, Means.Facing, Tag.Placed | Tag.LookedPast, drops: ["redstone comparator"], state: "powered_comparator"),
        One(DaylightSensor, "Daylight Sensor", "DAYLIGHT_DETECTOR", 0x8A7A5C, Means.Power, Tag.Placed, drops: ["daylight detector"], state: "daylight_detector"),
        One(RedstoneBlock, "Redstone Block", "REDSTONE_BLOCK", 0xA81E12, Means.None, Cube | Tag.Built | Tag.Buildable, state: "redstone_block"),
        One(NetherQuartzOre, "Nether Quartz Ore", "QUARTZ_ORE", 0xA5665E, Means.None, Cube | Tag.Ore, drops: ["quartz"], state: "quartz_ore"),
        One(Hopper, "Hopper", "HOPPER", 0x4A4A4A, Means.Front, Tag.Placed, drops: ["hopper"], state: "hopper"),
        Kinds(QuartzBlock, "QUARTZ_BLOCK", Means.PillarAxis, Cube | Tag.Built | Tag.Buildable, kindBits: 7, kinds:
        [
            new(0, "Quartz Block", 0xECE9E2, State: "quartz_block", CutFrom: "quartz"),
            new(1, "Chiseled Quartz Block", 0xE9E5DC, State: "chiseled_quartz_block", CutFrom: "quartz"),
            new(2, "Quartz Pillar", 0xECE9E1, State: "quartz_column", CutFrom: "quartz"),
        ]),
        One(QuartzStairs, "Quartz Stairs", "QUARTZ_STAIRS", 0xECE9E2, Means.Stair, Tag.StopsSight, cutFrom: "quartz", drops: ["quartz stairs"], state: "quartz_stairs"),
        One(ActivatorRail, "Activator Rail", "ACTIVATOR_RAIL", 0x8A6C50, Means.PoweredRail, Tag.Placed | Tag.Passed | Tag.LookedPast, drops: ["activator rail"], state: "activator_rail"),
        One(Dropper, "Dropper", "DROPPER", 0x6F6F6F, Means.Front, Cube | Tag.Placed | Tag.Built, state: "dropper"),
        Kinds(StainedClay, "STAINED_CLAY", Means.None, Cube | Tag.Built | Tag.Recoloured | Tag.Dyed | Tag.Buildable, kindBits: 15, family: ("Stained Clay", 0xD1B2A1), state: "{dye}_stained_hardened_clay", kinds:
        [
            new(0, "White Stained Clay", 0xD1B2A1),
            new(1, "Orange Stained Clay", 0xA05325),
            new(2, "Magenta Stained Clay", 0x95576C),
            new(3, "Light Blue Stained Clay", 0x706C8A),
            new(4, "Yellow Stained Clay", 0xBA8523),
            new(5, "Lime Stained Clay", 0x677535),
            new(6, "Pink Stained Clay", 0xA24E4E),
            new(7, "Gray Stained Clay", 0x392823),
            new(8, "Light Gray Stained Clay", 0x876B62),
            new(9, "Cyan Stained Clay", 0x575B5B),
            new(10, "Purple Stained Clay", 0x764656),
            new(11, "Blue Stained Clay", 0x4A3A5B),
            new(12, "Brown Stained Clay", 0x4D3324),
            new(13, "Green Stained Clay", 0x4C532A),
            new(14, "Red Stained Clay", 0x8E3C2E),
            new(15, "Black Stained Clay", 0x251710),
        ]),
        Kinds(StainedGlassPane, "STAINED_GLASS_PANE", Means.None, Tag.Pane | Tag.Built | Tag.Recoloured | Tag.Dyed | Tag.Buildable, kindBits: 15, family: ("Stained Glass Pane", 0xFFFFFF), drops: ["stained glass pane"], state: "{dye}_stained_glass_pane", kinds:
        [
            new(0, "White Stained Glass Pane", 0xFFFFFF),
            new(1, "Orange Stained Glass Pane", 0xD87F33),
            new(2, "Magenta Stained Glass Pane", 0xB24CD8),
            new(3, "Light Blue Stained Glass Pane", 0x6699D8),
            new(4, "Yellow Stained Glass Pane", 0xE5E533),
            new(5, "Lime Stained Glass Pane", 0x7FCC19),
            new(6, "Pink Stained Glass Pane", 0xF27FA5),
            new(7, "Gray Stained Glass Pane", 0x4C4C4C),
            new(8, "Light Gray Stained Glass Pane", 0x999999),
            new(9, "Cyan Stained Glass Pane", 0x4C7F99),
            new(10, "Purple Stained Glass Pane", 0x7F3FB2),
            new(11, "Blue Stained Glass Pane", 0x334CB2),
            new(12, "Brown Stained Glass Pane", 0x664C33),
            new(13, "Green Stained Glass Pane", 0x667F33),
            new(14, "Red Stained Glass Pane", 0x993333),
            new(15, "Black Stained Glass Pane", 0x191919),
        ]),
        Kinds(Leaves2, "LEAVES_2", Means.State, Cube | Tag.Leaves | Tag.Buildable | Tag.Translucent, kindBits: 3, drops: ["sapling"], kinds:
        [
            new(0, "Acacia Leaves", 0x3F7C22, State: "acacia_leaves", Tint: TintChannel.Foliage),
            new(1, "Dark Oak Leaves", 0x3F7C22, State: "dark_oak_leaves", Tint: TintChannel.Foliage),
        ]),
        Kinds(Log2, "LOG_2", Means.Axis, Cube | Tag.Log | Tag.Buildable, kindBits: 3, kinds:
        [
            new(0, "Acacia Log", 0x9A5B40, State: "acacia_log", CutFrom: "acacia"),
            new(1, "Dark Oak Log", 0x4E3E29, State: "dark_oak_log", CutFrom: "dark oak"),
        ]),
        One(AcaciaStairs, "Acacia Stairs", "ACACIA_STAIRS", 0xA95C33, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "acacia", drops: ["acacia stairs"], state: "acacia_stairs"),
        One(DarkOakStairs, "Dark Oak Stairs", "DARK_OAK_STAIRS", 0x422B14, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "dark oak", drops: ["dark oak stairs"], state: "dark_oak_stairs"),
        One(SlimeBlock, "Slime Block", "SLIME_BLOCK", 0x78C05A, Means.None, Cube | Tag.Built | Tag.Buildable, state: "slime"),
        One(Barrier, "Barrier", "BARRIER", 0xD42A2A, Means.None, Cube),
        One(IronTrapdoor, "Iron Trapdoor", "IRON_TRAPDOOR", 0xC4C4C4, Means.Trapdoor, Tag.StopsSight | Tag.Placed | Tag.LookedPast, drops: ["iron trapdoor"], state: "iron_trapdoor"),
        Kinds(Prismarine, "PRISMARINE", Means.None, Cube | Tag.Built | Tag.Buildable, kindBits: 3, kinds:
        [
            new(0, "Prismarine", 0x63AB9E, State: "prismarine"),
            new(1, "Prismarine Bricks", 0x63A08F, State: "prismarine_bricks"),
            new(2, "Dark Prismarine", 0x345A4F, State: "dark_prismarine"),
        ]),
        One(SeaLantern, "Sea Lantern", "SEA_LANTERN", 0xACC7BE, Means.None, Cube | Tag.Built | Tag.Buildable | Tag.Translucent, state: "sea_lantern"),
        One(HayBale, "Hay Bale", "HAY_BLOCK", 0xA68D1A, Means.Axis, Cube | Tag.Built | Tag.Buildable, state: "hay_block"),
        Kinds(Carpet, "CARPET", Means.None, Tag.Placed | Tag.Passed | Tag.Built | Tag.Recoloured | Tag.Dyed | Tag.Buildable | Tag.LookedPast, kindBits: 15, family: ("Carpet", 0xDDDDDD), drops: ["carpet"], state: "{dye}_carpet", kinds:
        [
            new(0, "White Carpet", 0xDDDDDD),
            new(1, "Orange Carpet", 0xDB7D3E),
            new(2, "Magenta Carpet", 0xB350BC),
            new(3, "Light Blue Carpet", 0x6A8AC9),
            new(4, "Yellow Carpet", 0xB1A627),
            new(5, "Lime Carpet", 0x41AE38),
            new(6, "Pink Carpet", 0xD08499),
            new(7, "Gray Carpet", 0x404040),
            new(8, "Light Gray Carpet", 0x9AA1A1),
            new(9, "Cyan Carpet", 0x2E6E89),
            new(10, "Purple Carpet", 0x7E3DB5),
            new(11, "Blue Carpet", 0x2E388D),
            new(12, "Brown Carpet", 0x4F321F),
            new(13, "Green Carpet", 0x35461B),
            new(14, "Red Carpet", 0x963430),
            new(15, "Black Carpet", 0x191616),
        ]),
        One(HardenedClay, "Hardened Clay", "HARD_CLAY", 0x975D43, Means.None, Cube | Tag.Built | Tag.Buildable, state: "hardened_clay"),
        One(CoalBlock, "Coal Block", "COAL_BLOCK", 0x191919, Means.None, Cube | Tag.Built | Tag.Buildable, state: "coal_block"),
        One(PackedIce, "Packed Ice", "PACKED_ICE", 0xA5C2F5, Means.None, Cube | Tag.Frozen | Tag.Buildable, state: "packed_ice"),
        Kinds(DoublePlant, "DOUBLE_PLANT", Means.State, Tag.Growing | Tag.Passed | Tag.LookedPast, kindBits: 7, family: ("Double Plant", 0x6EA83E), drops: ["double plant"], tint: TintChannel.Grass, kinds:
        [
            new(0, "Sunflower", 0xDCC423, State: "sunflower"),
            new(1, "Lilac", 0xBFA9C6, State: "syringa"),
            new(2, "Double Tall Grass", 0x6EA83E, State: "double_grass"),
            new(3, "Large Fern", 0x5E9B36, State: "double_fern"),
            new(4, "Rose Bush", 0xA83A30, State: "double_rose"),
            new(5, "Peony", 0xD0B5CE, State: "paeonia"),
        ]),
        One(StandingBanner, "Banner", "STANDING_BANNER", 0xA2814E, Means.Rotation, Tag.Placed | Tag.Passed | Tag.Recoloured | Tag.LookedPast, drops: ["banner"]),
        One(WallBanner, "Wall Banner", "WALL_BANNER", 0xA2814E, Means.Front, Tag.Placed | Tag.Passed | Tag.Recoloured | Tag.LookedPast, drops: ["banner"]),
        One(DaylightSensorInverted, "Daylight Sensor (inverted)", "DAYLIGHT_DETECTOR_INVERTED", 0x7A6C50, Means.Power, Tag.Placed, drops: ["daylight detector"], state: "daylight_detector_inverted"),
        Kinds(RedSandstone, "RED_SANDSTONE", Means.None, Cube | Tag.Built | Tag.Buildable, kindBits: 3, kinds:
        [
            new(0, "Red Sandstone", 0xA5541D, State: "red_sandstone", CutFrom: "red sandstone"),
            new(1, "Chiseled Red Sandstone", 0xA2521B, State: "chiseled_red_sandstone", CutFrom: "red sandstone"),
            new(2, "Smooth Red Sandstone", 0xA8551E, State: "smooth_red_sandstone", CutFrom: "red sandstone"),
        ]),
        One(RedSandstoneStairs, "Red Sandstone Stairs", "RED_SANDSTONE_STAIRS", 0xA5541D, Means.Stair, Tag.StopsSight | Tag.Built, cutFrom: "red sandstone", drops: ["red sandstone stairs"], state: "red_sandstone_stairs"),
        One(DoubleRedSandstoneSlab, "Double Red Sandstone Slab", "DOUBLE_STONE_SLAB2", 0xA5541D, Means.State, Cube | Tag.DoubleSlab | Tag.Built, cutFrom: "red sandstone", kindBits: 7, state: "red_sandstone_double_slab"),
        One(RedSandstoneSlab, "Red Sandstone Slab", "STONE_SLAB2", 0xA5541D, Means.Half, Tag.StopsSight | Tag.Built, cutFrom: "red sandstone", drops: ["stone slab2"], kindBits: 7, state: "red_sandstone_slab"),
        One(SpruceFenceGate, "Spruce Fence Gate", "SPRUCE_FENCE_GATE", 0x725430, Means.Facing, Tag.Placed | Tag.Passed | Tag.FenceGate, drops: ["spruce fence gate"], state: "spruce_fence_gate"),
        One(BirchFenceGate, "Birch Fence Gate", "BIRCH_FENCE_GATE", 0xC4B078, Means.Facing, Tag.Placed | Tag.Passed | Tag.FenceGate, drops: ["birch fence gate"], state: "birch_fence_gate"),
        One(JungleFenceGate, "Jungle Fence Gate", "JUNGLE_FENCE_GATE", 0x9A6E4D, Means.Facing, Tag.Placed | Tag.Passed | Tag.FenceGate, drops: ["jungle fence gate"], state: "jungle_fence_gate"),
        One(DarkOakFenceGate, "Dark Oak Fence Gate", "DARK_OAK_FENCE_GATE", 0x422B14, Means.Facing, Tag.Placed | Tag.Passed | Tag.FenceGate, drops: ["dark oak fence gate"], state: "dark_oak_fence_gate"),
        One(AcaciaFenceGate, "Acacia Fence Gate", "ACACIA_FENCE_GATE", 0xA95C33, Means.Facing, Tag.Placed | Tag.Passed | Tag.FenceGate, drops: ["acacia fence gate"], state: "acacia_fence_gate"),
        One(SpruceFence, "Spruce Fence", "SPRUCE_FENCE", 0x725430, Means.None, Tag.Placed | Tag.Built | Tag.Fence, drops: ["spruce fence"], state: "spruce_fence"),
        One(BirchFence, "Birch Fence", "BIRCH_FENCE", 0xC4B078, Means.None, Tag.Placed | Tag.Built | Tag.Fence, drops: ["birch fence"], state: "birch_fence"),
        One(JungleFence, "Jungle Fence", "JUNGLE_FENCE", 0x9A6E4D, Means.None, Tag.Placed | Tag.Built | Tag.Fence, drops: ["jungle fence"], state: "jungle_fence"),
        One(DarkOakFence, "Dark Oak Fence", "DARK_OAK_FENCE", 0x422B14, Means.None, Tag.Placed | Tag.Built | Tag.Fence, drops: ["dark oak fence"], state: "dark_oak_fence"),
        One(AcaciaFence, "Acacia Fence", "ACACIA_FENCE", 0xA95C33, Means.None, Tag.Placed | Tag.Built | Tag.Fence, drops: ["acacia fence"], state: "acacia_fence"),
        One(SpruceDoor, "Spruce Door", "SPRUCE_DOOR", 0x5E4429, Means.Door, Tag.StopsSight | Tag.Placed | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["spruce door item"], state: "spruce_door"),
        One(BirchDoor, "Birch Door", "BIRCH_DOOR", 0xC6BD8D, Means.Door, Tag.StopsSight | Tag.Placed | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["birch door item"], state: "birch_door"),
        One(JungleDoor, "Jungle Door", "JUNGLE_DOOR", 0x9C7355, Means.Door, Tag.StopsSight | Tag.Placed | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["jungle door item"], state: "jungle_door"),
        One(AcaciaDoor, "Acacia Door", "ACACIA_DOOR", 0xA05730, Means.Door, Tag.StopsSight | Tag.Placed | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["acacia door item"], state: "acacia_door"),
        One(DarkOakDoor, "Dark Oak Door", "DARK_OAK_DOOR", 0x3E2812, Means.Door, Tag.StopsSight | Tag.Placed | Tag.Passed | Tag.Built | Tag.LookedPast, drops: ["dark oak door item"], state: "dark_oak_door"),
    ];

    private sealed record Row(Block Fallback, int KindBits, IReadOnlyList<Block> Kinds);

    private sealed record Kind(int Data, string Name, uint Rgb, string? CutFrom = null, Tag Tags = Tag.None,
        TintChannel Tint = TintChannel.None, string? State = null);

    private static Row One(int id, string name, string material, uint rgb, Means meaning, Tag tags, string? cutFrom = null,
        int kindBits = 0, string[]? drops = null, TintChannel tint = TintChannel.None, string? state = null) =>
        Kinds(id, material, meaning, tags, kindBits, [new Kind(0, name, rgb, cutFrom)], drops: drops, tint: tint,
            state: state);

    private static Row Kinds(int id, string material, Means meaning, Tag tags, int kindBits, Kind[] kinds,
        (string Name, uint Rgb)? family = null, string[]? drops = null, TintChannel tint = TintChannel.None,
        string? state = null)
    {
        Block Entry(Kind kind, TintChannel channel) => new(id, kind.Data, kind.Name, material, kind.Rgb,
            tags | Stated(meaning) | kind.Tags, meaning, kind.CutFrom, channel, drops ?? [],
            Stated(kind.State ?? state, kind.Data));

        TintChannel ChannelOf(Kind kind) => kind.Tint == TintChannel.None ? tint : kind.Tint;
        var first = kinds[0] with { CutFrom = kindBits == 0 ? kinds[0].CutFrom : null };
        var fallback = family is { } named ? first with { Name = named.Name, Rgb = named.Rgb } : first;
        return new Row(Entry(fallback, ChannelOf(first)), kindBits, [.. kinds.Select(kind => Entry(kind, ChannelOf(kind)))]);
    }

    private static string? Stated(string? pattern, int data) => pattern?
        .Replace("{dye}", WoolColors.All[data & 15])
        .Replace("{wood}", Woods[data % Woods.Length]);

    private static Tag Stated(Means meaning) => meaning switch
    {
        Means.Stair => Tag.Stair,
        Means.Half => Tag.Slab,
        Means.Door => Tag.Door,
        Means.Trapdoor => Tag.Trapdoor,
        Means.Rail or Means.PoweredRail => Tag.Rail,
        _ => Tag.None,
    };
}
