using System.Text.Json.Nodes;

namespace PgmStudio.Build.Reading;

/// <summary>What one value of a document says, or null where it is absent or of another type.</summary>
internal static class JsonNodes
{
    /// <summary>The value as text.</summary>
    /// <param name="node">The value.</param>
    public static string? Word(this JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var word) ? word : null;

    /// <summary>The value as a whole number.</summary>
    /// <param name="node">The value.</param>
    public static int? Number(this JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;
}
