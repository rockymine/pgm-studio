using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>The columns the sky marker of a goal takes.</summary>
/// <param name="Middle">The column its frame stands on.</param>
/// <param name="Width">Its columns along x.</param>
/// <param name="Depth">Its columns along z.</param>
public readonly record struct MarkerSeat(Column Middle, int Width = MarkerSeat.Size, int Depth = MarkerSeat.Size)
{
    /// <summary>The height of a marker, and its side over a footprint with an odd side.</summary>
    public const int Size = 3;

    /// <summary>The marker on the middle of <paramref name="footprint"/>, one wider than <see cref="Size"/> along an even side.</summary>
    public static MarkerSeat Over(ColumnRect footprint)
    {
        var marker = footprint.Middle(Centring(footprint.Width), Centring(footprint.Depth));
        return new(marker.Centre, marker.Width, marker.Depth);
    }

    private static int Centring(int side) => side % 2 == 0 ? Size + 1 : Size;
}
