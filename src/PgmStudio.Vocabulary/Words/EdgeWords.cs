namespace PgmStudio.Vocabulary;

/// <summary>
/// The four sides of a block shape in Bukkit's compass, as a door, a porch or a facing names one: the low-z side
/// is <c>north</c>, the low-x side <c>west</c>. The intent, the house styles and the routes store and take these
/// words, and the canvas writes them.
/// </summary>
public static class EdgeWords
{
    /// <summary>The low-z side.</summary>
    public const string North = "north";

    /// <summary>The high-z side.</summary>
    public const string South = "south";

    /// <summary>The low-x side.</summary>
    public const string West = "west";

    /// <summary>The high-x side.</summary>
    public const string East = "east";

    /// <summary>Every side, in the reading order an author meets them.</summary>
    public static readonly string[] All = [North, South, West, East];
}
