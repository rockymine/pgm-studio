namespace PgmStudio.Render.Debug;

/// <summary>One numbered picture of a <see cref="DebugMosaic"/>: a board, how it is framed and the caption under it.</summary>
public sealed record DebugTile(DebugBoard Board, DebugView View, string Caption);

/// <summary>Many numbered debug boards in one picture, with a caption below each and one legend below all.</summary>
public static class DebugMosaic
{
    private const int Gutter = 12;
    private const int CaptionMinHeight = 34;
    private const int CaptionLineHeight = 16;
    private const int CaptionTextOffset = 46;
    private const double CaptionSize = 13;
    private const string Paper = "#e6e9ef";

    /// <summary>The mosaic as an SVG.</summary>
    public static string Render(IReadOnlyList<DebugTile> tiles, int columns = 4, int tileWidth = 380, string title = "", string footnote = "")
    {
        var layout = new Layout(tiles, columns, tileWidth, title, footnote, DebugSvg.WidthAt(CaptionSize));
        var canvas = new DebugSvg(layout.Frame, Paper);
        layout.Paint(canvas);
        return canvas.Finish();
    }

    /// <summary>The mosaic as a PNG, no side longer than <see cref="DebugBoardPng.LongestSide"/>.</summary>
    public static byte[] Png(IReadOnlyList<DebugTile> tiles, int columns = 4, int tileWidth = 380, string title = "", string footnote = "")
    {
        var layout = new Layout(tiles, columns, tileWidth, title, footnote, DebugPixels.WidthAt(CaptionSize));
        for (var longest = Longest(layout); longest > DebugBoardPng.LongestSide && tileWidth > NarrowestTile; longest = Longest(layout))
        {
            tileWidth = Math.Max(NarrowestTile, (int)(tileWidth * (double)DebugBoardPng.LongestSide / longest) - 1);
            layout = new Layout(tiles, columns, tileWidth, title, footnote, DebugPixels.WidthAt(CaptionSize));
        }
        var canvas = new DebugPixels(layout.Frame, Paper);
        layout.Paint(canvas);
        return canvas.Finish();
    }

    private const int NarrowestTile = 60;

    private static int Longest(Layout layout) => Math.Max(layout.Frame.Width, layout.Frame.Height);

    private sealed class Layout
    {
        private readonly IReadOnlyList<DebugTile> tiles;
        private readonly List<DebugPainter> painters;
        private readonly int columns, tileWidth, legendTop;
        private readonly string title, footnote;
        private readonly List<List<string>> captions;
        private readonly List<(int Top, int Height, int CaptionHeight)> rows = [];
        private readonly List<DebugKey> legend;

        public Layout(IReadOnlyList<DebugTile> tiles, int columns, int tileWidth, string title, string footnote, double characterWidth)
        {
            (this.tiles, this.tileWidth, this.title, this.footnote) = (tiles, tileWidth, title, footnote);
            this.columns = columns = Math.Clamp(columns, 1, 12);
            painters = [.. tiles.Select(tile =>
            {
                var view = tile.View with { Legend = false, Rulers = false };
                if (view.CellPixels == 0 && DebugPainter.CropOf(tile.Board, view) is { IsEmpty: false } crop)
                    view = view with { CellPixels = Math.Clamp((tileWidth - 14) / crop.Width, 2, 40) };
                return new DebugPainter(tile.Board, view);
            })];

            var captionCharsPerLine = Math.Max(8, (int)((tileWidth - CaptionTextOffset - 8) / characterWidth));
            captions = [.. tiles.Select(tile => WrapCaption(tile.Caption, captionCharsPerLine))];
            var top = (title.Length > 0 ? 34 : 0) + Gutter;
            for (var first = 0; first < painters.Count; first += columns)
            {
                var captionHeight = Math.Max(CaptionMinHeight,
                    captions.Skip(first).Take(columns).Max(lines => lines.Count) * CaptionLineHeight + 12);
                var height = painters.Skip(first).Take(columns).Max(HeightOf) + captionHeight;
                rows.Add((top, height, captionHeight));
                top += height + Gutter;
            }

            legend = [.. painters.SelectMany(painter => painter.Legend).GroupBy(entry => entry.Text).Select(group => group.First())];
            legendTop = top + 4;
            Frame = new DebugFrame(0, 0, Gutter + columns * (tileWidth + Gutter),
                legendTop + legend.Count * 18 + (footnote.Length > 0 ? 24 : 0) + 8);
        }

        public DebugFrame Frame { get; }

        private int HeightOf(DebugPainter painter) => (int)Math.Ceiling(painter.Frame.Height * (double)tileWidth / painter.Frame.Width);

        public void Paint(DebugCanvas canvas)
        {
            if (title.Length > 0) canvas.Text(Gutter, 26, title, new DebugInk("#111", 20));
            for (var index = 0; index < tiles.Count; index++)
            {
                var x = Gutter + index % columns * (tileWidth + Gutter);
                var (top, height, captionHeight) = rows[index / columns];
                canvas.Fill(x, top, tileWidth, height, "#fff");
                canvas.Nested(x, top + captionHeight, tileWidth, HeightOf(painters[index]), painters[index].Frame, painters[index].Paint);
                canvas.Text(x + 8, top + 28, $"{index + 1}", new DebugInk("#c0392b", 30));
                for (var line = 0; line < captions[index].Count; line++)
                    canvas.Text(x + CaptionTextOffset, top + 20 + line * CaptionLineHeight, captions[index][line], new DebugInk("#111", CaptionSize));
            }
            DebugPainter.DrawLegend(canvas, legend, Gutter, legendTop + 17);
            if (footnote.Length > 0)
                canvas.Text(Gutter, legendTop + legend.Count * 18 + 22, footnote, new DebugInk("#333", 12, Bold: false));
        }
    }

    /// <summary>The caption broken into lines of at most <paramref name="maxChars"/> characters, splitting inside a word only when it must.</summary>
    public static List<string> WrapCaption(string caption, int maxChars)
    {
        var lines = new List<string>();
        var current = "";
        foreach (var word in caption.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var rest = word;
            while (rest.Length > maxChars)
            {
                if (current.Length > 0) { lines.Add(current); current = ""; }
                lines.Add(rest[..maxChars]);
                rest = rest[maxChars..];
            }
            if (current.Length == 0) current = rest;
            else if (current.Length + 1 + rest.Length <= maxChars) current += " " + rest;
            else { lines.Add(current); current = rest; }
        }
        if (current.Length > 0 || lines.Count == 0) lines.Add(current);
        return lines;
    }
}
