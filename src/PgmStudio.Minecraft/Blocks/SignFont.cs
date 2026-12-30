namespace PgmStudio.Minecraft.Palette;

/// <summary>How wide Minecraft 1.8 draws a text on a sign.</summary>
public static class SignFont
{
    /// <summary>The pixels a line of a sign holds.</summary>
    public const int LineWidth = 90;

    private static readonly Dictionary<char, int> Narrow = new()
    {
        [' '] = 4, ['!'] = 2, ['"'] = 5, ['\''] = 3, ['('] = 5, [')'] = 5, ['*'] = 5, [','] = 2, ['.'] = 2,
        [':'] = 2, [';'] = 2, ['<'] = 5, ['>'] = 5, ['@'] = 7, ['I'] = 4, ['['] = 4, [']'] = 4, ['`'] = 3,
        ['f'] = 5, ['i'] = 2, ['k'] = 5, ['l'] = 3, ['t'] = 4, ['{'] = 5, ['|'] = 2, ['}'] = 5, ['~'] = 7,
    };

    /// <summary>The pixels <paramref name="text"/> takes, one more for every character where it is bold.</summary>
    public static int Width(string text, bool bold = false) => text.Sum(letter => Narrow.GetValueOrDefault(letter, 6) + (bold ? 1 : 0));
}
