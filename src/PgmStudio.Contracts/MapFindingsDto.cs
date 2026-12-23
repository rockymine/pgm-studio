using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>What the checks of a map's stored documents found, and which checks they leave out.</summary>
/// <param name="Progress">How far the map has got.</param>
/// <param name="Findings">Everything the checks of the stored documents found.</param>
/// <param name="Unasked">One report per group of checks not asked, by gate.</param>
public sealed record MapFindingsDto(
    [property: WordSet(typeof(MapProgress))] string Progress,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<Finding> Unasked)
{
    /// <summary>Whether any finding is a refusal.</summary>
    [JsonPropertyName("refuses")]
    public bool Refuses => Findings.Any(finding => finding.Refuses);
}
