namespace PgmStudio.Vocabulary;

/// <summary>
/// What a place is for: how it is taken over as a shape of the sketch, and whether that shape is enclosed. The places
/// document states one and the places check judges it against the shape it is drawn as. A place stating none is a
/// mark and nothing more.
/// </summary>
public static class PlaceKinds
{
    /// <summary>A road: the path laid through the ground along a polyline, each knot at its own height.</summary>
    public const string Road = "road";

    /// <summary>A crest: a mountain's back, drawn as a polyline from past the board's edge inward.</summary>
    public const string Crest = "crest";

    /// <summary>A painted path: a secondary path along a polyline, painted onto the ground and never laid.</summary>
    public const string Path = "path";

    /// <summary>A flat: ground levelled over an outline at its floor.</summary>
    public const string Flat = "flat";

    /// <summary>A room: a held rectangle, the ground built round it and, where it is buried, over it.</summary>
    public const string Room = "room";

    /// <summary>A hall: a held space under the ground over an outline, from its floor up.</summary>
    public const string Hall = "hall";

    /// <summary>A lane: a held passage under the ground over an outline, from its floor up.</summary>
    public const string Lane = "lane";

    /// <summary>A stair: a held well under the ground over an outline, climbing from its floor.</summary>
    public const string Stair = "stair";

    /// <summary>Every kind, the polylines first.</summary>
    public static readonly string[] All = [Road, Crest, Path, Flat, Room, Hall, Lane, Stair];

    /// <summary>The place shapes <paramref name="kind"/> may be drawn as; empty where it is no kind.</summary>
    public static string[] Shapes(string? kind) => kind switch
    {
        Road or Crest or Path => [PlaceShapes.Polyline],
        Room => [PlaceShapes.Rectangle],
        Flat or Hall or Lane or Stair => [PlaceShapes.Rectangle, PlaceShapes.Polygon],
        _ => [],
    };
}
