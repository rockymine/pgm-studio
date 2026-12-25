namespace PgmStudio.Minecraft.Movement;

/// <summary>The height differences along a walked line, counted and written for the reads of a line.</summary>
public static class LineHeights
{
    /// <summary>How many differences lead up and down, and the greatest of them either way, in blocks.</summary>
    public readonly record struct Totals(int Up, int Down, int Greatest);

    /// <summary>The totals of <paramref name="differences"/>, positive upward; zero everywhere for none.</summary>
    public static Totals Count(IEnumerable<int> differences)
    {
        var (up, down, greatest) = (0, 0, 0);
        foreach (var difference in differences)
        {
            if (difference > 0) up++;
            if (difference < 0) down++;
            greatest = Math.Max(greatest, Math.Abs(difference));
        }
        return new Totals(up, down, greatest);
    }

    /// <summary>A difference with its sign.</summary>
    public static string Signed(int difference) => difference > 0 ? $"+{difference}" : difference.ToString();

    /// <summary>A difference that is more than a walk, as its word and signed height.</summary>
    public static string Event(string word, int difference) =>
        $"{(word is "barrier" or "drop" ? word.ToUpperInvariant() : word)} {Signed(difference)}";

    /// <summary>The last column of a station's row: its event, its signed difference, or nothing where level.</summary>
    public static string Cell(string word, int? difference) => word switch
    {
        "void" => "void",
        "barrier" or "drop" or "scramble" => Event(word, difference!.Value),
        _ => difference is null or 0 ? "" : Signed(difference.Value),
    };
}
