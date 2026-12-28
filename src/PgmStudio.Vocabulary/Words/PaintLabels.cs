namespace PgmStudio.Vocabulary;

/// <summary>What the ground of a paint rule is used as.</summary>
public static class PaintLabels
{
    /// <summary>A way that is walked: the rules on paths judge it, and pieces keep off it.</summary>
    public const string Path = PieceKinds.Path;

    /// <summary>Every label.</summary>
    public static readonly string[] All = [Path];
}
