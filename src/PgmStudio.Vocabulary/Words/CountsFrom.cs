namespace PgmStudio.Vocabulary;

/// <summary>Where the patterns and rings of a paint rule count from.</summary>
public static class CountsFrom
{
    /// <summary>The shape a block belongs to: its corner of lowest x and z, and its own edge.</summary>
    public const string Shape = "shape";

    /// <summary>The map: its origin and the edge of the layer.</summary>
    public const string Map = "map";

    /// <summary>Every word.</summary>
    public static readonly string[] All = [Map, Shape];
}
