namespace PgmStudio.Vocabulary;

/// <summary>The kinds of other name a glossary term is met under.</summary>
public static class NameMarks
{
    /// <summary>A word the studio does not write.</summary>
    public const string Old = "old";

    /// <summary>A name the API's schema holds as a field or a value.</summary>
    public const string Field = "field";

    /// <summary>A name PGM, or a player of its matches, uses.</summary>
    public const string Pgm = "PGM";

    /// <summary>The three.</summary>
    public static readonly string[] All = [Old, Field, Pgm];
}
