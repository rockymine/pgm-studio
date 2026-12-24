using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>What the checks of a map's stored documents found, and which checks they leave out.</summary>
/// <param name="Progress">How far the map has got.</param>
/// <param name="Findings">What the checks found, or the part asked for.</param>
/// <param name="Unasked">One report per group of checks not asked, by gate.</param>
/// <param name="Refuses">Whether any finding of the map is a refusal, listed or not.</param>
public sealed record MapFindingsDto(
    [property: WordSet(typeof(MapProgress))] string Progress,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<Finding> Unasked,
    bool Refuses);
