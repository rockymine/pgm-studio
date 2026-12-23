namespace PgmStudio.Minecraft.Palette;

/// <summary>The names map.xml writes: Bukkit's, with the game's own name read where Bukkit has none.</summary>
public static partial class Blocks
{
    /// <summary>The blocks a <c>;</c> separated match selects, each with the data value it asks for, or null for any.</summary>
    /// <returns>Empty where no name is known, which says nothing about what matches.</returns>
    public static IReadOnlyList<(int Id, int? Data)> Matching(string materials) =>
        [.. Patterns(materials).Select(Asked).OfType<(int Id, int? Data)>().Distinct()];

    /// <summary>Whether the match selects block <paramref name="id"/> with this data value.</summary>
    public static bool Selects(this IReadOnlyList<(int Id, int? Data)> match, int id, int data) =>
        match.Any(block => block.Id == id && (block.Data ?? data) == data);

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

    /// <summary>The material that names <paramref name="block"/>, read back by <see cref="FromMaterial"/>.</summary>
    public static string MaterialOf(BlockState block) =>
        At(block.Id, block.Data) is not { } entry ? throw new ArgumentException($"block {block.Id} is not in the catalogue", nameof(block))
        : FromMaterial(entry.Material) == (block.Id, block.Data) ? entry.Material : $"{entry.Material}:{block.Data}";

    /// <summary>The block id of a material that is known to name one.</summary>
    public static int IdOf(string material) => FromMaterial(material)?.Id
        ?? throw new ArgumentException($"'{material}' names no block of the catalogue", nameof(material));

    private static (int Id, int? Data)? Asked(string pattern) =>
        FromMaterial(pattern) is { } block ? (block.Id, pattern.Contains(':') || block.Data != 0 ? block.Data : null) : null;

    private static string[] Patterns(string materials) => materials.Split(';', StringSplitOptions.RemoveEmptyEntries);

    private static string Spoken(string name) =>
        string.Join(' ', name.Replace('_', ' ').Replace('-', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
