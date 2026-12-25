namespace PgmStudio.Vocabulary;

/// <summary>What a place is for, which says what it is drawn as and how it becomes a shape of the sketch.</summary>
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

    /// <summary>The <see cref="OutlineKinds"/> <paramref name="kind"/> may be drawn as; empty where it is no kind.</summary>
    public static string[] Outlines(string? kind) => kind switch
    {
        Road or Crest or Path => [OutlineKinds.Polyline],
        Room => [OutlineKinds.Rectangle],
        Flat => [OutlineKinds.Rectangle, OutlineKinds.Polygon, OutlineKinds.Ellipse],
        Hall or Lane or Stair => [OutlineKinds.Rectangle, OutlineKinds.Polygon],
        _ => [],
    };
}
