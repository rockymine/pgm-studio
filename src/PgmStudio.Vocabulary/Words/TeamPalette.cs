namespace PgmStudio.Vocabulary;

/// <summary>The team colours in the order a map takes them: two teams are red and blue, four add green and yellow.</summary>
public static class TeamPalette
{
    /// <summary>Colours in assignment order; team <c>k</c> in an orbit gets <c>Order[k]</c>.</summary>
    public static readonly IReadOnlyList<string> Order =
    [
        "red", "blue", "green", "yellow", "aqua", "gold", "light purple", "dark purple",
        "dark aqua", "dark green", "dark red", "dark blue", "gray", "dark gray", "white", "black",
    ];

    /// <summary>Every colour, and each with its words joined by an underscore.</summary>
    public static readonly string[] Spellings = [.. Order.Concat(Order.Select(color => color.Replace(' ', '_'))).Distinct()];

    /// <summary>The first <paramref name="n"/> theme colours (clamped to the theme length).</summary>
    public static IReadOnlyList<string> Take(int n) => Order.Take(Math.Clamp(n, 0, Order.Count)).ToList();

    /// <summary>Display name for a colour ("dark red" → "Dark Red").</summary>
    public static string Label(string color) =>
        string.Join(' ', color.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(Wording.Capitalised));
}
