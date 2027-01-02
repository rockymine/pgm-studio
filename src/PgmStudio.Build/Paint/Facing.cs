using PgmStudio.Build.Masks;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>Which way the compass sides of a mask point in a column of painted ground.</summary>
public static class Facing
{
    /// <summary>The turn of a column's image, by half across the middle.</summary>
    /// <param name="around">The record that names the shape of a column, and the drawn half of the map.</param>
    /// <param name="images">The frame of each image, or null for none.</param>
    /// <param name="cell">The column.</param>
    /// <param name="painted">The image it is painted on.</param>
    public static Turn Of(MaskSurroundings around, IReadOnlyList<Frame>? images, Column cell, int painted)
    {
        if (images is null) return Turn.None;
        var turn = images[painted].Turn;
        if (images.Count < 2 || around.Record is not { } record || ShapeAt(record, cell) is not { Image: 0 } shape) return turn;
        var drawn = around.SampleOf(cell.X, cell.Z);
        return ShapeAt(record, drawn) == shape ? Across(images, drawn, cell, turn) : turn;
    }

    /// <summary>The turn of the image that carries <paramref name="drawn"/> onto <paramref name="cell"/>.</summary>
    /// <param name="images">The frame of each image.</param>
    /// <param name="drawn">The column on the drawn half.</param>
    /// <param name="cell">The column asked about.</param>
    /// <param name="otherwise">The turn where no image does.</param>
    public static Turn Across(IReadOnlyList<Frame> images, Column drawn, Column cell, Turn otherwise)
    {
        foreach (var image in images)
            if (image.ToMap(drawn) == cell) return image.Turn;
        return otherwise;
    }

    private static PieceId? ShapeAt(WorldProvenance record, Column cell) =>
        record.StackAt(cell.X, cell.Z).Select(held => (PieceId?)held.Piece).LastOrDefault(piece => piece?.Kind == PieceKinds.Shape);
}
