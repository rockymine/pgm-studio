namespace PgmStudio.Vocabulary;

/// <summary>The family a built thing's id names: the intent's game pieces, the build's own things, and the dressing's props.</summary>
public static class StampKinds
{
    /// <summary>A team's spawn room.</summary>
    public const string Spawn = "spawn";

    /// <summary>A wool room.</summary>
    public const string Wool = "wool";

    /// <summary>A destroyable monument.</summary>
    public const string Destroyable = "destroyable";

    /// <summary>A core.</summary>
    public const string Core = "core";

    /// <summary>A control point.</summary>
    public const string ControlPoint = "controlpoint";

    /// <summary>A flag's post.</summary>
    public const string FlagPost = "flagpost";

    /// <summary>A defense wall.</summary>
    public const string Wall = "wall";

    /// <summary>An entrance line of redstone.</summary>
    public const string RedstoneLine = "redstoneline";

    /// <summary>A resource cube.</summary>
    public const string IronCube = "ironcube";

    /// <summary>An item spawner's pad.</summary>
    public const string Spawner = "spawner";

    /// <summary>A goal's sky marker.</summary>
    public const string Marker = "marker";

    /// <summary>The build region's outline.</summary>
    public const string Outline = "outline";

    /// <summary>The observer stand.</summary>
    public const string Observer = "observer";

    /// <summary>The pedestal, cap and sign a wool is placed on.</summary>
    public const string WoolMonument = "woolmonument";

    /// <summary>A thing a sketch layer builds, an enclosure included.</summary>
    public const string Thing = "thing";

    /// <summary>The families a room lays a foundation for.</summary>
    public static readonly string[] Rooms = [Spawn, Wool];

    /// <summary>Every family, the dressing's props last.</summary>
    public static readonly string[] All =
        [Spawn, Wool, Destroyable, Core, ControlPoint, FlagPost, Wall, RedstoneLine, IronCube, Spawner, Marker, Outline, Observer, WoolMonument, Thing, .. PropKinds.All];
}
