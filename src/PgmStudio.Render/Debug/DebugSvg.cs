using System.Globalization;
using System.Text;

namespace PgmStudio.Render.Debug;

/// <summary>A debug picture as an SVG document.</summary>
internal sealed class DebugSvg : DebugCanvas
{
    private readonly StringBuilder svg;
    private readonly string prefix;
    private int nested;

    public DebugSvg(DebugFrame frame, string paper = "#ffffff") : this(new StringBuilder(), "")
    {
        Open($"width='{frame.Width}' height='{frame.Height}'", frame);
        Fill(frame.Left, frame.Top, frame.Width, frame.Height, paper);
    }

    private DebugSvg(StringBuilder svg, string prefix) => (this.svg, this.prefix) = (svg, prefix);

    public string Finish() => svg.Append("</svg>").ToString();

    private void Open(string placement, DebugFrame frame)
    {
        Add($"<svg xmlns='http://www.w3.org/2000/svg' {placement} viewBox='{frame.Left} {frame.Top} {frame.Width} {frame.Height}' font-family='DejaVu Sans, Verdana, sans-serif'>");
        Add($"<defs><pattern id='{prefix}roof' width='8' height='8' patternUnits='userSpaceOnUse' patternTransform='rotate(45)'>");
        svg.Append("<rect width='8' height='8' fill='#7b2fa8' fill-opacity='0.22'/><line x1='0' y1='0' x2='0' y2='8' stroke='#7b2fa8' stroke-width='3' stroke-opacity='0.75'/></pattern>");
        Add($"<marker id='{prefix}arrow' viewBox='0 0 10 10' refX='9' refY='5' markerWidth='7' markerHeight='7' orient='auto-start-reverse'><path d='M0,0 L10,5 L0,10 z' fill='context-stroke'/></marker></defs>");
    }

    public override void Shifted(int down, Action draw) => Group($"transform='translate(0 {down})'", draw);

    public override void Clipped(int left, int top, int width, int height, Action draw)
    {
        Add($"<clipPath id='{prefix}plot'><rect x='{left}' y='{top}' width='{width}' height='{height}'/></clipPath>");
        Group($"clip-path='url(#{prefix}plot)'", draw);
    }

    public override void Crisp(Action draw) => Group("shape-rendering='crispEdges'", draw);

    private void Group(string attributes, Action draw)
    {
        svg.Append("<g ").Append(attributes).Append('>');
        draw();
        svg.Append("</g>");
    }

    public override void Fill(double left, double top, double width, double height, string color, double opacity = 1) =>
        Add($"<rect x='{left:0.##}' y='{top:0.##}' width='{width:0.##}' height='{height:0.##}' fill='{color}'{Opacity("fill", opacity)}/>");

    public override void Roof(double left, double top, double width, double height) => Fill(left, top, width, height, $"url(#{prefix}roof)");

    public override void Box(double left, double top, double width, double height, string? fill, double fillOpacity, string stroke, double strokeWidth) =>
        Add($"<rect x='{left:0.##}' y='{top:0.##}' width='{width:0.##}' height='{height:0.##}' fill='{fill ?? "none"}'{Opacity("fill", fillOpacity)} stroke='{stroke}' stroke-width='{strokeWidth:0.##}'/>");

    public override void Line(double fromX, double fromY, double toX, double toY, DebugPen pen) =>
        Add($"<line x1='{fromX:0.##}' y1='{fromY:0.##}' x2='{toX:0.##}' y2='{toY:0.##}'{Stroke(pen)}/>");

    public override void Lines(IReadOnlyList<(double FromX, double FromY, double ToX, double ToY)> lines, DebugPen pen)
    {
        svg.Append("<path d='");
        foreach (var (fromX, fromY, toX, toY) in lines) Add($"M{fromX:0.##},{fromY:0.##}L{toX:0.##},{toY:0.##}");
        Add($"' fill='none'{Stroke(pen)}/>");
    }

    public override void Dot(double across, double down, double radius, string? fill, string stroke, double strokeWidth) =>
        Add($"<circle cx='{across:0.##}' cy='{down:0.##}' r='{radius:0.##}' fill='{fill ?? "none"}' stroke='{stroke}' stroke-width='{strokeWidth:0.##}'/>");

    public override void Text(double left, double baseline, string text, DebugInk ink)
    {
        var weight = ink.Bold ? " font-weight='bold'" : "";
        var anchor = ink.Anchor switch { DebugAnchor.Middle => " text-anchor='middle'", DebugAnchor.End => " text-anchor='end'", _ => "" };
        Add($"<text x='{left:0.##}' y='{baseline:0.##}' font-size='{ink.Size:0.##}'{weight}{anchor} fill='{ink.Color}'");
        if (ink.Halo is { } halo)
            Add($" stroke='{halo}' stroke-width='{ink.HaloWidth:0.##}'{Opacity("stroke", ink.HaloOpacity)} paint-order='stroke'");
        svg.Append('>').Append(Escaped(text)).Append("</text>");
    }

    public override double CharacterWidth(double size) => WidthAt(size);

    internal static double WidthAt(double size) => size * 0.6;

    public override void Image(int left, int top, int width, int height, byte[] png) =>
        Add($"<image x='{left}' y='{top}' width='{width}' height='{height}' href='data:image/png;base64,{Convert.ToBase64String(png)}'/>");

    public override void Nested(int left, int top, int width, int height, DebugFrame frame, Action<DebugCanvas> draw)
    {
        var inner = new DebugSvg(svg, $"{prefix}t{nested++}-");
        inner.Open(string.Create(CultureInfo.InvariantCulture, $"x='{left}' y='{top}' width='{width}' height='{height}'"), frame);
        draw(inner);
        svg.Append("</svg>");
    }

    private string Stroke(DebugPen pen)
    {
        var dash = pen.Dash is { } pattern ? string.Create(CultureInfo.InvariantCulture, $" stroke-dasharray='{pattern.On:0.##} {pattern.Off:0.##}'") : "";
        var arrows = pen.Arrows ? $" marker-start='url(#{prefix}arrow)' marker-end='url(#{prefix}arrow)'" : "";
        return string.Create(CultureInfo.InvariantCulture,
            $" stroke='{pen.Color}'{Opacity("stroke", pen.Opacity)} stroke-width='{pen.Width:0.##}'{(pen.Round ? " stroke-linecap='round'" : "")}{dash}{arrows}");
    }

    private static string Opacity(string part, double opacity) =>
        opacity >= 1 ? "" : string.Create(CultureInfo.InvariantCulture, $" {part}-opacity='{opacity:0.##}'");

    private void Add(FormattableString text) => svg.Append(text.ToString(CultureInfo.InvariantCulture));

    private static string Escaped(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("'", "&apos;");
}
