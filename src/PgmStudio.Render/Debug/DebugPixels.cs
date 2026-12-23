using System.Globalization;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Render.Image;

namespace PgmStudio.Render.Debug;

/// <summary>A debug picture as an image, its text set in <see cref="PixelFont"/>.</summary>
internal sealed class DebugPixels : DebugCanvas
{
    private const double SizePerCell = 7;

    private const int RoofColor = 0x7b2fa8;

    private readonly int width, height;
    private readonly byte[] pixels;
    private int moveRight, moveDown;
    private (int Left, int Top, int Right, int Bottom) clip;

    public DebugPixels(DebugFrame frame, string paper = "#ffffff")
    {
        (width, height) = (frame.Width, frame.Height);
        pixels = new byte[width * height * 3];
        (moveRight, moveDown) = (-frame.Left, -frame.Top);
        clip = (0, 0, width, height);
        Fill(frame.Left, frame.Top, frame.Width, frame.Height, paper);
    }

    private DebugPixels(PngImage image)
    {
        (width, height) = (image.Width, image.Height);
        pixels = new byte[width * height * 3];
        for (var pixel = 0; pixel < width * height; pixel++)
            image.Rgba.AsSpan(pixel * 4, 3).CopyTo(pixels.AsSpan(pixel * 3));
    }

    public byte[] Finish() => PngWriter.Encode(width, height, pixels);

    public override void Shifted(int down, Action draw)
    {
        moveDown += down;
        draw();
        moveDown -= down;
    }

    public override void Clipped(int left, int top, int width, int height, Action draw)
    {
        var before = clip;
        clip = (Math.Max(clip.Left, left + moveRight), Math.Max(clip.Top, top + moveDown),
            Math.Min(clip.Right, left + moveRight + width), Math.Min(clip.Bottom, top + moveDown + height));
        draw();
        clip = before;
    }

    public override void Crisp(Action draw) => draw();

    public override void Fill(double left, double top, double width, double height, string color, double opacity = 1) =>
        Cover(left + moveRight, top + moveDown, left + moveRight + width, top + moveDown + height, Packed(color), opacity);

    private void Cover(double left, double top, double right, double bottom, int rgb, double opacity)
    {
        for (var row = Math.Max(clip.Top, (int)Math.Floor(top)); row < Math.Min(clip.Bottom, bottom); row++)
        {
            var down = Math.Min(row + 1, bottom) - Math.Max(row, top);
            for (var column = Math.Max(clip.Left, (int)Math.Floor(left)); column < Math.Min(clip.Right, right); column++)
                Mix(column, row, rgb, opacity * down * (Math.Min(column + 1, right) - Math.Max(column, left)));
        }
    }

    private void Mix(int column, int row, int rgb, double weight)
    {
        if (column < clip.Left || column >= clip.Right || row < clip.Top || row >= clip.Bottom || weight <= 0) return;
        if (weight >= 0.999) Raster.Set(pixels, width, column, row, rgb);
        else Raster.Over(pixels, width, column, row, rgb, weight);
    }

    public override void Roof(double left, double top, double width, double height)
    {
        int firstColumn = (int)left + moveRight, firstRow = (int)top + moveDown;
        for (var row = firstRow; row < firstRow + (int)height; row++)
            for (var column = firstColumn; column < firstColumn + (int)width; column++)
                Mix(column, row, RoofColor, ((column + row) & 7) < 3 ? 0.75 : 0.22);
    }

    public override void Box(double left, double top, double width, double height, string? fill, double fillOpacity, string stroke, double strokeWidth)
    {
        if (fill is not null) Fill(left, top, width, height, fill, fillOpacity);
        var half = strokeWidth / 2;
        Fill(left - half, top - half, width + strokeWidth, strokeWidth, stroke);
        Fill(left - half, top + height - half, width + strokeWidth, strokeWidth, stroke);
        Fill(left - half, top + half, strokeWidth, height - strokeWidth, stroke);
        Fill(left + width - half, top + half, strokeWidth, height - strokeWidth, stroke);
    }

    public override void Lines(IReadOnlyList<(double FromX, double FromY, double ToX, double ToY)> lines, DebugPen pen)
    {
        foreach (var (fromX, fromY, toX, toY) in lines) Line(fromX, fromY, toX, toY, pen);
    }

