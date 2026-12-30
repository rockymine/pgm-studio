namespace PgmStudio.Vocabulary;

/// <summary>The colours and formats of a chat line, by the names PGM reads.</summary>
public static class ChatColorWords
{
    /// <summary>Every name, joined by an underscore.</summary>
    public static readonly string[] All =
    [
        "black", "dark_blue", "dark_green", "dark_aqua", "dark_red", "dark_purple", "gold", "gray", "dark_gray", "blue",
        "green", "aqua", "red", "light_purple", "yellow", "white", "magic", "bold", "strikethrough", "underline",
        "italic", "reset",
    ];

    /// <summary>The RGB of the sixteen colours that lead <see cref="All"/>, in their order.</summary>
    public static readonly int[] Rgb =
    [
        0x000000, 0x0000AA, 0x00AA00, 0x00AAAA, 0xAA0000, 0xAA00AA, 0xFFAA00, 0xAAAAAA,
        0x555555, 0x5555FF, 0x55FF55, 0x55FFFF, 0xFF5555, 0xFF55FF, 0xFFFF55, 0xFFFFFF,
    ];

    /// <summary>The RGB of a colour's name, its words joined by a space or an underscore, or null.</summary>
    public static int? RgbOf(string? name) =>
        Array.IndexOf(All, name?.Replace(' ', '_')) is var at && at >= 0 && at < Rgb.Length ? Rgb[at] : null;

    /// <summary>Every name, and each joined by a space instead.</summary>
    public static readonly string[] Spellings = [.. All.Concat(All.Select(name => name.Replace('_', ' '))).Distinct()];
}
