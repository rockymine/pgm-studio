namespace PgmStudio.Vocabulary;

/// <summary>Which part of a thing a <c>blocks</c> mask means.</summary>
public static class MaskParts
{
    /// <summary>The floor inside a hall.</summary>
    public const string Floor = "floor";

    /// <summary>Every part.</summary>
    public static readonly string[] All = [Floor];
}
