using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>The columns the sky marker of a goal takes.</summary>
/// <param name="Middle">The column its frame stands on.</param>
/// <param name="Width">Its columns along x.</param>
/// <param name="Depth">Its columns along z.</param>
public readonly record struct MarkerSeat(Column Middle, int Width = MarkerSeat.Size, int Depth = MarkerSeat.Size)
{
    /// <summary>The side of a marker, and its height.</summary>
    public const int Size = 3;

    /// <summary>The marker over <paramref name="footprint"/>, the image of the marker over whichever of <paramref name="goals"/> comes first among its images.</summary>
    public static MarkerSeat Over(Fold fold, ColumnRect footprint, IEnumerable<ColumnRect> goals)
    {
        if (Enumerable.Range(1, fold.Order - 1).Any(k => fold.Carries(footprint, footprint, k)))
        {
            var marker = footprint.Middle(Centring(footprint.Width), Centring(footprint.Depth));
            return new(fold.Middle(marker, 0), marker.Width, marker.Depth);
        }
        var image = goals.SelectMany(goal => Enumerable.Range(0, fold.Order).Where(k => fold.Carries(goal, footprint, k))).First();
        return new(fold.Middle(footprint, image));
    }

    private static int Centring(int side) => side % 2 == 0 ? Size + 1 : Size;
}
