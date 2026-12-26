using PgmStudio.Render.Image;


namespace PgmStudio.Render.Debug;

/// <summary>One numbered picture of a <see cref="DebugMosaic"/> and its caption.</summary>
public abstract record DebugTile(string Caption);

/// <summary>A debug board as a tile, and how it is framed.</summary>
public sealed record DebugBoardTile(DebugBoard Board, DebugView View, string Caption) : DebugTile(Caption);

/// <summary>A picture drawn elsewhere as a tile, such as an eye scene.</summary>
public sealed record DebugImageTile(byte[] Png, string Caption) : DebugTile(Caption);

/// <summary>Many numbered debug boards and images in one picture, with a caption below each and one legend below all.</summary>
public static class DebugMosaic
{
    private const int Gutter = 12;
    private const int CaptionMinHeight = 34;
    private const int CaptionLineHeight = 16;
    private const int NumberDigitWidth = 18;
    private const double CaptionSize = 13, FootnoteSize = 12;
    private const int LegendColumnExtra = 44;
    private const string Paper = "#e6e9ef";

    /// <summary>The mosaic as an SVG.</summary>
    public static string Render(IReadOnlyList<DebugTile> tiles, int columns = 4, int tileWidth = 380, string title = "", string footnote = "")
    {
        var layout = new Layout(tiles, columns, tileWidth, title, footnote, DebugSvg.WidthAt);
        var canvas = new DebugSvg(layout.Frame, Paper);
        layout.Paint(canvas);
        return canvas.Finish();
    }

    /// <summary>The mosaic as a PNG, no side longer than <see cref="DebugBoardPng.LongestSide"/>.</summary>
    public static byte[] Png(IReadOnlyList<DebugTile> tiles, int columns = 4, int tileWidth = 380, string title = "", string footnote = "",
        int footnoteMost = int.MaxValue, string overflow = "")
    {
        var layout = new Layout(tiles, columns, tileWidth, title, footnote, DebugPixels.WidthAt, footnoteMost, overflow);
        for (var longest = Longest(layout); longest > DebugBoardPng.LongestSide && tileWidth > NarrowestTile; longest = Longest(layout))
        {
            tileWidth = Math.Max(NarrowestTile, (int)(tileWidth * (double)DebugBoardPng.LongestSide / longest) - 1);
            layout = new Layout(tiles, columns, tileWidth, title, footnote, DebugPixels.WidthAt, footnoteMost, overflow);
        }
        var canvas = new DebugPixels(layout.Frame, Paper);
        layout.Paint(canvas);
        return canvas.Finish();
    }

    private const int NarrowestTile = 60;

    private static int Longest(Layout layout) => Math.Max(layout.Frame.Width, layout.Frame.Height);

    private readonly record struct Drawing(DebugFrame Frame, IReadOnlyList<DebugKey> Legend, Action<DebugCanvas, int, int, int, int> Paint)
    {
        public static Drawing Of(DebugTile tile, int tileWidth)
        {
            if (tile is DebugImageTile { Png: var png })
            {
                var image = PngReader.Decode(png);
                return new Drawing(new DebugFrame(0, 0, image.Width, image.Height), [],
                    (canvas, left, top, width, height) => canvas.Image(left, top, width, height, png));
            }
            var (board, stated, _) = (DebugBoardTile)tile;
            var view = stated with { Legend = false, Rulers = false };
            if (view.CellPixels == 0 && DebugPainter.CropOf(board, view) is { IsEmpty: false } crop)
                view = view with { CellPixels = Math.Clamp((tileWidth - 14) / crop.Width, 2, 40) };
            var painter = new DebugPainter(board, view);
            return new Drawing(painter.Frame, painter.Legend,
                (canvas, left, top, width, height) => canvas.Nested(left, top, width, height, painter.Frame, painter.Paint));
        }
    }

    private sealed class Layout
    {
        private readonly IReadOnlyList<DebugTile> tiles;
        private readonly List<Drawing> drawings;
        private readonly int columns, tileWidth, legendTop, captionLeft, legendRows, legendColumnWidth;
        private readonly string title;
        private readonly List<string> footnoteLines;
        private readonly List<List<string>> captions;
        private readonly List<(int Top, int Height, int CaptionHeight)> rows = [];
        private readonly List<DebugKey> legend;

