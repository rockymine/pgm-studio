using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Paint;

/// <summary>One block position a mask is asked about.</summary>
/// <param name="Cell">The column it stands in.</param>
/// <param name="Sample">The column its noise is read at.</param>
/// <param name="Top">The top course of the column's ground.</param>
/// <param name="Depth">How many courses it lies under that top.</param>
/// <param name="Slope">The ground's degrees, or null where nobody read them.</param>
/// <param name="There">The block standing at the position.</param>
/// <param name="Below">The block under the position.</param>
public readonly record struct MaskPosition((int X, int Z) Cell, (int X, int Z) Sample, int Top, int Depth = 0,
    int? Slope = null, (int Id, int Data) There = default, (int Id, int Data) Below = default);

/// <summary>Says yes or no for a block position: whether anything is laid there.</summary>
public abstract record Mask
{
    /// <summary>Whether the position may be laid on.</summary>
    public abstract bool Holds(in MaskPosition position);

    /// <summary>Whether every one of <paramref name="masks"/> holds, which an empty list does.</summary>
    public static bool AllHold(IReadOnlyList<Mask> masks, in MaskPosition position)
    {
        for (var index = 0; index < masks.Count; index++)
            if (!masks[index].Holds(in position)) return false;
        return true;
    }
}

/// <summary>Ground within a span of degrees.</summary>
/// <param name="Above">Steeper than this, or null for any.</param>
/// <param name="UpTo">At most this steep, or null for any.</param>
public sealed record SlopeMask(int? Above = null, int? UpTo = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        (Above is null || position.Slope > Above) && (UpTo is null || position.Slope <= UpTo);
}

/// <summary>Ground whose top course stands within a span of heights, both ends included.</summary>
/// <param name="From">The lowest course, or null for any.</param>
/// <param name="To">The highest course, or null for any.</param>
public sealed record HeightMask(int? From = null, int? To = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        (From is null || position.Top >= From) && (To is null || position.Top <= To);
}

/// <summary>The top courses of the ground.</summary>
/// <param name="Courses">How many of them.</param>
public sealed record DepthMask(int Courses) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => position.Depth < Courses;
}

/// <summary>A set of columns.</summary>
/// <param name="Cells">The columns that may be laid on.</param>
public sealed record CellsMask(IReadOnlySet<(int X, int Z)> Cells) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => Cells.Contains(position.Cell);
}

/// <summary>The blocks standing at a position or under it.</summary>
/// <param name="Blocks">The blocks that pass; one without data passes in every variant.</param>
/// <param name="Below">Whether the block under the position is asked.</param>
public sealed record BlockMask(IReadOnlyList<(int Id, int? Data)> Blocks, bool Below = false) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var (id, data) = Below ? position.Below : position.There;
        for (var index = 0; index < Blocks.Count; index++)
            if (Blocks[index].Id == id && (Blocks[index].Data ?? data) == data) return true;
        return false;
    }
}

/// <summary>Patches of value noise, blended at any point.</summary>
/// <param name="Cell">The width of a patch in blocks.</param>
/// <param name="Above">The share the noise must read above.</param>
/// <param name="Seed">The noise row.</param>
public sealed record NoiseMask(double Cell, double Above, int Seed = 1) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        ((Column)position.Sample).Centre is var centre && 0.5 + 0.5 * ValueNoise.Fractal(centre[0], centre[1], Cell, 2, Seed) > Above;
}

/// <summary>Patches of layered pattern noise.</summary>
/// <param name="Share">The share of the field's range that passes, from its top.</param>
/// <param name="Scale">The width of a patch in blocks.</param>
/// <param name="Seed">The field's seed.</param>
public sealed record PatchMask(double Share, int Scale, uint Seed) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        PatternNoise.Fbm(position.Sample.X, position.Sample.Z, Seed, Scale, 2) > 1 - Share;
}

/// <summary>Single columns drawn one by one.</summary>
/// <param name="Share">The share of columns that pass.</param>
/// <param name="Seed">The draw's seed.</param>
public sealed record DrawMask(double Share, uint Seed) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        PatternNoise.Unit(position.Sample.X, position.Sample.Z, Seed) < Share;
}
