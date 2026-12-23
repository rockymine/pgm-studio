using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>Writes a closed set of words on the wire, each in lower camel case.</summary>
public sealed class WordConverter<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.CamelCase) where T : struct, Enum;

/// <summary>Says a word of a closed set as a reader writes it.</summary>
public static class SpokenWords
{
    /// <summary>The word in lower case with a space between its parts: "straight line".</summary>
    public static string Spoken<T>(this T word) where T : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(word.ToString()).Replace('_', ' ');
}
