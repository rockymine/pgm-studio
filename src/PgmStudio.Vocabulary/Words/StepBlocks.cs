namespace PgmStudio.Vocabulary;

/// <summary>What a step did to blocks, as a question over the build record names it.</summary>
public static class StepBlocks
{
    /// <summary>It laid them.</summary>
    public const string Laid = CauseDeeds.Laid;

    /// <summary>It gave them another material.</summary>
    public const string Painted = CauseDeeds.Painted;

    /// <summary>It turned them to air.</summary>
    public const string Removed = "removed";

    /// <summary>They are there at the end of the steps asked.</summary>
    public const string Stands = "stands";

    /// <summary>Every word, in the order a step is read.</summary>
    public static readonly string[] All = [Laid, Painted, Removed, Stands];
}
