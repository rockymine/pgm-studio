using System.Globalization;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;

namespace PgmStudio.Render.Debug;

/// <summary>A debug picture as an image, its text set in <see cref="PixelFont"/>.</summary>
internal sealed class DebugPixels : DebugCanvas
{
    private const double SizePerCell = 7;

    private const int RoofColor = 0x7b2fa8;

    private readonly int width, height;
    private readonly byte[] pixels;
    private int moveX, moveY;
    private (int MinX, int MinY, int MaxX, int MaxY) clip;

    public DebugPixels(DebugFrame frame, string paper = "#ffffff")
    {
        (width, height) = (frame.Width, frame.Height);
        pixels = new byte[width * height * 3];
        (moveX, moveY) = (-frame.Left, -frame.Top);
        clip = (0, 0, width, height);
        Fill(frame.Left, frame.Top, frame.Width, frame.Height, paper);
    }

    public byte[] Finish() => PngWriter.Encode(width, height, pixels);

    public override void Shifted(int down, Action draw)
    {
        moveY += down;
        draw();
        moveY -= down;
    }

    public override void Clipped(int x, int y, int width, int height, Action draw)
    {
        var before = clip;
        clip = (Math.Max(clip.MinX, x + moveX), Math.Max(clip.MinY, y + moveY),
            Math.Min(clip.MaxX, x + moveX + width), Math.Min(clip.MaxY, y + moveY + height));
        draw();
        clip = before;
    }

    public override void Crisp(Action draw) => draw();

    public override void Fill(double x, double y, double width, double height, string color, double opacity = 1) =>
        Cover(x + moveX, y + moveY, x + moveX + width, y + moveY + height, Packed(color), opacity);

    private void Cover(double minX, double minY, double maxX, double maxY, int rgb, double opacity)
    {
        for (var row = Math.Max(clip.MinY, (int)Math.Floor(minY)); row < Math.Min(clip.MaxY, maxY); row++)
        {
            var down = Math.Min(row + 1, maxY) - Math.Max(row, minY);
            for (var column = Math.Max(clip.MinX, (int)Math.Floor(minX)); column < Math.Min(clip.MaxX, maxX); column++)
                Mix(column, row, rgb, opacity * down * (Math.Min(column + 1, maxX) - Math.Max(column, minX)));
        }
    }

    private void Mix(int column, int row, int rgb, double weight)
    {
        if (column < clip.MinX || column >= clip.MaxX || row < clip.MinY || row >= clip.MaxY || weight <= 0) return;
        if (weight >= 0.999) Raster.Set(pixels, width, column, row, rgb);
        else Raster.Over(pixels, width, column, row, rgb, weight);
    }

    public override void Roof(double x, double y, double width, double height)
    {
        int left = (int)x + moveX, top = (int)y + moveY;
        for (var row = top; row < top + (int)height; row++)
            for (var column = left; column < left + (int)width; column++)
                Mix(column, row, RoofColor, ((column + row) & 7) < 3 ? 0.75 : 0.22);
    }

    public override void Box(double x, double y, double width, double height, string? fill, double fillOpacity, string stroke, double strokeWidth)
    {
        if (fill is not null) Fill(x, y, width, height, fill, fillOpacity);
        var half = strokeWidth / 2;
        Fill(x - half, y - half, width + strokeWidth, strokeWidth, stroke);
        Fill(x - half, y + height - half, width + strokeWidth, strokeWidth, stroke);
        Fill(x - half, y + half, strokeWidth, height - strokeWidth, stroke);
        Fill(x + width - half, y + half, strokeWidth, height - strokeWidth, stroke);
    }

    public override void Lines(IReadOnlyList<(double FromX, double FromY, double ToX, double ToY)> lines, DebugPen pen)
    {
        foreach (var (fromX, fromY, toX, toY) in lines) Line(fromX, fromY, toX, toY, pen);
    }

    public override void Line(double fromX, double fromY, double toX, double toY, DebugPen pen)
    {
        (fromX, fromY, toX, toY) = (fromX + moveX, fromY + moveY, toX + moveX, toY + moveY);
        double acrossX = toX - fromX, acrossY = toY - fromY, length = Distance(acrossX, acrossY);
        if (length == 0) return;
        var rgb = Packed(pen.Color);
        var (on, off) = pen.Dash ?? (length, 0);
        for (var at = 0.0; at < length; at += on + off)
        {
            var end = Math.Min(at + on, length);
            Segment(fromX + acrossX * at / length, fromY + acrossY * at / length,
                fromX + acrossX * end / length, fromY + acrossY * end / length, pen, rgb);
        }
        if (!pen.Arrows) return;
        Arrow(toX, toY, acrossX / length, acrossY / length, pen.Width * 7, rgb);
        Arrow(fromX, fromY, -acrossX / length, -acrossY / length, pen.Width * 7, rgb);
    }

