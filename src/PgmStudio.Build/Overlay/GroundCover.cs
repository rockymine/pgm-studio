using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Overlay;

/// <summary>What one piece lays over the ground, column by column.</summary>
/// <param name="Piece">The piece, replacing the ground or yielding to it.</param>
/// <param name="Cells">The columns of its shape, in the order they are laid.</param>
/// <param name="Ground">The first air course over each column of its ground.</param>
/// <param name="Entries">What it may lay, the first whose masks all hold.</param>
/// <param name="Part">The part its blocks belong to, or null.</param>
public sealed record GroundCover(Piece Piece, IEnumerable<Column> Cells, IReadOnlyDictionary<Column, int> Ground,
    IReadOnlyList<CoverEntry> Entries, string? Part = null)
{
    /// <summary>Where it may lie at all, asked before its entries.</summary>
    public IReadOnlyList<Mask> Masks { get; init; } = [];
}

/// <summary>One thing a cover lays, and where.</summary>
/// <param name="Masks">Where it is the one laid, asked at its first course.</param>
/// <param name="Material">The blocks it lays at a position, outward from the ground.</param>
public sealed record CoverEntry(IReadOnlyList<Mask> Masks, Func<MaskPosition, IReadOnlyList<BlockState>> Material)
{
    /// <summary>What each course needs; it ends before the first without.</summary>
    public IReadOnlyList<Mask> Carried { get; init; } = [];

    /// <summary>Whether it is left out where one of its courses finds no place.</summary>
    public bool Whole { get; init; }
}
