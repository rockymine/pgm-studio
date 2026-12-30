namespace PgmStudio.Minecraft.Palette;

/// <summary>What a stack may hold beside a block: the items of the game, by their 1.8 Bukkit names.</summary>
public static class Items
{
    /// <summary>Whether PGM reads <paramref name="material"/> as an item or a block, with or without its data.</summary>
    public static bool Is(string? material) =>
        material is not null && (Names.Contains(Key(material.Split(':', 2)[0])) || Blocks.FromMaterial(material) is not null);

    private static string Key(string name) => name.Trim().Replace(' ', '_').ToLowerInvariant();

    private static readonly HashSet<string> Names = [.. """
        iron_spade iron_pickaxe iron_axe flint_and_steel apple bow arrow coal diamond iron_ingot gold_ingot iron_sword
        wood_sword wood_spade wood_pickaxe wood_axe stone_sword stone_spade stone_pickaxe stone_axe diamond_sword
        diamond_spade diamond_pickaxe diamond_axe stick bowl mushroom_soup gold_sword gold_spade gold_pickaxe gold_axe
        string feather sulphur wood_hoe stone_hoe iron_hoe diamond_hoe gold_hoe seeds wheat bread leather_helmet
        leather_chestplate leather_leggings leather_boots chainmail_helmet chainmail_chestplate chainmail_leggings
        chainmail_boots iron_helmet iron_chestplate iron_leggings iron_boots diamond_helmet diamond_chestplate
        diamond_leggings diamond_boots gold_helmet gold_chestplate gold_leggings gold_boots flint pork grilled_pork
        painting golden_apple sign wood_door bucket water_bucket lava_bucket minecart saddle iron_door redstone
        snow_ball boat leather milk_bucket clay_brick clay_ball sugar_cane paper book slime_ball storage_minecart
        powered_minecart egg compass fishing_rod watch glowstone_dust raw_fish cooked_fish ink_sack bone sugar cake
        bed diode cookie map shears melon pumpkin_seeds melon_seeds raw_beef cooked_beef raw_chicken cooked_chicken
        rotten_flesh ender_pearl blaze_rod ghast_tear gold_nugget nether_stalk potion glass_bottle spider_eye
        fermented_spider_eye blaze_powder magma_cream brewing_stand_item cauldron_item eye_of_ender speckled_melon
        monster_egg exp_bottle fireball book_and_quill written_book emerald item_frame flower_pot_item carrot_item
        potato_item baked_potato poisonous_potato empty_map golden_carrot skull_item carrot_stick nether_star
        pumpkin_pie firework firework_charge enchanted_book redstone_comparator nether_brick_item quartz
        explosive_minecart hopper_minecart prismarine_shard prismarine_crystals rabbit cooked_rabbit rabbit_stew
        rabbit_foot rabbit_hide armor_stand iron_barding gold_barding diamond_barding leash name_tag command_minecart
        mutton cooked_mutton banner spruce_door_item birch_door_item jungle_door_item acacia_door_item
        dark_oak_door_item gold_record green_record record_3 record_4 record_5 record_6 record_7 record_8 record_9
        record_10 record_11 record_12
        """.Split((char[])[' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];
}
