namespace PgmStudio.Vocabulary;

/// <summary>What a step does to the blocks, one word a step.</summary>
public static class BuildOperations
{
    /// <summary>Lays a shape at a height, or a fluid up to one.</summary>
    public const string Lay = "lay";

    /// <summary>Raises, lowers or cuts ground that is there.</summary>
    public const string Change = "change";

    /// <summary>Solves a surface: a mesh through its points, or a correction of the whole ground.</summary>
    public const string Solve = "solve";

    /// <summary>Changes the material of ground and lays none.</summary>
    public const string Paint = "paint";

    /// <summary>Scatters flora, snow or paving over the ground.</summary>
    public const string Overlay = "overlay";

    /// <summary>Sets a recipe down in its frame at a height.</summary>
    public const string Place = "place";

    /// <summary>Every operation.</summary>
    public static readonly string[] All = [Lay, Change, Solve, Paint, Overlay, Place];
}