    private void Segment(double fromX, double fromY, double toX, double toY, DebugPen pen, int rgb)
    {
        var half = pen.Width / 2;
        if (!pen.Round && fromY == toY)
        {
            Cover(Math.Min(fromX, toX), fromY - half, Math.Max(fromX, toX), fromY + half, rgb, pen.Opacity);
            return;
        }
        if (!pen.Round && fromX == toX)
        {
            Cover(fromX - half, Math.Min(fromY, toY), fromX + half, Math.Max(fromY, toY), rgb, pen.Opacity);
            return;
        }
        double acrossX = toX - fromX, acrossY = toY - fromY, squared = acrossX * acrossX + acrossY * acrossY;
        Around(Math.Min(fromX, toX), Math.Min(fromY, toY), Math.Max(fromX, toX), Math.Max(fromY, toY), half, rgb, pen.Opacity, (x, y) =>
        {
            var along = squared == 0 ? 0 : Math.Clamp(((x - fromX) * acrossX + (y - fromY) * acrossY) / squared, 0, 1);
            return Distance(x - fromX - along * acrossX, y - fromY - along * acrossY) - half;
        });
    }

    private void Arrow(double tipX, double tipY, double alongX, double alongY, double length, int rgb) =>
        Around(tipX, tipY, tipX, tipY, length, rgb, 1, (x, y) =>
        {
            var behind = (tipX - x) * alongX + (tipY - y) * alongY;
            var beside = Math.Abs((x - tipX) * alongY - (y - tipY) * alongX);
            return Math.Max(behind - length, beside - behind / 2);
        });

    private void Around(double minX, double minY, double maxX, double maxY, double reach, int rgb, double opacity, Func<double, double, double> outside)
    {
        for (var row = (int)Math.Floor(minY - reach - 1); row <= maxY + reach + 1; row++)
            for (var column = (int)Math.Floor(minX - reach - 1); column <= maxX + reach + 1; column++)
                Mix(column, row, rgb, opacity * Math.Clamp(0.5 - outside(column + 0.5, row + 0.5), 0, 1));
    }

    private static double Distance(double x, double y) => new Vec3(x, y, 0).Length;

    public override void Dot(double x, double y, double radius, string? fill, string stroke, double strokeWidth)
    {
        double centreX = x + moveX, centreY = y + moveY;
        if (fill is not null)
            Around(centreX, centreY, centreX, centreY, radius, Packed(fill), 1, (px, py) => Distance(px - centreX, py - centreY) - radius);
        Around(centreX, centreY, centreX, centreY, radius + strokeWidth, Packed(stroke), 1,
            (px, py) => Math.Abs(Distance(px - centreX, py - centreY) - radius) - strokeWidth / 2);
    }

    private static int CellOf(double size) => Math.Max(1, (int)Math.Round(size / SizePerCell));

    public override double CharacterWidth(double size) => WidthAt(size);

    internal static double WidthAt(double size) => (PixelFont.GlyphSize + 1) * CellOf(size);

    public override void Text(double x, double y, string text, DebugInk ink)
    {
        var cell = CellOf(ink.Size);
        var length = text.Length * CharacterWidth(ink.Size) - cell;
        var left = (int)Math.Round(x + moveX - ink.Anchor switch { DebugAnchor.Middle => length / 2, DebugAnchor.End => length, _ => 0 });
        var top = (int)Math.Round(y + moveY) - PixelFont.GlyphSize * cell;
        if (ink.Halo is { } halo) Letters(text, left, top, cell, 1, Packed(halo), ink.HaloOpacity);
        Letters(text, left, top, cell, 0, Packed(ink.Color), 1);
    }

    private void Letters(string text, int left, int top, int cell, int border, int rgb, double opacity)
    {
        for (var index = 0; index < text.Length; index++, left += (PixelFont.GlyphSize + 1) * cell)
        {
            var glyph = PixelFont.Glyph(text[index]);
            for (var row = 0; row < PixelFont.GlyphSize; row++)
                for (var column = 0; column < PixelFont.GlyphSize; column++)
                    if (glyph[row][column] != '.')
                        Cover(left + column * cell - border, top + row * cell - border, left + (column + 1) * cell + border,
                            top + (row + 1) * cell + border, rgb, opacity);
        }
    }

    public override void Nested(int x, int y, int width, int height, DebugFrame frame, Action<DebugCanvas> draw)
    {
        var inner = new DebugPixels(frame);
        draw(inner);
        var shrink = Math.Max(1, Math.Max(frame.Width / (double)width, frame.Height / (double)height));
        int across = Math.Min(width, (int)Math.Round(frame.Width / shrink)), down = Math.Min(height, (int)Math.Round(frame.Height / shrink));
        int left = x + moveX + (width - across) / 2, top = y + moveY + (height - down) / 2;
        for (var row = 0; row < down; row++)
            for (var column = 0; column < across; column++)
                Mix(left + column, top + row, inner.Mean(column * shrink, row * shrink, shrink), 1);
    }

    private int Mean(double left, double top, double side)
    {
        int fromX = (int)left, fromY = (int)top;
        int toX = Math.Clamp((int)Math.Ceiling(left + side - 1e-6), fromX + 1, width), toY = Math.Clamp((int)Math.Ceiling(top + side - 1e-6), fromY + 1, height);
        int red = 0, green = 0, blue = 0, counted = 0;
        for (var row = fromY; row < toY; row++)
            for (var column = fromX; column < toX; column++, counted++)
            {
                var at = (row * width + column) * 3;
                red += pixels[at];
                green += pixels[at + 1];
                blue += pixels[at + 2];
            }
        return (red / counted << 16) | (green / counted << 8) | (blue / counted);
    }

    private static int Packed(string color)
    {
        var digits = color.TrimStart('#');
        if (digits.Length == 3) digits = string.Concat(digits.Select(digit => new string(digit, 2)));
        return int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }
}
