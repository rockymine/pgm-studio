namespace PgmStudio.Render.Debug;

/// <summary>A <see cref="DebugBoard"/> as a PNG, for a reader that opens images and no SVG.</summary>
public static class DebugBoardPng
{
    /// <summary>The longest side of a picture in pixels, whatever size of block is asked for.</summary>
    public const int LongestSide = 4096;

    public static byte[] Render(DebugBoard board, DebugView view = default)
    {
        if (view == default) view = DebugView.Full;
        var painter = new DebugPainter(board, view);
        if (Math.Max(painter.Frame.Width, painter.Frame.Height) > LongestSide)
            painter = new DebugPainter(board, view with { CellPixels = painter.CellWithin(LongestSide) });
        var canvas = new DebugPixels(painter.Frame);
        painter.Paint(canvas);
        return canvas.Finish();
    }
}
