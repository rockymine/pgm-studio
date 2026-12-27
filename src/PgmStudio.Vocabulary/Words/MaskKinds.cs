namespace PgmStudio.Vocabulary;

/// <summary>What a mask of a paint rule asks of a block; the word decides which of its fields are read.</summary>
public static class MaskKinds
{
    /// <summary>How far down the ground the block lies, the top one being 1.</summary>
    public const string Depth = "depth";

    /// <summary>The y of the block.</summary>
    public const string Height = "height";

    /// <summary>The steepness of the ground's top, in degrees.</summary>
    public const string Slope = "slope";

    /// <summary>Which block stands there or near it, or whose.</summary>
    public const string Blocks = "blocks";

    /// <summary>A number from 0 to 1 drawn once for each cell.</summary>
    public const string Cell = "cell";

    /// <summary>How far the block lies from the seam between two cells, in blocks.</summary>
    public const string Voronoi = "voronoi";

    /// <summary>Layered noise from 0 to 1.</summary>
    public const string Noise = "noise";

    /// <summary>Noise in round lumps, from 0 to 1.</summary>
    public const string Turbulence = "turbulence";

    /// <summary>Noise in thin ridges, from 0 to 1.</summary>
    public const string Electric = "electric";

    /// <summary>Squares of two kinds, 0 and 1.</summary>
    public const string Checker = "checker";

    /// <summary>Where the block lies across a turned stripe period, from 0 to 1.</summary>
    public const string Stripes = "stripes";

    /// <summary>The kinds that read a repeating grid.</summary>
    public static readonly string[] Grids = [Checker, Stripes];

    /// <summary>The kinds that read a field of cells.</summary>
    public static readonly string[] Cells = [Cell, Voronoi];

    /// <summary>The kinds that read a noise.</summary>
    public static readonly string[] Noises = [Noise, Turbulence, Electric];

    /// <summary>Every kind.</summary>
    public static readonly string[] All = [Depth, Height, Slope, Blocks, .. Cells, .. Noises, .. Grids];
}
