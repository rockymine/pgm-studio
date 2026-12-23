using System.Globalization;
using System.Text.RegularExpressions;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

/// <summary>Which texts PGM can read as a duration, a number, a vector, a colour, a date or a version.</summary>
public static partial class PgmText
{
    private static readonly HashSet<string> ChatColors =
    [
        "black", "dark_blue", "dark_green", "dark_aqua", "dark_red", "dark_purple", "gold", "gray", "dark_gray", "blue",
        "green", "aqua", "red", "light_purple", "yellow", "white", "magic", "bold", "strikethrough", "underline",
        "italic", "reset",
    ];

    private static readonly HashSet<string> Dyes = [.. WoolColors.All.Append("light_gray").Select(Simple)];

    /// <summary>The game ticks of one second.</summary>
    public const int TicksPerSecond = 20;

    /// <summary>A number of seconds, a text such as <c>1h30m</c>, or <c>oo</c> for no end.</summary>
    public static bool IsDuration(string text) => IsInfinite(text) || IsNumber(text) || Ticks(text) is not null;

    /// <summary>A duration in game ticks, or null where it has no end or is none.</summary>
    public static long? Ticks(string text)
    {
        if (IsNumber(text)) return (long)(double.Parse(text, CultureInfo.InvariantCulture) * TicksPerSecond);
        var parts = Duration().Match(text);
        if (!parts.Success || text.Length == 0 || text.EndsWith('t')) return null;
        double Part(string name) => parts.Groups[name] is { Success: true } part ? double.Parse(part.Value, CultureInfo.InvariantCulture) : 0;
        return (long)((((Part("d") * 24 + Part("h")) * 60 + Part("m")) * 60 + Part("s")) * TicksPerSecond);
    }

    /// <summary>A number with an end.</summary>
    public static bool IsNumber(string text) =>
        double.TryParse(text, NumberStyles.Float & ~NumberStyles.AllowLeadingWhite & ~NumberStyles.AllowTrailingWhite,
            CultureInfo.InvariantCulture, out var number) && double.IsFinite(number);

    /// <summary>A whole number.</summary>
    public static bool IsWhole(string text) => int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _);

    /// <summary>Three numbers with commas between them, each of which may be <c>oo</c>.</summary>
    public static bool IsVector(string text) =>
        text.Trim().Split(',') is { Length: 3 } parts && parts.All(part => IsNumber(part.Trim()) || IsInfinite(part.Trim()));

    /// <summary>A vector whose numbers may each start with <c>~</c>, or all with <c>^</c>.</summary>
    public static bool IsOffset(string text) =>
        IsVector(text.TrimStart('@').Replace("~", "").Replace("^", ""))
        && text.Split(',').Select(part => part.Trim().StartsWith('^')).Distinct().Count() == 1;

    /// <summary>A chat colour, words joined by a space or an underscore.</summary>
    public static bool IsChatColor(string text) => ChatColors.Contains(Word(text));

    /// <summary>A dye by any spelling of its name.</summary>
    public static bool IsDye(string text) => Dyes.Contains(Simple(text));

    /// <summary>One to three whole numbers with dots between them.</summary>
    public static bool IsVersion(string text) => Version().IsMatch(text);

    /// <summary>Five groups of hexadecimal digits with dashes between them.</summary>
    public static bool IsUuid(string text) => Uuid().IsMatch(text);

    /// <summary>A date as year, month and day.</summary>
    public static bool IsDate(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>A word as PGM compares it with a word of a list.</summary>
    public static string Word(string text) => text.ToLowerInvariant().Replace(' ', '_');

    /// <summary>The word for a number without an end.</summary>
    public static bool IsInfinite(string text) => text.TrimStart('+', '-').Equals("oo", StringComparison.OrdinalIgnoreCase);

    private static string Simple(string text) => Word(text).Replace("_", "").Replace(".", "");

    [GeneratedRegex(@"^(?:(?<d>[+-]?\d+)d)?(?:(?<h>[+-]?\d+)h)?(?:(?<m>[+-]?\d+)m)?(?:(?<s>[+-]?\d+(?:\.\d+)?)s)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Duration();

    [GeneratedRegex("^[0-9a-f]+(-[0-9a-f]+){4}$", RegexOptions.IgnoreCase)]
    private static partial Regex Uuid();

    [GeneratedRegex(@"^\d+(\s*\.\s*\d+){0,2}$")]
    private static partial Regex Version();
}
