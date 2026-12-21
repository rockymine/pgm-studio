namespace PgmStudio.Vocabulary;

/// <summary>
/// What a step of a build is: the kind of thing that laid the courses it wrote. The sketch lays the ground's steps,
/// from the drawn shapes to the parts of an enclosure, and the world build lays the rest on them in order, so one
/// set names every step of the one build record.
/// </summary>
public static class BuildStepKinds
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
    public const string Modifier = ThingKinds.Modifier;

    /// <summary>A fix of the ground the steps before it laid.</summary>
    public const string Fix = ThingKinds.Fix;

    /// <summary>The things seated on the ground and the undersides hung under their layers, once every fix ran.</summary>
    public const string Seat = "seat";

    /// <summary>The play rooms stating a height.</summary>
    public const string Room = ThingKinds.Room;

    /// <summary>A part of an enclosure.</summary>
    public const string Enclosure = ThingKinds.Enclosure;

    /// <summary>The ground as it was laid: its solid runs after every step before it.</summary>
    public const string Ground = ThingKinds.Ground;

    /// <summary>The rooms, walls and other structures the build stamps.</summary>
    public const string Structures = "structures";

    /// <summary>The goals and the pieces they are played with.</summary>
    public const string Gameplay = "gameplay";

    /// <summary>The markers hung over the goals.</summary>
    public const string Markers = "markers";

    /// <summary>The paint that finishes the ground.</summary>
    public const string Paint = "paint";

    /// <summary>A tunnel, chamber or shaft cut into the finished ground.</summary>
    public const string Carve = ThingKinds.Carve;

    /// <summary>The pads under the spawners.</summary>
    public const string SpawnerPads = "spawner pads";

    /// <summary>The props: trees, boulders, buildings, strokes.</summary>
    public const string Props = "props";

    /// <summary>The snow laid over the finished ground.</summary>
    public const string Snow = "snow";

    /// <summary>The boxes a score is counted in.</summary>
    public const string ScoreBoxes = "score boxes";

    /// <summary>The stand an observer starts on.</summary>
    public const string Observer = ThingKinds.Observer;

    /// <summary>The kinds of a standing shape that is not a mesh.</summary>
    public static readonly IReadOnlySet<string> Standing = new HashSet<string>(StringComparer.Ordinal)
        { Loft, Crest, Road, Cliff, Place, Override };

    /// <summary>The kinds the ground's own history is made of, the steps a sketch lays.</summary>
    public static readonly IReadOnlySet<string> OfTheGround = new HashSet<string>(StringComparer.Ordinal)
        { Shapes, Mesh, Loft, Crest, Road, Cliff, Place, Override, Modifier, Fix, Seat, Room, Enclosure };

    /// <summary>The kinds of the steps that stamp what is built rather than lay ground: no prop writes over a
    /// course one of them set.</summary>
    public static readonly IReadOnlySet<string> Stamps = new HashSet<string>(StringComparer.Ordinal)
        { Structures, Gameplay, Markers, SpawnerPads };

    /// <summary>Every kind, in the order a build meets them.</summary>
    public static readonly string[] All =
        [Shapes, Mesh, Loft, Crest, Road, Cliff, Place, Override, Modifier, Fix, Seat, Room, Enclosure,
         Ground, Structures, Gameplay, Markers, Paint, Carve, SpawnerPads, Props, Snow, ScoreBoxes, Observer];
}
