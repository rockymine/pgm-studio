using System.Reflection;
using System.Text.Json.Serialization;

namespace PgmStudio.Geom;

/// <summary>How a board repeats about its centre.</summary>
[JsonConverter(typeof(FoldModeConverter))]
public enum FoldMode
{
    /// <summary>Everything stands once.</summary>
    [JsonStringEnumMemberName("none")] None,
    /// <summary>Left and right mirror each other.</summary>
    [JsonStringEnumMemberName("mirror_x")] MirrorX,
    /// <summary>Front and back mirror each other.</summary>
    [JsonStringEnumMemberName("mirror_z")] MirrorZ,
    /// <summary>The halves mirror each other across the main diagonal.</summary>
    [JsonStringEnumMemberName("mirror_d1")] MirrorD1,
    /// <summary>The halves mirror each other across the other diagonal.</summary>
    [JsonStringEnumMemberName("mirror_d2")] MirrorD2,
    /// <summary>Four quarters turn into each other.</summary>
    [JsonStringEnumMemberName("rot_90")] Rot90,
    /// <summary>Two halves turn into each other.</summary>
    [JsonStringEnumMemberName("rot_180")] Rot180,
}

/// <summary>The word a document states each <see cref="FoldMode"/> with, and the turns each one makes.</summary>
public static class FoldModes
{
    private static readonly string[] Words =
        [.. Enum.GetNames<FoldMode>().Select(name => typeof(FoldMode).GetField(name)!.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()!.Name)];

    /// <summary>The mode's word.</summary>
    public static string Word(this FoldMode mode) => Words[(int)mode];

    /// <summary>The mode a word names, or null where it names none.</summary>
    public static FoldMode? OfWord(string? word)
    {
        var at = Array.IndexOf(Words, word);
        return at < 0 ? null : (FoldMode)at;
    }

    /// <summary>The mode a request's word names, refused where it names none.</summary>
    public static FoldMode Asked(string? word) => OfWord(word) ?? throw new ArgumentException(
        $"symmetry '{word}' is not one of {string.Join(", ", Words)}");

    private static readonly IReadOnlyList<Turn>[] Further =
        [[], [Turn.FlipX], [Turn.FlipZ], [Turn.Transpose], [Turn.AntiTranspose], [Turn.Clockwise, Turn.HalfTurn, Turn.Anticlockwise], [Turn.HalfTurn]];

    /// <summary>The turn that carries the stated side onto each further image, in image order.</summary>
    public static IReadOnlyList<Turn> Turns(this FoldMode mode) => Further[(int)mode];

    /// <summary>How many images the mode makes, the stated side included.</summary>
    public static int Order(this FoldMode mode) => mode.Turns().Count + 1;
}

/// <summary>Reads and writes a <see cref="FoldMode"/> as its word.</summary>
public sealed class FoldModeConverter() : JsonStringEnumConverter<FoldMode>(namingPolicy: null, allowIntegerValues: false);
