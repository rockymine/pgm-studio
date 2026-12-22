namespace PgmStudio.Minecraft.Palette;

/// <summary>The names map.xml writes: Bukkit's, with the game's own name read where Bukkit has none.</summary>
public static partial class Blocks
{
    /// <summary>The block ids a <c>;</c> separated match selects, whatever data it states.</summary>
    /// <returns>Empty where no name is known, which says nothing about what matches.</returns>
    public static IReadOnlySet<int> Matching(string materials) =>
        Patterns(materials).Select(FromMaterial).OfType<(int Id, int Data)>().Select(block => block.Id).ToHashSet();

    /// <summary>Whether every name in the match is known.</summary>
    public static bool MatchesFully(string materials) =>
        Patterns(materials) is { Length: > 0 } patterns && patterns.All(pattern => FromMaterial(pattern) is not null);

    /// <summary>The block a material names, as <c>stained clay:14</c> or a bare name in any case, or null.</summary>
    public static (int Id, int Data)? FromMaterial(string? material)
    {
        if (string.IsNullOrWhiteSpace(material)) return null;
        var parts = material.Split(':', 2);
        var name = Spoken(parts[0]);
        if ((ByMaterial.GetValueOrDefault(name) ?? Named(name)) is not { } block) return null;
        return (block.Id, parts.Length > 1 && int.TryParse(parts[1].Trim(), out var data) ? data : block.Data);
    }

    /// <summary>The block id of a material that is known to name one.</summary>
    public static int IdOf(string material) => FromMaterial(material)?.Id
        ?? throw new ArgumentException($"'{material}' names no block of the catalogue", nameof(material));

    private static string[] Patterns(string materials) => materials.Split(';', StringSplitOptions.RemoveEmptyEntries);

    private static string Spoken(string name) =>
        string.Join(' ', name.Replace('_', ' ').Replace('-', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
