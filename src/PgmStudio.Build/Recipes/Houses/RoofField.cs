using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>A roof as a height for every column it covers, falling on past the walls by at most <see cref="MaxEaveDrop"/>.</summary>
public sealed class RoofField
{
    /// <summary>How far below the course over the wall line the surface may fall, in blocks.</summary>
    public const int MaxEaveDrop = 2;

    private readonly int overhang, pitch;

    /// <param name="form">Which roof this is.</param>
    /// <param name="walls">The columns of the building it stands on, walls included.</param>
    /// <param name="overhang">How far past the walls the roof reaches, in blocks.</param>
    /// <param name="baseY">The course it stands at over the wall line.</param>
    /// <param name="pitch">Rise per block inward, in courses or half courses.</param>
    /// <param name="front">The wall a shed or a steep slope faces.</param>
    /// <param name="inHalves">Whether the roof climbs in half blocks.</param>
    /// <param name="ridgeAlongX">Whether the ridge runs along x; null for the longer side.</param>
    public RoofField(
        RoofForm form, ColumnRect walls, int overhang, int baseY, int pitch, Side front, bool inHalves = false,
        bool? ridgeAlongX = null)
    {
        (Form, Walls, BaseY, Front, InHalves) = (form, walls, baseY, front, inHalves);
        (this.overhang, this.pitch) = (Math.Max(0, overhang), Math.Max(1, pitch));
        RidgeAlongX = ridgeAlongX ?? walls.Depth <= walls.Width;
        Plan = walls.Grown(this.overhang);
        var crowns = Plan.Cells().Select(at => At(at).Crown).ToList();
        (Trough, Peak) = (crowns.Min(), crowns.Max());
    }

    /// <summary>Which roof this is.</summary>
    public RoofForm Form { get; }

    /// <summary>The columns of the building it stands on.</summary>
    public ColumnRect Walls { get; }

    /// <summary>The course the roof stands at over the wall line.</summary>
    public int BaseY { get; }

    /// <summary>The wall a shed falls to and a saltbox turns its steep side toward.</summary>
    public Side Front { get; }

    /// <summary>Whether the roof climbs in half blocks.</summary>
    public bool InHalves { get; }

    /// <summary>The columns the roof is drawn over: the walls and the overhang on every side.</summary>
    public ColumnRect Plan { get; }

    /// <summary>Whether the ridge runs along x, so the slopes are taken across z.</summary>
    public bool RidgeAlongX { get; }

    /// <summary>The way its ridge runs, as a log is laid along it.</summary>
    public int RidgeRun => RidgeAlongX ? GridBoundary.RunAlongX : GridBoundary.RunAlongZ;

    /// <summary>The two sides the slopes come down to.</summary>
    internal IReadOnlyList<Side> AcrossRidge => RidgeAlongX ? [Side.North, Side.South] : [Side.West, Side.East];

    /// <summary>The two sides the ridge runs out to.</summary>
    internal IReadOnlyList<Side> AlongRidge => RidgeAlongX ? [Side.West, Side.East] : [Side.North, Side.South];

    /// <summary>The rise per block inward, in half blocks.</summary>
    internal int Step => InHalves ? pitch : 2 * pitch;

    /// <summary>Whether a saltbox's steep slope is the one on the high side.</summary>
    internal bool SteepIsHigh => AcrossRidge.Contains(Front) ? Front.Positive() : !Front.AlongRunsRight(reflected: false);

    /// <summary>The highest course any of the roof's columns tops out at.</summary>
    public int Peak { get; }

    /// <summary>The lowest course any of the roof's columns tops out at.</summary>
    public int Trough { get; }

    /// <summary>The same roof standing <paramref name="courses"/> higher.</summary>
    public RoofField Raised(int courses) => new(Form, Walls, overhang, BaseY + courses, pitch, Front, InHalves, RidgeAlongX);

    /// <summary>The roof at one column, inside its <see cref="Plan"/> or out of it.</summary>
    public RoofSpot At(Column at) => new(this, at);
}
