
namespace PgmStudio.Pgm;

/// <summary>The weakest pickaxe that drops a goal material as an item in vanilla Minecraft; an unlisted material is unknown.</summary>
public static class MiningTiers
{
    /// <summary>Pickaxe tiers, weakest first — index doubles as rank, so comparing two tiers is comparing
    /// their position here.</summary>
    public static readonly string[] Order = ["wood", "stone", "iron", "diamond"];

    private static readonly Dictionary<string, string> RequiredTier = new(StringComparer.OrdinalIgnoreCase)
    {
        ["obsidian"] = "diamond",
        ["gold block"] = "iron",
        ["gold ore"] = "iron",
        ["emerald block"] = "iron",
        ["emerald ore"] = "iron",
        ["diamond block"] = "iron",
        ["diamond ore"] = "iron",
        ["redstone block"] = "wood",
        ["redstone ore"] = "wood",
        ["iron block"] = "stone",
        ["iron ore"] = "stone",
        ["end stone"] = "wood",
        ["ender stone"] = "wood",
    };

    /// <summary>Where a tier sits in <see cref="Order"/>, or -1 for a word this table does not know.</summary>
    public static int Rank(string tier) => Array.IndexOf(Order, Normalize(tier));

    /// <summary>The stronger of two tiers.</summary>
    public static string Higher(string a, string b) => Rank(a) >= Rank(b) ? a : b;

    /// <summary>The hardest tier any pattern of a material match needs, or null where the table names none.</summary>
    public static string? Required(string materials)
    {
        string? hardest = null;
        foreach (var pattern in materials.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = Normalize(pattern.Split(':')[0]);
            if (!RequiredTier.TryGetValue(name, out var tier)) continue;
            hardest = hardest is null ? tier : Higher(hardest, tier);
        }
        return hardest;
    }

    /// <summary>The tier a pickaxe item material (e.g. <c>"diamond pickaxe"</c>) grants, by its leading word —
    /// null for an item that is not a pickaxe at all.</summary>
    public static string? TierOfPickaxe(string itemMaterial)
    {
        var words = Normalize(itemMaterial).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 2 || words[1] != "pickaxe") return null;
        if (words[0] is "gold" or "golden") return "wood";
        return Rank(words[0]) >= 0 ? words[0] : null;
    }

    private static string Normalize(string name) =>
        string.Join(' ', name.Replace('_', ' ').Replace('-', ' ')
                             .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
              .ToLowerInvariant();
}
