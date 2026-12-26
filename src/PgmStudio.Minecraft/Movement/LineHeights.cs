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

    /// <summary>The kind past a walk of a station's word, or null for <c>wall</c> and <c>void</c>.</summary>
    public static StepKind? Kind(string word, int? difference) =>
        difference is { } height && Step.KindOf(height) != StepKind.Walk && word == Step.Word(height) ? Step.KindOf(height) : null;

    /// <summary>A difference as word and signed height, falls in capitals.</summary>
    public static string Event(string word, int difference) => Kind(word, difference) switch
    {
        StepKind.Fall => $"{word.ToUpperInvariant()} {Signed(difference)}",
        StepKind.Climb => $"{word} {Signed(difference)}, {Step.Blocks(difference)} {(Step.Blocks(difference) == 1 ? "block" : "blocks")}",
        _ => $"{word} {Signed(difference)}",
    };

    /// <summary>The last column of a station's row: its event, its signed difference, or nothing where level.</summary>
    public static string Cell(string word, int? difference) =>
        word == "void" ? "void"
        : Kind(word, difference) is not null ? Event(word, difference!.Value)
        : difference is null or 0 ? "" : Signed(difference.Value);
}