    public override void Line(double fromX, double fromY, double toX, double toY, DebugPen pen)
    {
        (fromX, fromY, toX, toY) = (fromX + moveRight, fromY + moveDown, toX + moveRight, toY + moveDown);
        double acrossX = toX - fromX, acrossY = toY - fromY, length = new Vec3(acrossX, acrossY, 0).Length;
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
        double[][] line = [[fromX, fromY], [toX, toY]];
        Around(Math.Min(fromX, toX), Math.Min(fromY, toY), Math.Max(fromX, toX), Math.Max(fromY, toY), half, rgb, pen.Opacity,
            point => Polyline.Nearest(line, point.X, point.Y).Distance - half);
    }

    private void Arrow(double tipX, double tipY, double alongX, double alongY, double length, int rgb)
    {
        Vec3 tip = new(tipX, tipY, 0), back = new(-alongX, -alongY, 0), beside = new(alongY, -alongX, 0);
        Around(tipX, tipY, tipX, tipY, length, rgb, 1, point =>
        {
            var behind = (point - tip).Dot(back);
            return Math.Max(behind - length, Math.Abs((point - tip).Dot(beside)) - behind / 2);
        });
    }

    private void Around(double left, double top, double right, double bottom, double reach, int rgb, double opacity, Func<Vec3, double> outside)
    {
        for (var row = (int)Math.Floor(top - reach - 1); row <= bottom + reach + 1; row++)
            for (var column = (int)Math.Floor(left - reach - 1); column <= right + reach + 1; column++)
                Mix(column, row, rgb, opacity * Math.Clamp(0.5 - outside(new Vec3(column + 0.5, row + 0.5, 0)), 0, 1));
    }

    public override void Dot(double across, double down, double radius, string? fill, string stroke, double strokeWidth)
    {
        var centre = new Vec3(across + moveRight, down + moveDown, 0);
        if (fill is not null)
            Around(centre.X, centre.Y, centre.X, centre.Y, radius, Packed(fill), 1, point => (point - centre).Length - radius);
        Around(centre.X, centre.Y, centre.X, centre.Y, radius + strokeWidth, Packed(stroke), 1,
            point => Math.Abs((point - centre).Length - radius) - strokeWidth / 2);
    }

    private static int CellOf(double size) => Math.Max(1, (int)Math.Round(size / SizePerCell));

    public override double CharacterWidth(double size) => WidthAt(size);

    internal static double WidthAt(double size) => (PixelFont.GlyphSize + 1) * CellOf(size);

    public override void Text(double left, double baseline, string text, DebugInk ink)
    {
        var cell = CellOf(ink.Size);
        var length = text.Length * CharacterWidth(ink.Size) - cell;
        var start = (int)Math.Round(left + moveRight - ink.Anchor switch { DebugAnchor.Middle => length / 2, DebugAnchor.End => length, _ => 0 });
        var top = (int)Math.Round(baseline + moveDown) - PixelFont.GlyphSize * cell;
        if (ink.Halo is { } halo) Letters(text, start, top, cell, 1, Packed(halo), ink.HaloOpacity);
        Letters(text, start, top, cell, 0, Packed(ink.Color), 1);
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

    public override void Nested(int left, int top, int width, int height, DebugFrame frame, Action<DebugCanvas> draw)
    {
        var inner = new DebugPixels(frame);
        draw(inner);
        Paste(inner, left, top, width, height);
    }

    public override void Image(int left, int top, int width, int height, byte[] png) =>
        Paste(new DebugPixels(PngReader.Decode(png)), left, top, width, height);

    private void Paste(DebugPixels inner, int left, int top, int width, int height)
    {
        var shrink = Math.Max(1, Math.Max(inner.width / (double)width, inner.height / (double)height));
        int across = Math.Min(width, (int)Math.Round(inner.width / shrink)), down = Math.Min(height, (int)Math.Round(inner.height / shrink));
        int firstColumn = left + moveRight + (width - across) / 2, firstRow = top + moveDown + (height - down) / 2;
        for (var row = 0; row < down; row++)
            for (var column = 0; column < across; column++)
                Mix(firstColumn + column, firstRow + row, inner.Mean(column * shrink, row * shrink, shrink), 1);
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
