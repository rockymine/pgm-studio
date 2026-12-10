namespace PgmStudio.Vocabulary;

/// <summary>What a Tunnel modifier's passage is cut with, as its <c>brush</c> states it.</summary>
public static class CarveBrushes
{
    /// <summary>A smooth tube round an axis over the floor.</summary>
    public const string Tube = "tube";

    /// <summary>Arceon boulders of air along the run, with lumpy walls and roof.</summary>
    public const string Arceon = "arceon";

    /// <summary>Every brush.</summary>
    public static readonly string[] All = [Tube, Arceon];
}
