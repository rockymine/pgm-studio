namespace PgmStudio.Minecraft.Palette;

/// <summary>The potion effects of the game, by their 1.8 names.</summary>
public static class PotionEffects
{
    /// <summary>Every effect by the name the game shows.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        "speed", "slowness", "haste", "mining fatigue", "strength", "instant health", "instant damage",
        "jump boost", "nausea", "regeneration", "resistance", "fire resistance", "water breathing",
        "invisibility", "blindness", "night vision", "hunger", "weakness", "poison", "wither", "health boost",
        "absorption", "saturation",
    ];

    /// <summary>Whether <paramref name="name"/> is an effect by its own or its Bukkit name.</summary>
    public static bool Is(string name)
    {
        var key = name.Trim().Replace('_', ' ').ToLowerInvariant();
        return All.Contains(key) || Bukkit.Contains(key);
    }

    private static readonly HashSet<string> Bukkit =
    [
        "slow", "fast digging", "slow digging", "increase damage", "heal", "harm", "jump", "confusion",
        "damage resistance",
    ];
}
