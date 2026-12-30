using System.Globalization;

namespace PgmStudio.Minecraft.Palette;

/// <summary>The enchantments of the game and their 1.8 numbers.</summary>
public static class Enchantments
{
    /// <summary>Every name an enchantment is read by.</summary>
    public static IReadOnlyCollection<string> Names => Ids.Keys;

    /// <summary>The number of an enchantment stated by its PGM name, Bukkit name or number, or null for another name.</summary>
    public static int? IdOf(string name)
    {
        var key = name.Trim().Replace('-', '_').Replace(' ', '_').ToLowerInvariant();
        if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return number;
        return Ids.TryGetValue(key, out var id) ? id : null;
    }

    private static readonly Dictionary<string, int> Ids = new()
    {
        ["protection"] = 0, ["protection_environmental"] = 0,
        ["fire_protection"] = 1, ["protection_fire"] = 1,
        ["feather_falling"] = 2, ["protection_fall"] = 2,
        ["blast_protection"] = 3, ["protection_explosions"] = 3,
        ["projectile_protection"] = 4, ["protection_projectile"] = 4,
        ["respiration"] = 5, ["oxygen"] = 5,
        ["aqua_affinity"] = 6, ["water_worker"] = 6,
        ["thorns"] = 7,
        ["depth_strider"] = 8,
        ["sharpness"] = 16, ["damage_all"] = 16,
        ["smite"] = 17, ["damage_undead"] = 17,
        ["bane_of_arthropods"] = 18, ["damage_arthropods"] = 18,
        ["knockback"] = 19,
        ["fire_aspect"] = 20,
        ["looting"] = 21, ["loot_bonus_mobs"] = 21,
        ["efficiency"] = 32, ["dig_speed"] = 32,
        ["silk_touch"] = 33,
        ["unbreaking"] = 34, ["durability"] = 34,
        ["fortune"] = 35, ["loot_bonus_blocks"] = 35,
        ["power"] = 48, ["arrow_damage"] = 48,
        ["punch"] = 49, ["arrow_knockback"] = 49,
        ["flame"] = 50, ["arrow_fire"] = 50,
        ["infinity"] = 51, ["arrow_infinite"] = 51,
        ["luck_of_the_sea"] = 61, ["luck"] = 61,
        ["lure"] = 62,
    };
}
