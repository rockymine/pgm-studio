using System.Text.Json.Serialization;

namespace PgmStudio.Build.Reading;

/// <summary>How ground is painted: paint rules laid over the theme of the map, those of the map over plain stone.</summary>
public sealed record TerrainTheme
{
    /// <summary>The rules, a later one over an earlier one.</summary>
    [JsonPropertyName("paint")] public IReadOnlyList<PaintRuleJson> Paint { get; init; } = [];
}
