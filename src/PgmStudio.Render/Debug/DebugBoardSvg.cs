namespace PgmStudio.Render.Debug;

/// <summary>A <see cref="DebugBoard"/> as an SVG, which scales.</summary>
public static class DebugBoardSvg
{
    public static string Render(DebugBoard board, DebugView view = default)
    {
        var painter = new DebugPainter(board, view == default ? DebugView.Full : view);
        var canvas = new DebugSvg(painter.Frame);
        painter.Paint(canvas);
        return canvas.Finish();
    }
}
