using PgmStudio.Geom;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>The size of a box seen from the side it docks by, in cells.</summary>
/// <param name="Along">Its length along that side.</param>
/// <param name="Depth">Its depth away from it.</param>
public readonly record struct BoxSize(int Along, int Depth)
{
    /// <summary>The cells it covers.</summary>
    public int Area => Along * Depth;

    /// <summary>The size of <paramref name="rect"/> seen from <paramref name="side"/>.</summary>
    public static BoxSize Of(ColumnRect rect, Side side) =>
        side is Side.West or Side.East ? new(rect.Depth, rect.Width) : new(rect.Width, rect.Depth);

    /// <summary>The rectangle at the origin that has this size seen from <paramref name="side"/>.</summary>
    public ColumnRect Rect(Side side) =>
        side is Side.West or Side.East ? ColumnRect.FromSize(0, 0, Depth, Along) : ColumnRect.FromSize(0, 0, Along, Depth);
}
