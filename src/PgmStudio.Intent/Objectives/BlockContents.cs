using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>What one block of a part holds: a sign's lines, a head's picture, a banner's cloth or a chest's stacks.</summary>
public sealed record BlockContents
{
    /// <summary>The place of the block, <c>[x, y, z]</c>, in the part's own frame.</summary>
    public IReadOnlyList<int> At { get; init; } = [];

    /// <summary>A sign's text, up to four lines.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SignLine>? Lines { get; init; }

    /// <summary>A head's picture, the hash of its name on Minecraft's texture server.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Head { get; init; }

    /// <summary>Which way a head on the floor looks, in degrees clockwise with 0 north, in steps of 22.5.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Turn { get; init; }

    /// <summary>A banner's dye, or <c>team</c> for the colour of the team whose land it stands on.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }

    /// <summary>A banner's patterns, first to last.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BannerPattern>? Patterns { get; init; }

    /// <summary>A chest's stacks.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ChestItem>? Items { get; init; }

    /// <summary>The place, or null where <see cref="At"/> does not state three numbers.</summary>
    [JsonIgnore] public (int X, int Y, int Z)? Place => At is [var x, var y, var z] ? (x, y, z) : null;
}

/// <summary>One formatted line of sign text: the string plus an optional colour (a chat-colour name, or
/// <c>team</c>) and bold and italic flags.</summary>
/// <param name="Text">What the line says.</param>
/// <param name="Color">A chat colour name, or team; absent, black.</param>
/// <param name="Bold">Whether it is bold.</param>
/// <param name="Italic">Whether it is italic.</param>
public readonly record struct SignLine(string Text, string? Color = null, bool Bold = false, bool Italic = false);

/// <summary>One pattern of a banner.</summary>
/// <param name="Pattern">A Minecraft pattern code, such as <c>bl</c>.</param>
/// <param name="Color">Its dye, or <c>team</c>.</param>
public readonly record struct BannerPattern(string Pattern, string Color);

/// <summary>One stack in a chest.</summary>
public sealed record ChestItem
{
    /// <summary>A single chest's slots.</summary>
    public const int Slots = 27;

    /// <summary>Which slot, 0 at the top left and 26 at the bottom right, or null for the next free one.</summary>
    public int? Slot { get; init; }

    /// <summary>The game's item name, such as <c>minecraft:arrow</c>.</summary>
    public string Item { get; init; } = "";

    /// <summary>How many the stack holds.</summary>
    public int Count { get; init; } = 1;

    /// <summary>The item's damage value, which names a variant for blocks.</summary>
    public int Damage { get; init; }

    /// <summary>The dye of a piece of leather, <c>#rrggbb</c> or <c>team</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }

    /// <summary>The picture of a player's head, the hash of its name on Minecraft's texture server.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Head { get; init; }

    /// <summary>The enchantments the stack carries.</summary>
    public IReadOnlyList<Enchantment> Enchantments { get; init; } = [];
}
