namespace PgmStudio.Vocabulary;

/// <summary>What moved a sketch's ground: a drawn shape's kind, or one of the passes over all of them.</summary>
public static class GroundKinds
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
    public const string Modifier = PieceKinds.Modifier;

    /// <summary>A fix of the ground the steps before it laid.</summary>
    public const string Fix = PieceKinds.Fix;

    /// <summary>The things seated on the ground and the undersides hung under their layers, once every fix ran.</summary>
    public const string Seat = "seat";

    /// <summary>The play rooms stating a height.</summary>
    public const string Room = PieceKinds.Room;

    /// <summary>A part of an enclosure.</summary>
    public const string Enclosure = PieceKinds.Enclosure;

    /// <summary>The kinds of every standing shape but the mesh.</summary>
    public static readonly IReadOnlySet<string> Standing = new HashSet<string>(StringComparer.Ordinal)
        { Loft, Crest, Road, Cliff, Place, Override };
}
