using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What a line of the map states of a rule: other numbers, another verdict, or nothing asked.</summary>
/// <param name="Name">The rule's name.</param>
/// <param name="For">The kinds, uses, recipe names or ids it counts for, or null for all the rule judges.</param>
/// <param name="Least">The least the reading may be, or null for the rule's own.</param>
/// <param name="Most">The most the reading may be, or null for the rule's own.</param>
/// <param name="Verdict">The verdict word, or null for the rule's own.</param>
/// <param name="Lifts">Whether nothing is asked.</param>
public sealed record StatedRule(string Name, IReadOnlyList<string>? For = null, double? Least = null, double? Most = null, string? Verdict = null, bool Lifts = false)
{
    /// <summary>Whether the line counts for <paramref name="piece"/>, or for a place with none.</summary>
    public bool Covers(WorldProvenance record, PieceId? piece) =>
        For is null || piece is { } one && For.Any(word => record.Is(one, word) || one.Unit == word || record.Listed(one)?.Recipe == word);
}
