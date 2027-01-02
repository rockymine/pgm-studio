using System.Globalization;

namespace PgmStudio.Minecraft.Palette;

/// <summary>The items of Minecraft 1.8 by the names the game gives them, as the <c>minecraft-data</c> package lists them.</summary>
public static class GameItems
{
    /// <summary>The name without its <c>minecraft:</c> prefix.</summary>
    public static string Bare(string name) => name.StartsWith("minecraft:", StringComparison.Ordinal) ? name["minecraft:".Length..] : name;

    /// <summary>Whether the game has an item of this name, with or without the prefix.</summary>
    public static bool Has(string name) => IsBlock(name) || Others.Contains(Bare(name));

    /// <summary>Whether the item of this name is a block.</summary>
    public static bool IsBlock(string name) => BlockItems.ContainsKey(Bare(name));

    /// <summary>The block id of an item that is a block, or null.</summary>
    public static int? BlockId(string name) => BlockItems.TryGetValue(Bare(name), out var id) ? id : null;

    /// <summary>The block ids of every item that is a block.</summary>
    public static IEnumerable<int> BlockIds => BlockItems.Values;

    private static readonly Dictionary<string, int> BlockItems = Read("""
        stone:1 grass:2 dirt:3 cobblestone:4 planks:5 sapling:6 bedrock:7 sand:12 gravel:13 gold_ore:14 iron_ore:15
        coal_ore:16 log:17 leaves:18 sponge:19 glass:20 lapis_ore:21 lapis_block:22 dispenser:23 sandstone:24
        noteblock:25 golden_rail:27 detector_rail:28 sticky_piston:29 web:30 tallgrass:31 deadbush:32 piston:33
        wool:35 yellow_flower:37 red_flower:38 brown_mushroom:39 red_mushroom:40 gold_block:41 iron_block:42
        stone_slab:44 brick_block:45 tnt:46 bookshelf:47 mossy_cobblestone:48 obsidian:49 torch:50 mob_spawner:52
        oak_stairs:53 chest:54 diamond_ore:56 diamond_block:57 crafting_table:58 farmland:60 furnace:61 ladder:65
        rail:66 stone_stairs:67 lever:69 stone_pressure_plate:70 wooden_pressure_plate:72 redstone_ore:73
        redstone_torch:76 stone_button:77 snow_layer:78 ice:79 snow:80 cactus:81 clay:82 jukebox:84 fence:85
        pumpkin:86 netherrack:87 soul_sand:88 glowstone:89 lit_pumpkin:91 stained_glass:95 trapdoor:96
        monster_egg:97 stonebrick:98 brown_mushroom_block:99 red_mushroom_block:100 iron_bars:101 glass_pane:102
        melon_block:103 vine:106 fence_gate:107 brick_stairs:108 stone_brick_stairs:109 mycelium:110 waterlily:111
        nether_brick:112 nether_brick_fence:113 nether_brick_stairs:114 enchanting_table:116 end_portal_frame:120
        end_stone:121 dragon_egg:122 redstone_lamp:123 wooden_slab:126 sandstone_stairs:128 emerald_ore:129
        ender_chest:130 tripwire_hook:131 emerald_block:133 spruce_stairs:134 birch_stairs:135 jungle_stairs:136
        command_block:137 beacon:138 cobblestone_wall:139 wooden_button:143 anvil:145 trapped_chest:146
        light_weighted_pressure_plate:147 heavy_weighted_pressure_plate:148 daylight_detector:151 redstone_block:152
        quartz_ore:153 hopper:154 quartz_block:155 quartz_stairs:156 activator_rail:157 dropper:158
        stained_hardened_clay:159 stained_glass_pane:160 leaves2:161 log2:162 acacia_stairs:163 dark_oak_stairs:164
        slime:165 barrier:166 iron_trapdoor:167 prismarine:168 sea_lantern:169 hay_block:170 carpet:171
        hardened_clay:172 coal_block:173 packed_ice:174 double_plant:175 red_sandstone:179 red_sandstone_stairs:180
        stone_slab2:182 spruce_fence_gate:183 birch_fence_gate:184 jungle_fence_gate:185 dark_oak_fence_gate:186
        acacia_fence_gate:187 spruce_fence:188 birch_fence:189 jungle_fence:190 dark_oak_fence:191 acacia_fence:192
        """).Select(pair => pair.Split(':')).ToDictionary(pair => pair[0], pair => int.Parse(pair[1], CultureInfo.InvariantCulture));

    private static readonly HashSet<string> Others = Read("""
        iron_shovel iron_pickaxe iron_axe flint_and_steel apple bow arrow coal diamond iron_ingot gold_ingot
        iron_sword wooden_sword wooden_shovel wooden_pickaxe wooden_axe stone_sword stone_shovel stone_pickaxe
        stone_axe diamond_sword diamond_shovel diamond_pickaxe diamond_axe stick bowl mushroom_stew golden_sword
        golden_shovel golden_pickaxe golden_axe string feather gunpowder wooden_hoe stone_hoe iron_hoe diamond_hoe
        golden_hoe wheat_seeds wheat bread leather_helmet leather_chestplate leather_leggings leather_boots
        chainmail_helmet chainmail_chestplate chainmail_leggings chainmail_boots iron_helmet iron_chestplate
        iron_leggings iron_boots diamond_helmet diamond_chestplate diamond_leggings diamond_boots golden_helmet
        golden_chestplate golden_leggings golden_boots flint porkchop cooked_porkchop painting golden_apple sign
        wooden_door bucket water_bucket lava_bucket minecart saddle iron_door redstone snowball boat leather
        milk_bucket brick clay_ball reeds paper book slime_ball chest_minecart furnace_minecart egg compass
        fishing_rod clock glowstone_dust fish cooked_fish dye bone sugar cake bed repeater cookie filled_map shears
        melon pumpkin_seeds melon_seeds beef cooked_beef chicken cooked_chicken rotten_flesh ender_pearl blaze_rod
        ghast_tear gold_nugget nether_wart potion glass_bottle spider_eye fermented_spider_eye blaze_powder
        magma_cream brewing_stand cauldron ender_eye speckled_melon spawn_egg experience_bottle fire_charge
        writable_book written_book emerald item_frame flower_pot carrot potato baked_potato poisonous_potato map
        golden_carrot skull carrot_on_a_stick nether_star pumpkin_pie fireworks firework_charge enchanted_book
        comparator netherbrick quartz tnt_minecart hopper_minecart prismarine_shard prismarine_crystals rabbit
        cooked_rabbit rabbit_stew rabbit_foot rabbit_hide armor_stand iron_horse_armor golden_horse_armor
        diamond_horse_armor lead name_tag command_block_minecart mutton cooked_mutton banner spruce_door birch_door
        jungle_door acacia_door dark_oak_door record_13 record_cat record_blocks record_chirp record_far record_mall
        record_mellohi record_stal record_strad record_ward record_11 record_wait
        """);

    private static HashSet<string> Read(string names) => [.. names.Split((char[])[' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];
}
