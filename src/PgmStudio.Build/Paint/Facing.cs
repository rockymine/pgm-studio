using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>Which way the compass sides of a mask point in a column of painted ground.</summary>
public static class Facing
{
    /// <summary>The turn of a column's image, also for the other halves of a shape drawn once.</summary>
    /// <param name="record">The record that names the shape of a column, or null.</param>
    /// <param name="images">The frame of each image, or null for none.</param>
    /// <param name="cell">The column.</param>
    /// <param name="painted">The image it is painted on.</param>
    public static Turn Of(WorldProvenance? record, IReadOnlyList<Frame>? images, Column cell, int painted)
    {
        if (images is null) return Turn.None;
        if (painted != 0 || images.Count < 2 || record is null || ShapeAt(record, cell) is not { Image: 0 } shape) return images[painted].Turn;
        var (first, turn) = (cell, Turn.None);
        foreach (var image in images.Skip(1))
        {
            var drawn = image.Inverse().ToMap(cell);
            if (drawn.CompareTo(first) < 0 && ShapeAt(record, drawn) == shape) (first, turn) = (drawn, image.Turn);
        }
        return turn;
    }

    private static PieceId? ShapeAt(WorldProvenance record, Column cell) =>
        record.StackAt(cell.X, cell.Z).Select(held => (PieceId?)held.Piece).LastOrDefault(piece => piece?.Kind == PieceKinds.Shape);
}
