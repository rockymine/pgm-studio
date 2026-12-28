namespace PgmStudio.Vocabulary;

/// <summary>How a polyline stops.</summary>
public static class LineEndWords
{
    /// <summary>Every way.</summary>
    public const string Square = "square";
    public const string Round = "round";
    public const string Tapered = "tapered";

    public static readonly string[] All = [Square, Round, Tapered];
}
