using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>One kit the map hands out: what a player carries, wears and feels.</summary>
public sealed record KitIntent
{
    /// <summary>What a spawn, a zone or a shop names it by.</summary>
    public string Id { get; init; } = "";

    /// <summary>Whether the inventory is emptied first.</summary>
    public bool Clear { get; init; } = true;

    /// <summary>The stacks carried.</summary>
    public List<KitItemIntent> Items { get; init; } = [];

    /// <summary>What is worn on the head, or null for nothing.</summary>
    public KitItemIntent? Helmet { get; init; }

    /// <summary>What is worn on the chest, or null for nothing.</summary>
    public KitItemIntent? Chestplate { get; init; }

    /// <summary>What is worn on the legs, or null for nothing.</summary>
    public KitItemIntent? Leggings { get; init; }

    /// <summary>What is worn on the feet, or null for nothing.</summary>
    public KitItemIntent? Boots { get; init; }

    /// <summary>The potion effects given with it.</summary>
    public List<KitEffectIntent> Effects { get; init; } = [];

    /// <summary>The health a player has with it, in half hearts, or null for PGM's 20.</summary>
    public double? MaxHealth { get; init; }

    /// <summary>The game mode it puts a player in, or null to leave it.</summary>
    public string? GameMode { get; init; }
}

/// <summary>One stack of a kit.</summary>
public sealed record KitItemIntent
{
    /// <summary>The slot, 0 to 8 the hotbar, 9 to 35 above; null is the next free.</summary>
    public int? Slot { get; init; }

    /// <summary>The block or item name, optionally <c>:data</c>.</summary>
    public string Material { get; init; } = "";

    /// <summary>How many.</summary>
    public int Amount { get; init; } = 1;

    /// <summary>The enchantments it carries.</summary>
    public List<Enchantment> Enchantments { get; init; } = [];

    /// <summary>Whether it never wears out.</summary>
    public bool Unbreakable { get; init; }

    /// <summary>Whether it takes the team's colour.</summary>
    public bool TeamColor { get; init; }

    /// <summary>Whether it stays in its slot.</summary>
    public bool Locked { get; init; }

    /// <summary>What the item is called, or empty for its own name.</summary>
    public string Name { get; init; } = "";
}

/// <summary>A potion effect a kit gives.</summary>
/// <param name="Type">The effect, by its PGM name.</param>
/// <param name="Duration">How long, in PGM's duration syntax; empty never ends.</param>
/// <param name="Amplifier">How strong, 0 the first level.</param>
public readonly record struct KitEffectIntent(string Type, string Duration = "", int Amplifier = 0);
