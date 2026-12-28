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

    /// <summary>Every name, and each joined by a space instead.</summary>
    public static readonly string[] Spellings = [.. All.Concat(All.Select(name => name.Replace('_', ' '))).Distinct()];
}
