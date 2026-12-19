using System.Globalization;
using System.Text;

namespace PgmStudio.Geom.Render;

/// <summary>One numbered picture of a <see cref="DebugMosaic"/>: a board, how it is framed and the caption under it.</summary>
public sealed record DebugTile(DebugBoard Board, DebugView View, string Caption);

/// <summary>
/// Many debug boards in one SVG, each with a large red number on it and a caption below, so a reader can say
/// "on 7 the gap is too wide". The tiles are drawn at one width and flow left to right in rows, each row as
/// tall as its tallest tile. One legend under the whole mosaic names every colour the tiles use, so a tile
/// draws none of its own.
/// </summary>
public static class DebugMosaic
{
    private const int Gutter = 12;
    private const int CaptionMinHeight = 34;
    private const int CaptionLineHeight = 16;
    private const int CaptionTextOffset = 46;
    private const double CaptionCharWidth = 7.8;

    public static string Render(IReadOnlyList<DebugTile> tiles, int columns = 4, int tileWidth = 380, string title = "", string footnote = "")
    {
        columns = Math.Clamp(columns, 1, 12);
        // A tile left to pick its own scale takes the one that fills the tile's width, so its text keeps its size.
        var drawn = tiles.Select((tile, index) =>
        {
            var view = tile.View with { Legend = false, Rulers = false };
            if (view.CellPixels == 0)
            {
                var crop = DebugBoardSvg.CropOf(tile.Board, view);
                if (!crop.IsEmpty) view = view with { CellPixels = Math.Clamp((tileWidth - 14) / crop.Width, 2, 40) };
            }
            return (Tile: tile, Drawing: DebugBoardSvg.Draw(tile.Board, view, $"t{index}-"));
        }).ToList();

        var head = title.Length > 0 ? 34 : 0;
        var captionCharsPerLine = Math.Max(8, (int)((tileWidth - CaptionTextOffset - 8) / CaptionCharWidth));
        var captions = drawn.Select(entry => WrapCaption(entry.Tile.Caption, captionCharsPerLine)).ToList();
        var rows = new List<(int Top, int Height, int CaptionHeight)>();
        var top = head + Gutter;
        for (var first = 0; first < drawn.Count; first += columns)
        {
            var captionHeight = Math.Max(CaptionMinHeight,
                captions.Skip(first).Take(columns).Max(lines => lines.Count) * CaptionLineHeight + 12);
            var height = drawn.Skip(first).Take(columns)
                .Max(entry => (int)Math.Ceiling(entry.Drawing.Height * (double)tileWidth / entry.Drawing.Width)) + captionHeight;
            rows.Add((top, height, captionHeight));
            top += height + Gutter;
        }

        var legend = drawn.SelectMany(entry => entry.Drawing.Legend)
            .GroupBy(entry => entry.Text).Select(group => group.First()).ToList();
        var width = Gutter + columns * (tileWidth + Gutter);
        var legendTop = top + 4;
        var height2 = legendTop + legend.Count * 18 + (footnote.Length > 0 ? 24 : 0) + 8;

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height2}' viewBox='0 0 {width} {height2}' font-family='DejaVu Sans, Verdana, sans-serif'>");
        svg.Append("<rect width='100%' height='100%' fill='#e6e9ef'/>");
        if (title.Length > 0)
            svg.Append(CultureInfo.InvariantCulture, $"<text x='{Gutter}' y='26' font-size='20' font-weight='bold' fill='#111'>{Esc(title)}</text>");

        for (var index = 0; index < drawn.Count; index++)
        {
            var (tile, drawing) = drawn[index];
            var x = Gutter + index % columns * (tileWidth + Gutter);
            var row = rows[index / columns];
            var scaledHeight = (int)Math.Ceiling(drawing.Height * (double)tileWidth / drawing.Width);
            svg.Append(CultureInfo.InvariantCulture,
                $"<rect x='{x}' y='{row.Top}' width='{tileWidth}' height='{row.Height}' fill='#fff'/>");
            svg.Append(NestedAt(drawing, x, row.Top + row.CaptionHeight, tileWidth, scaledHeight));
            svg.Append(CultureInfo.InvariantCulture,
                $"<text x='{x + 8}' y='{row.Top + 28}' font-size='30' font-weight='bold' fill='#c0392b'>{index + 1}</text>");
            for (var line = 0; line < captions[index].Count; line++)
                svg.Append(CultureInfo.InvariantCulture,
                    $"<text x='{x + CaptionTextOffset}' y='{row.Top + 20 + line * CaptionLineHeight}' font-size='13' font-weight='bold' fill='#111'>{Esc(captions[index][line])}</text>");
        }

        var legendY = legendTop;
        foreach (var (color, text, hatch) in legend)
        {
            legendY += 18;
            svg.Append(CultureInfo.InvariantCulture,
                $"<rect x='{Gutter}' y='{legendY - 11}' width='14' height='12' fill='{color}' fill-opacity='{(hatch ? 0.4 : 1)}' stroke='{color}' stroke-width='1.5'/>");
            svg.Append(CultureInfo.InvariantCulture, $"<text x='{Gutter + 22}' y='{legendY}' font-size='12' fill='#111'>{Esc(text)}</text>");
        }
        if (footnote.Length > 0)
            svg.Append(CultureInfo.InvariantCulture, $"<text x='{Gutter}' y='{legendY + 22}' font-size='12' fill='#333'>{Esc(footnote)}</text>");

        svg.Append("</svg>");
        return svg.ToString();
    }

    /// <summary>The drawing placed at a position and scaled to a width: its own outer size attributes become the
    /// placement, and its viewBox does the scaling.</summary>
    private static string NestedAt(DebugDrawing drawing, int x, int y, int width, int height)
    {
        var own = string.Create(CultureInfo.InvariantCulture, $"width='{drawing.Width}' height='{drawing.Height}'");
        var placed = string.Create(CultureInfo.InvariantCulture, $"x='{x}' y='{y}' width='{width}' height='{height}'");
        var at = drawing.Svg.IndexOf(own, StringComparison.Ordinal);
        return drawing.Svg[..at] + placed + drawing.Svg[(at + own.Length)..];
    }

    /// <summary>The caption broken into lines of at most <paramref name="maxChars"/> characters, at spaces where it can and inside a word where it must.</summary>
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

    private static string Esc(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("'", "&apos;");
}
