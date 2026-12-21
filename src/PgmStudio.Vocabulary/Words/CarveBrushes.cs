namespace PgmStudio.Vocabulary;

/// <summary>What a Tunnel modifier's passage is cut with, as its <c>brush</c> states it.</summary>
public static class CarveBrushes
{
    /// <summary>Boulders of air along the run, with lumpy walls and roof. A Tunnel stating no brush takes it.</summary>
    public const string Boulder = "boulder";

    /// <summary>A smooth tube round an axis over the floor.</summary>
    public const string Tube = "tube";

    /// <summary>Every brush.</summary>
    public static readonly string[] All = [Boulder, Tube];
}
