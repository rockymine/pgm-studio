namespace PgmStudio.Vocabulary;

/// <summary>
/// What a place is for: the step of a stepwise board's ground that reads it. The places document states one, the
/// places check judges it against the shape it is drawn as, and the ground stage switches on it. A place stating
/// none is a mark and nothing more.
/// </summary>
public static class PlaceKinds
{
    /// <summary>A road: the path laid through the ground along a line, each knot at its own height.</summary>
    public const string Road = "road";

    /// <summary>A crest: a mountain's back, drawn as a line from past the board's edge inward.</summary>
    public const string Crest = "crest";

    /// <summary>A painted path: a secondary path along a line, painted onto the ground and never laid.</summary>
    public const string Path = "path";

    /// <summary>A flat: ground levelled over an outline at its floor.</summary>
    public const string Flat = "flat";

    /// <summary>A room: a held box, the ground built round it and, where it is buried, over it.</summary>
    public const string Room = "room";

    /// <summary>A hall: a held space under the ground over an outline, from its floor up.</summary>
    public const string Hall = "hall";

    /// <summary>A lane: a held passage under the ground over an outline, from its floor up.</summary>
    public const string Lane = "lane";

    /// <summary>A stair: a held well under the ground over an outline, climbing from its floor.</summary>
    public const string Stair = "stair";

    /// <summary>Every kind, the lines first.</summary>
    public static readonly string[] All = [Road, Crest, Path, Flat, Room, Hall, Lane, Stair];

    /// <summary>The place shapes <paramref name="kind"/> may be drawn as; empty where it is no kind.</summary>
    public static string[] Shapes(string? kind) => kind switch
    {
        Road or Crest or Path => [PlaceShapes.Line],
        Room => [PlaceShapes.Box],
        Flat or Hall or Lane or Stair => [PlaceShapes.Box, PlaceShapes.Ring],
        _ => [],
    };
}