        public Layout(IReadOnlyList<DebugTile> tiles, int columns, int tileWidth, string title, string footnote, Func<double, double> characterWidth,
            int footnoteMost = int.MaxValue, string overflow = "")
        {
            (this.tiles, this.tileWidth, this.title) = (tiles, tileWidth, title);
            this.columns = columns = Math.Clamp(columns, 1, 12);
            drawings = [.. tiles.Select(tile => Drawing.Of(tile, tileWidth))];

            captionLeft = 28 + $"{tiles.Count}".Length * NumberDigitWidth;
            var captionCharsPerLine = Math.Max(8, (int)((tileWidth - captionLeft - 8) / characterWidth(CaptionSize)));
            captions = [.. tiles.Select(tile => WrapCaption(tile.Caption, captionCharsPerLine))];
            var top = (title.Length > 0 ? 34 : 0) + Gutter;
            for (var first = 0; first < drawings.Count; first += columns)
            {
                var captionHeight = Math.Max(CaptionMinHeight,
                    captions.Skip(first).Take(columns).Max(lines => lines.Count) * CaptionLineHeight + 12);
                var height = drawings.Skip(first).Take(columns).Max(HeightOf) + captionHeight;
                rows.Add((top, height, captionHeight));
                top += height + Gutter;
            }

            legend = [.. drawings.SelectMany(drawing => drawing.Legend).GroupBy(entry => entry.Text).Select(group => group.First())];
            legendTop = top + 4;
            var sheetWidth = Gutter + columns * (tileWidth + Gutter);
            var footnoteChars = Math.Max(8, (int)((sheetWidth - 2 * Gutter) / characterWidth(FootnoteSize)));
            footnoteLines = footnote.Length == 0 ? [] : [.. footnote.Split('\n').SelectMany(line => WrapCaption(line, footnoteChars))];
            if (footnoteLines.Count > footnoteMost) footnoteLines = [.. footnoteLines.Take(footnoteMost - 1), overflow];
            var longestText = legend.Count == 0 ? 0 : legend.Max(entry => entry.Text.Length);
            legendColumnWidth = (int)Math.Ceiling(longestText * characterWidth(DebugPainter.LegendTextSize)) + LegendColumnExtra;
            var legendColumns = Math.Max(1, (sheetWidth - Gutter) / legendColumnWidth);
            legendRows = (legend.Count + legendColumns - 1) / legendColumns;
            Frame = new DebugFrame(0, 0, sheetWidth,
                legendTop + legendRows * DebugPainter.LegendRowHeight + (footnoteLines.Count > 0 ? 8 + footnoteLines.Count * 16 : 0) + 8);
        }

        public DebugFrame Frame { get; }

        private int HeightOf(Drawing drawing) => (int)Math.Ceiling(drawing.Frame.Height * (double)tileWidth / drawing.Frame.Width);

        public void Paint(DebugCanvas canvas)
        {
            if (title.Length > 0) canvas.Text(Gutter, 26, title, new DebugInk("#111", 20));
            for (var index = 0; index < tiles.Count; index++)
            {
                var left = Gutter + index % columns * (tileWidth + Gutter);
                var (top, height, captionHeight) = rows[index / columns];
                canvas.Fill(left, top, tileWidth, height, "#fff");
                drawings[index].Paint(canvas, left, top + captionHeight, tileWidth, HeightOf(drawings[index]));
                canvas.Text(left + 8, top + 28, $"{index + 1}", new DebugInk("#c0392b", 30));
                for (var line = 0; line < captions[index].Count; line++)
                    canvas.Text(left + captionLeft, top + 20 + line * CaptionLineHeight, captions[index][line], new DebugInk("#111", CaptionSize));
            }
            foreach (var (index, column) in legend.Chunk(Math.Max(1, legendRows)).Index())
                DebugPainter.DrawLegend(canvas, column, Gutter + index * legendColumnWidth, legendTop + 17);
            foreach (var (line, text) in footnoteLines.Index())
                canvas.Text(Gutter, legendTop + legendRows * DebugPainter.LegendRowHeight + 22 + line * 16, text,
                    new DebugInk("#333", FootnoteSize, Bold: false));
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
