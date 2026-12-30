using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>A rule as one line of a map changes it.</summary>
/// <param name="Name">The rule's name.</param>
/// <param name="For">The kinds, uses, recipes or ids, or null for all.</param>
/// <param name="Least">The least the reading may be, or null for the rule's own.</param>
/// <param name="Most">The most the reading may be, or null for the rule's own.</param>
/// <param name="Verdict">The verdict word, or null for the rule's own.</param>
/// <param name="Lifts">Whether nothing is asked.</param>
public sealed record StatedRule(string Name, IReadOnlyList<string>? For = null, double? Least = null, double? Most = null, string? Verdict = null, bool Lifts = false)
{
    /// <summary>The studio rule an own rule reads as, or null for a line on a studio rule.</summary>
    public string? Model { get; init; }

    /// <summary>What an own rule measures to in place of its model's, or null.</summary>
    public Other? Against { get; init; }

    /// <summary>The ways an own rule asks in place of its model's, or null.</summary>
    public WayQuestion? Ways { get; init; }

    /// <summary>The only kinds an own rule of the map counts, or null.</summary>
    public IReadOnlyList<string>? Only { get; init; }

    /// <summary>The kinds and uses an own rule leaves out, or null.</summary>
    public IReadOnlyList<string>? Without { get; init; }

    /// <summary>Whether the line counts for <paramref name="piece"/>, or for a place with none.</summary>
    public bool Covers(WorldProvenance record, PieceId? piece) =>
        For is null || piece is { } one && Covers(one.Kind, record.Listed(one)?.Use, one.Unit, record.Listed(one)?.Recipe);

    /// <summary>Whether the line counts for a piece of these words.</summary>
    public bool Covers(string kind, string? use, string? id, string? recipe) =>
        For is null || For.Any(word => word == kind || word == use || (!PieceKinds.Listed(word) && (word == id || word == recipe)));

    /// <summary>The rules one piece is asked, each counting for all it is asked of.</summary>
    public static IReadOnlyList<StatedRule>? About(IReadOnlyList<StatedRule>? rules, string kind, string? use, string? id, string? recipe) =>
        rules?.Where(rule => rule.Covers(kind, use, id, recipe)).Select(rule => rule with { For = null }).ToList();
}
