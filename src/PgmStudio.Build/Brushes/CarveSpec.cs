using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Build.Brushes;

/// <summary>Which carve a <see cref="CarveSpec"/> cuts.</summary>
public enum CarveOp
{
    /// <summary>A passage along a line.</summary>
    Tunnel,

    /// <summary>A domed hall under an area.</summary>
    Chamber,

    /// <summary>A well from a floor up to the sky.</summary>
    Shaft,
}

/// <summary>What a tunnel's passage is cut with.</summary>
public enum CarveBrush
{
    /// <summary>A smooth tube round an axis over the floor.</summary>
    Tube,

    /// <summary>Boulders of air stamped along the line, their bottoms on the floor.</summary>
    Boulder,
}

/// <summary>One outline a carve is cut along.</summary>
/// <param name="Drawn">The outline as its author drew it.</param>
/// <param name="Images">The images it is cut on, 0 for the drawn one.</param>
public sealed record CarveArea(MaskArea Drawn, IReadOnlyList<int> Images);

/// <summary>The ground a carve is cut out of.</summary>
/// <param name="Top">A column's first course of air over ground, or null.</param>
public sealed record CarveGround(Func<int, int, int?> Top)
{
    /// <summary>The first course of air over the ground a point stands on, or null without ground.</summary>
    public int? TopAt(double x, double z) => Column.Holding(x, z) is var (columnX, columnZ) ? Top(columnX, columnZ) : null;
}

/// <summary>One carve cut into the built ground; a number left null takes <see cref="CarveDefaults"/>.</summary>
public sealed record CarveSpec
{
    /// <summary>What it cuts.</summary>
    public CarveOp Op { get; init; } = CarveOp.Tunnel;

    /// <summary>Where it cuts, a tunnel's line with the floor its points state.</summary>
    public IReadOnlyList<CarveArea> Areas { get; init; } = [];

    /// <summary>The floor of a chamber or a shaft, as a world y.</summary>
    public double? Floor { get; init; }

    /// <summary>How high a chamber's dome stands at its middle.</summary>
    public double? Height { get; init; }

    /// <summary>The fewest blocks of roof; a tunnel with less is cut open to the sky.</summary>
    public double? Cover { get; init; }

    /// <summary>The blocks at both ends of a tunnel without a roof.</summary>
    public double? Mouth { get; init; }

    /// <summary>How far a tunnel's floor dips at the middle of its run.</summary>
    public double? Sag { get; init; }

    /// <summary>How far a tunnel weaves to either side of its line, in blocks.</summary>
    public double? Weave { get; init; }

    /// <summary>The wavelengths of the weave, in blocks.</summary>
    public IReadOnlyList<double>? WeaveWaves { get; init; }

    /// <summary>How far a tunnel's floor rises and falls along its run, in blocks.</summary>
    public double? Undulation { get; init; }

    /// <summary>The steepest a tunnel's floor runs, in blocks per block.</summary>
    public double? MaxClimb { get; init; }

    /// <summary>What a tunnel's passage is cut with.</summary>
    public CarveBrush Brush { get; init; } = CarveBrush.Boulder;

    /// <summary>Whether each end lies level, over <see cref="Mouth"/> or <see cref="CarveDefaults.LevelRun"/>.</summary>
    public bool LevelMouths { get; init; }

    /// <summary>How much a tunnel's width breathes along its run, as a share of it.</summary>
    public double? Wander { get; init; }

    /// <summary>How rough a chamber's wall is, as a share of its radius.</summary>
    public double? Jag { get; init; }

    /// <summary>Whether a shaft carries a ladder up one wall.</summary>
    public bool Ladder { get; init; } = true;

    /// <summary>Whether the cave gets gravel, stalactites and ore.</summary>
    public bool Dress { get; init; } = true;

    /// <summary>What every draw of the carve is hashed from.</summary>
    public int Seed { get; init; } = 1;
}

/// <summary>What a carve reads where its document states nothing.</summary>
public static class CarveDefaults
{
    /// <summary>The blocks of roof kept over a carve.</summary>
    public const double Cover = 3;

    /// <summary>The blocks at each end of a tunnel cut open to the sky.</summary>
    public const double Mouth = 0;

    /// <summary>The blocks at each end that <c>LevelMouths</c> lays level, where no mouth above 0 is stated.</summary>
    public const double LevelRun = 4;

    /// <summary>How much a tunnel's width breathes, as a share.</summary>
    public const double TunnelWander = 0.2;

    /// <summary>How far over its floor a tube's axis runs, as a share of its radius.</summary>
    public const double TunnelLift = 0.45;

    /// <summary>How high a chamber's dome stands.</summary>
    public const double ChamberHeight = 6;

    /// <summary>How rough a chamber's wall is, as a share.</summary>
    public const double ChamberJag = 0.15;

    /// <summary>The wavelength of a tunnel's undulation, in blocks.</summary>
    public const double UndulationWave = 17;

    /// <summary>The blocks from an end where weave and undulation begin, and where they are whole.</summary>
    public const double FadeFrom = 3, FadeTo = 11;

    /// <summary>The blocks between two samples of a tunnel's weave and floor.</summary>
    public const double RunStep = 0.5;

    /// <summary>How far under the lowest ground of its area a shaft reaches.</summary>
    public const double ShaftDepth = 16;
}
