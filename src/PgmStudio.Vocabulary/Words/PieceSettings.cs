namespace PgmStudio.Vocabulary;

/// <summary>
/// The settings a play piece states beside where it stands, each set on its own: a goal's name and structure, a
/// wool's colour, a spawn's facing and how a control point is laid and taken. The sketch writes them through
/// <c>PATCH …/intent/pieces/{id}/settings</c>.
/// </summary>
public static class PieceSettings
{
    /// <summary>A destroyable's, a core's or a control point's name.</summary>
    public const string Name = "name";

    /// <summary>A wool's dye.</summary>
    public const string Color = "color";

    /// <summary>A destroyable's recipe of blocks.</summary>
    public const string Recipe = "recipe";

    /// <summary>A destroyable's material.</summary>
    public const string Materials = "materials";

    /// <summary>How many blocks over the ground a goal stands.</summary>
    public const string Height = "height";

    /// <summary>How high the sky marker of a goal or wool hangs.</summary>
    public const string MarkerHeight = "markerHeight";

    /// <summary>A core's lava footprint, width and depth.</summary>
    public const string Lava = "lava";

    /// <summary>A core's lava height, in layers.</summary>
    public const string LavaHeight = "lavaHeight";

    /// <summary>Whether a core's lava is flush with its rim.</summary>
    public const string OpenTop = "openTop";

    /// <summary>How far a core's lava falls before it counts.</summary>
    public const string Leak = "leak";

    /// <summary>The way a spawn's players face on arriving, turned a quarter at a time.</summary>
    public const string Facing = "facing";

    /// <summary>A control point's pad, a square or a disc (<see cref="ControlPointShapes"/>).</summary>
    public const string Shape = "shape";

    /// <summary>What holding a control point pays, per second.</summary>
    public const string Points = "points";

    /// <summary>How long a control point is held alone to take it, as a PGM duration.</summary>
    public const string CaptureTime = "captureTime";

    /// <summary>How a control point is taken (<see cref="CaptureModes"/>).</summary>
    public const string CaptureMode = "captureMode";

    /// <summary>Every setting: the piece's own, then a switch per stamp (<see cref="StampSwitches"/>), each set with a
    /// flag, true for on.</summary>
    public static readonly string[] All =
        [Name, Color, Recipe, Materials, Height, MarkerHeight, Lava, LavaHeight, OpenTop, Leak, Facing, Shape, Points, CaptureTime, CaptureMode,
         .. StampSwitches.All];
}
