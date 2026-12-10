namespace PgmStudio.Vocabulary;

/// <summary>
/// What laid a column's ground, as a debug world paints it: the stage of the ground's history that last raised or
/// cut it, named by the kind of thing that stage is. The build record names the stage, and the layout says what
/// kind of shape a standing stage settled.
/// </summary>
public static class GroundLayings
{
    /// <summary>The drawn shapes, before any standing shape settled.</summary>
    public const string Shapes = "shapes";

    /// <summary>A mesh: a polygon solved through its points.</summary>
    public const string Mesh = "mesh";

    /// <summary>A loft: a shape raised through its frames.</summary>
    public const string Loft = "loft";

    /// <summary>A crest: a standing polyline with no sides.</summary>
    public const string Crest = "crest";

    /// <summary>A road: a standing polyline lofting ordinary sides.</summary>
    public const string Road = "road";

    /// <summary>A cliff: a standing polyline lofting a dramatic side.</summary>
    public const string Cliff = "cliff";

    /// <summary>A place: any other standing shape, a level flat among them.</summary>
    public const string Place = "place";

    /// <summary>An override: a shape that replaces the shapes under it.</summary>
    public const string Override = "override";

    /// <summary>A modifier of the stack.</summary>
    public const string Modifier = "modifier";

    /// <summary>A fix of the ground the stages before it laid.</summary>
    public const string Fix = "fix";

    /// <summary>The play rooms stating a height.</summary>
    public const string Room = "room";

    /// <summary>A part of an enclosure.</summary>
    public const string Enclosure = "enclosure";

    /// <summary>Every kind, in the order the ground's history meets them.</summary>
    public static readonly string[] All =
        [Shapes, Mesh, Loft, Crest, Road, Cliff, Place, Override, Modifier, Fix, Room, Enclosure];
}
