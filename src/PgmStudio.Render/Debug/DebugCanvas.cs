namespace PgmStudio.Render.Debug;

/// <summary>How a line on a <see cref="DebugCanvas"/> is drawn.</summary>
internal readonly record struct DebugPen(string Color, double Width, double Opacity = 1, (double On, double Off)? Dash = null,
    bool Round = false, bool Arrows = false);

/// <summary>Where a text's position lies in it.</summary>
internal enum DebugAnchor { Start, Middle, End }

/// <summary>How a text on a <see cref="DebugCanvas"/> is drawn, with an optional border behind the letters.</summary>
internal readonly record struct DebugInk(string Color, double Size, DebugAnchor Anchor = DebugAnchor.Start, bool Bold = true,
    string? Halo = null, double HaloWidth = 3, double HaloOpacity = 1);

/// <summary>The rectangle of drawing coordinates a canvas shows, in pixels.</summary>
internal readonly record struct DebugFrame(int Left, int Top, int Width, int Height);

/// <summary>What a debug picture is drawn on: an SVG document or an image, in pixels.</summary>
internal abstract class DebugCanvas
{
    /// <summary>Runs <paramref name="draw"/> with everything it draws moved down.</summary>
    public abstract void Shifted(int down, Action draw);

    /// <summary>Runs <paramref name="draw"/> with everything outside the rectangle cut off.</summary>
    public abstract void Clipped(int left, int top, int width, int height, Action draw);

    /// <summary>Runs <paramref name="draw"/> with rectangle edges kept sharp.</summary>
    public abstract void Crisp(Action draw);

    public abstract void Fill(double left, double top, double width, double height, string color, double opacity = 1);

    /// <summary>The hatch over roofed blocks.</summary>
    public abstract void Roof(double left, double top, double width, double height);

    /// <summary>A rectangle with a border, filled where <paramref name="fill"/> is given.</summary>
    public abstract void Box(double left, double top, double width, double height, string? fill, double fillOpacity, string stroke, double strokeWidth);

    public abstract void Line(double fromX, double fromY, double toX, double toY, DebugPen pen);

    /// <summary>Several lines drawn as one stroke.</summary>
    public abstract void Lines(IReadOnlyList<(double FromX, double FromY, double ToX, double ToY)> lines, DebugPen pen);

    public abstract void Dot(double across, double down, double radius, string? fill, string stroke, double strokeWidth);

    /// <summary>A text whose baseline lies at <paramref name="baseline"/>.</summary>
    public abstract void Text(double left, double baseline, string text, DebugInk ink);

    /// <summary>The pixels a character takes on average at a text size.</summary>
    public abstract double CharacterWidth(double size);

    /// <summary>A PNG, scaled down where it is larger than the rectangle it is given.</summary>
    public abstract void Image(int left, int top, int width, int height, byte[] png);

    /// <summary>A picture inside this one, scaled to the width it is given.</summary>
    public abstract void Nested(int left, int top, int width, int height, DebugFrame frame, Action<DebugCanvas> draw);
}
