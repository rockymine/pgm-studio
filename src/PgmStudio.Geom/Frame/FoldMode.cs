using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Geom;

/// <summary>How a board repeats about its centre.</summary>
[JsonConverter(typeof(FoldModeConverter))]
public enum FoldMode
{
    /// <summary>Everything stands once.</summary>
    None,
    /// <summary>Left and right mirror each other.</summary>
    MirrorX,
    /// <summary>Front and back mirror each other.</summary>
    MirrorZ,
    /// <summary>The halves mirror each other across the main diagonal.</summary>
    MirrorD1,
    /// <summary>The halves mirror each other across the other diagonal.</summary>
    MirrorD2,
    /// <summary>Four quarters turn into each other.</summary>
    Rot90,
    /// <summary>Two halves turn into each other.</summary>
    Rot180,
}

/// <summary>The word a document states each <see cref="FoldMode"/> with, and the turns each one makes.</summary>
public static class FoldModes
{
    /// <summary>The mode's word.</summary>
    public static string Word(this FoldMode mode) => mode switch
    {
        FoldMode.MirrorX => "mirror_x",
        FoldMode.MirrorZ => "mirror_z",
        FoldMode.MirrorD1 => "mirror_d1",
        FoldMode.MirrorD2 => "mirror_d2",
        FoldMode.Rot90 => "rot_90",
        FoldMode.Rot180 => "rot_180",
        _ => "none",
    };

    /// <summary>The mode a word names, or null where it names none.</summary>
    public static FoldMode? OfWord(string? word)
    {
        foreach (var mode in Enum.GetValues<FoldMode>())
            if (mode.Word() == word) return mode;
        return null;
    }

    /// <summary>The mode a request's word names, refused where it names none.</summary>
    public static FoldMode Asked(string? word) => OfWord(word) ?? throw new ArgumentException(
        $"symmetry '{word}' is not one of {string.Join(", ", Enum.GetValues<FoldMode>().Select(mode => mode.Word()))}");

    private static readonly IReadOnlyList<Turn>[] Further =
        [[], [Turn.FlipX], [Turn.FlipZ], [Turn.Transpose], [Turn.AntiTranspose], [Turn.Clockwise, Turn.HalfTurn, Turn.Anticlockwise], [Turn.HalfTurn]];

    /// <summary>The turn that carries the stated side onto each further image, in image order.</summary>
    public static IReadOnlyList<Turn> Turns(this FoldMode mode) => Further[(int)mode];

    /// <summary>How many images the mode makes, the stated side included.</summary>
    public static int Order(this FoldMode mode) => mode.Turns().Count + 1;
}

/// <summary>Reads and writes a <see cref="FoldMode"/> as its word.</summary>
public sealed class FoldModeConverter() : JsonStringEnumConverter<FoldMode>(new ModeWords(), allowIntegerValues: false)
{
    private sealed class ModeWords : JsonNamingPolicy
    {
        public override string ConvertName(string name) => Enum.Parse<FoldMode>(name).Word();
    }
}
