using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>The kinds of fault one field of a document can have.</summary>
public static class FieldFaults
{
    /// <summary>A field that has to be stated is not.</summary>
    public const string Required = "required";

    /// <summary>The word, text or block is outside what the field takes.</summary>
    public const string Unknown = "unknown";

    /// <summary>The number is outside the limits of the field, or a list has too few or too many entries.</summary>
    public const string OutOfRange = "outOfRange";

    /// <summary>The id is stated more than once.</summary>
    public const string Duplicate = "duplicate";

    /// <summary>The field names an id that nothing in the document states.</summary>
    public const string Unresolved = "unresolved";

    /// <summary>The five.</summary>
    public static readonly string[] All = [Required, Unknown, OutOfRange, Duplicate, Unresolved];
}

/// <summary>What is wrong with one field of a document, and what the field takes.</summary>
/// <param name="Kind">The kind of fault.</param>
/// <param name="Document">The document the field is in.</param>
/// <param name="Value">What the field states, absent where it states nothing.</param>
/// <param name="Takes">What the field takes, in words.</param>
public sealed record FieldFault(
    [property: WordSet(typeof(FieldFaults))] string Kind,
    string Document,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Value,
    string Takes);
