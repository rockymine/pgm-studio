using System.Globalization;
using System.Text;

namespace PgmStudio.Geom.Render;

/// <summary>How a <see cref="DebugBoard"/> is framed: the blocks to show and the pixels a block takes.</summary>
/// <param name="Crop">The blocks drawn, or null for the whole board. Anything outside is clipped.</param>
/// <param name="CellPixels">Pixels a block takes; zero picks one from the crop's width, so a small crop is
/// drawn large enough for every height to be read.</param>
/// <param name="Numbers">Print each block's height.</param>
/// <param name="Legend">Draw the legend under the picture.</param>
/// <param name="Labels">Print the labels of regions and marks.</param>
/// <param name="Grid">Draw the block grid; off unless asked for.</param>
/// <param name="Rulers">Draw the coordinate rulers.</param>
public readonly record struct DebugView(ColumnRect? Crop = null, int CellPixels = 0, bool Numbers = true,
    bool Legend = true, bool Labels = true, bool Grid = false, bool Rulers = true)
{
    /// <summary>The whole board with everything drawn. <c>new DebugView()</c> and <c>default</c> are not this: a
    /// struct's own constructor leaves every switch off.</summary>
    public static DebugView Full => new(null, 0);

    /// <summary>The ground alone, edge to edge: no numbers, legend, labels, grid or rulers, and no margin round
    /// the plot.</summary>
    public static DebugView Bare(int cellPixels) => new(null, cellPixels, Numbers: false, Legend: false, Labels: false, Grid: false, Rulers: false);
}

/// <summary>A drawn board: the SVG, its size in pixels and the legend entries it names.</summary>
public sealed record DebugDrawing(string Svg, int Width, int Height, IReadOnlyList<(string Color, string Text, bool Hatch)> Legend);

/// <summary>
/// Draws a <see cref="DebugBoard"/> as an SVG. The ground is a lit height map: tone follows height and light
/// falls from the north-west, so a slope reads as a slope and a flat as a flat. On top of it come the height
/// of each block as a number (every block in a close crop, every few blocks in a wide one, always at absolute
/// multiples so two crops of one board print the same numbers), a hatch over every roofed block, the
/// rulers, and then block edges, regions, paths, distances and marks in that order.
/// </summary>
public static class DebugBoardSvg
{
    private const int Margin = 34;
    private const int VoidRgb = 0x1d2030;
    private const int FlatRgb = 0xb4b4b4;
    private const int AirRgb = 0xeef1f6;

    public static string Render(DebugBoard board, DebugView view = default) => Draw(board, view == default ? DebugView.Full : view, "").Svg;

    /// <summary>Draws a board. <paramref name="idPrefix"/> keeps the ids of its definitions apart when several
    /// boards share one document, as in a mosaic.</summary>
    public static DebugDrawing Draw(DebugBoard board, DebugView view, string idPrefix)
    {
        var plane = board.Plane;
        if (plane != DebugPlane.Plan)
        {
            board = board.Upright();
            if (view.Crop is { } asked) view = view with { Crop = new ColumnRect(asked.MinX, 1 - asked.MaxZ, asked.MaxX, 1 - asked.MinZ) };
        }
        var crop = view.Crop ?? Extent(board);
        if (crop.IsEmpty) crop = new ColumnRect(0, 0, 16, 16);
        var cell = view.CellPixels > 0 ? view.CellPixels : AutoCell(crop.Width);
        var numberEvery = NumberEvery(cell);

        int Left(int x) => Margin + (x - crop.MinX) * cell;
        int Top(int z) => Margin + (z - crop.MinZ) * cell;
        double MiddleX(int x) => Margin + (x - crop.MinX + 0.5) * cell;
        double MiddleZ(int z) => Margin + (z - crop.MinZ + 0.5) * cell;

        var legend = LegendOf(board);
        var shownLegend = view.Legend ? legend : [];
        var plotWidth = crop.Width * cell;
        var plotHeight = crop.Depth * cell;
        var head = board.Title.Length > 0 ? 22 : 0;
        // Without rulers the picture starts just inside the plot instead of at the ruler margin, and with nothing
        // round the plot at all it is the plot alone.
        var bare = !view.Rulers && shownLegend.Count == 0 && head == 0;
        var offset = view.Rulers ? 0 : bare ? Margin : Margin - 4;
        var tail = bare ? 0 : 10;
        var width = plotWidth + Margin + tail - offset;
        var legendHeight = shownLegend.Count == 0 ? 0 : 10 + shownLegend.Count * 18;
        var height = Margin + head + plotHeight + tail + legendHeight - offset;

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}' viewBox='{offset} {offset} {width} {height}' font-family='DejaVu Sans, Verdana, sans-serif'>");
        svg.Append("<defs><pattern id='§roof' width='8' height='8' patternUnits='userSpaceOnUse' patternTransform='rotate(45)'>")
           .Append("<rect width='8' height='8' fill='#7b2fa8' fill-opacity='0.22'/><line x1='0' y1='0' x2='0' y2='8' stroke='#7b2fa8' stroke-width='3' stroke-opacity='0.75'/></pattern>")
           .Append("<marker id='§arrow' viewBox='0 0 10 10' refX='9' refY='5' markerWidth='7' markerHeight='7' orient='auto-start-reverse'><path d='M0,0 L10,5 L0,10 z' fill='context-stroke'/></marker>")
           .Append(CultureInfo.InvariantCulture, $"<clipPath id='§plot'><rect x='{Margin}' y='{Margin}' width='{plotWidth}' height='{plotHeight}'/></clipPath></defs>");
        svg.Append(CultureInfo.InvariantCulture, $"<rect x='{offset}' y='{offset}' width='{width}' height='{height}' fill='#ffffff'/>");
        if (head > 0)
            svg.Append(CultureInfo.InvariantCulture, $"<text x='{Margin}' y='20' font-size='15' font-weight='bold' fill='#111'>{Esc(board.Title)}</text>");

        // Everything below is drawn in plot coordinates shifted down by the title's height.
        svg.Append(CultureInfo.InvariantCulture, $"<g transform='translate(0 {head})'>");
        svg.Append("<g clip-path='url(#§plot)'>");

        // Ground blocks meet edge to edge, so they are drawn without smoothing: a scaled-up picture shows no seams.
        svg.Append("<g shape-rendering='crispEdges'>");
        DrawGround(svg, board, crop, cell, plane == DebugPlane.Plan ? VoidRgb : AirRgb, Left, Top);
        svg.Append("</g>");
        DrawCovered(svg, board, crop, cell, Left, Top);
        svg.Append("<g shape-rendering='crispEdges'>");
        foreach (var set in board.ColumnSets) DrawColumns(svg, set, crop, cell, Left, Top);
        svg.Append("</g>");
        if (view.Grid) DrawGrid(svg, crop, cell, plotWidth, plotHeight, Left, Top);
        if (view.Numbers && board.Heights is not null) DrawNumbers(svg, board.Heights, crop, cell, numberEvery, Left, Top, MiddleX, MiddleZ);

        foreach (var edges in board.EdgeSets) DrawEdges(svg, edges, cell, view.Labels, Left, Top);
        foreach (var region in board.Regions) DrawRegion(svg, region, cell, view.Labels, Left, Top);
        foreach (var path in board.Paths) DrawPath(svg, path, cell, MiddleX, MiddleZ);
        foreach (var distance in board.Distances) DrawDistance(svg, distance, MiddleX, MiddleZ);
        foreach (var mark in board.Marks) DrawMark(svg, mark, cell, view.Labels, MiddleX, MiddleZ);
        svg.Append("</g>");

        if (view.Rulers) DrawRulers(svg, crop, cell, plane, MiddleX, MiddleZ);
        svg.Append("</g>");

        DrawLegend(svg, shownLegend, Margin + head + plotHeight + 18);
        svg.Append("</svg>");
        return new DebugDrawing(svg.ToString().Replace("§", idPrefix), width, height, legend);
    }

    /// <summary>The blocks a view shows: its crop, or the whole board.</summary>
    internal static ColumnRect CropOf(DebugBoard board, DebugView view) => view.Crop ?? Extent(board);

    private static ColumnRect Extent(DebugBoard board)
    {
        var bounds = new List<ColumnRect>(board.Ground);
        if (board.Heights is { Count: > 0 } heights) bounds.Add(ColumnRect.Around(heights.Keys));
        bounds.AddRange(board.Regions.Select(region => region.Blocks));
        foreach (var path in board.Paths.Where(path => path.Blocks.Count > 0))
            bounds.Add(ColumnRect.Around(path.Blocks));
        foreach (var mark in board.Marks) bounds.Add(new ColumnRect(mark.X, mark.Z, mark.X + 1, mark.Z + 1));
        foreach (var edges in board.EdgeSets.Where(set => set.Edges.Count > 0))
            bounds.Add(ColumnRect.Around(edges.Edges.Select(edge => (edge.Inside.X, edge.Inside.Z))));
        return bounds.Count == 0 ? default : bounds.Aggregate((all, next) => all.Around(next));
    }

    /// <summary>Pixels a block takes so a crop is large enough to read: 28 up to 48 blocks across, then less.</summary>
    private static int AutoCell(int widthBlocks) => widthBlocks switch
    {
        <= 48 => 28,
        <= 96 => 16,
        <= 200 => 8,
        <= 400 => 4,
        _ => 2,
    };

    /// <summary>Blocks between printed heights: every block while a number fits in one, otherwise the smallest
    /// step that leaves 24 pixels for it.</summary>
    private static int NumberEvery(int cell) => cell >= 14 ? 1 : (24 + cell - 1) / cell;

    private static void DrawGround(StringBuilder svg, DebugBoard board, ColumnRect crop, int cell, int emptyRgb,
        Func<int, int> left, Func<int, int> top)
    {
        svg.Append(CultureInfo.InvariantCulture,
            $"<rect x='{left(crop.MinX)}' y='{top(crop.MinZ)}' width='{crop.Width * cell}' height='{crop.Depth * cell}' fill='#{emptyRgb:x6}'/>");

        if (board.Heights is null && board.Tones is null)
        {
            foreach (var rect in board.Ground)
                if (rect.Intersect(crop) is { } shown)
                    svg.Append(CultureInfo.InvariantCulture,
                        $"<rect x='{left(shown.MinX)}' y='{top(shown.MinZ)}' width='{shown.Width * cell}' height='{shown.Depth * cell}' fill='#{FlatRgb:x6}'/>");
            return;
        }

        var heights = board.Heights ?? new Dictionary<(int X, int Z), int>();
        var tones = board.Tones;
        int low = heights.Count > 0 ? heights.Values.Min() : 0, high = heights.Count > 0 ? heights.Values.Max() : 0;
        var span = Math.Max(1, high - low);

        string? ColorAt(int x, int z)
        {
            var hasHeight = heights.TryGetValue((x, z), out var height);
            var lit = 1.0;
            if (hasHeight)
            {
                var east = At(heights, x + 1, z, height) - At(heights, x - 1, z, height);
                var south = At(heights, x, z + 1, height) - At(heights, x, z - 1, height);
                lit = Math.Clamp(1 + 0.09 * (east + south), 0.45, 1.45);
            }
            if (tones is not null)
            {
                if (!tones.TryGetValue((x, z), out var rgb)) return null;
                var shade = 1 + (lit - 1) * 0.5;
                int Channel(int shift) => Math.Clamp((int)Math.Round(((rgb >> shift) & 0xff) * shade), 0, 255);
                return $"#{Channel(16):x2}{Channel(8):x2}{Channel(0):x2}";
            }
            if (!hasHeight) return null;
            var tone = 0.42 + 0.38 * (height - low) / span;
            var grey = Math.Clamp((int)Math.Round(255 * tone * lit), 0, 255);
            return $"#{grey:x2}{grey:x2}{grey:x2}";
        }

        for (var z = crop.MinZ; z < crop.MaxZ; z++)
        {
            var runStart = crop.MinX;
            string? runColor = null;
            for (var x = crop.MinX; x <= crop.MaxX; x++)
            {
                var color = x < crop.MaxX ? ColorAt(x, z) : null;
                if (x < crop.MaxX && color == runColor) continue;
                if (runColor is not null)
                    svg.Append(CultureInfo.InvariantCulture,
                        $"<rect x='{left(runStart)}' y='{top(z)}' width='{(x - runStart) * cell}' height='{cell}' fill='{runColor}'/>");
                runStart = x;
                runColor = color;
            }
        }
    }

    private static int At(IReadOnlyDictionary<(int X, int Z), int> heights, int x, int z, int fallback) =>
        heights.TryGetValue((x, z), out var height) ? height : fallback;

    private static void DrawColumns(StringBuilder svg, DebugColumns set, ColumnRect crop, int cell,
        Func<int, int> left, Func<int, int> top)
    {
        var blocks = set.Blocks as ISet<(int X, int Z)> ?? new HashSet<(int X, int Z)>(set.Blocks);
        for (var z = crop.MinZ; z < crop.MaxZ; z++)
        {
            int? runStart = null;
            for (var x = crop.MinX; x <= crop.MaxX; x++)
            {
                var inside = x < crop.MaxX && blocks.Contains((x, z));
                runStart ??= inside ? x : null;
                if (inside || runStart is not { } start) continue;
                svg.Append(CultureInfo.InvariantCulture,
                    $"<rect x='{left(start)}' y='{top(z)}' width='{(x - start) * cell}' height='{cell}' fill='{set.Color}' fill-opacity='{set.Opacity:0.##}'/>");
                runStart = null;
            }
        }
    }

    private static void DrawCovered(StringBuilder svg, DebugBoard board, ColumnRect crop, int cell,
        Func<int, int> left, Func<int, int> top)
    {
        for (var z = crop.MinZ; z < crop.MaxZ; z++)
        {
            int? runStart = null;
            for (var x = crop.MinX; x <= crop.MaxX; x++)
            {
                var covered = x < crop.MaxX && board.Covered.Contains((x, z));
                runStart ??= covered ? x : null;
                if (!covered && runStart is { } start)
                {
                    svg.Append(CultureInfo.InvariantCulture,
                        $"<rect x='{left(start)}' y='{top(z)}' width='{(x - start) * cell}' height='{cell}' fill='url(#§roof)'/>");
                    runStart = null;
                }
            }
        }
    }

    private static void DrawGrid(StringBuilder svg, ColumnRect crop, int cell, int plotWidth, int plotHeight,
        Func<int, int> left, Func<int, int> top)
    {
        // A line at every block where a block is wide enough to be a cell, otherwise at every eighth block;
        // every sixteenth is heavier so the 16-block chunk edges can be counted.
        var every = cell >= 12 ? 1 : 8;
        for (var x = crop.MinX; x <= crop.MaxX; x++)
            if (x % every == 0) Line(svg, left(x), top(crop.MinZ), left(x), top(crop.MinZ) + plotHeight, x % 16 == 0);
        for (var z = crop.MinZ; z <= crop.MaxZ; z++)
            if (z % every == 0) Line(svg, left(crop.MinX), top(z), left(crop.MinX) + plotWidth, top(z), z % 16 == 0);
    }

    private static void Line(StringBuilder svg, int x1, int y1, int x2, int y2, bool heavy) =>
        svg.Append(CultureInfo.InvariantCulture,
            $"<line x1='{x1}' y1='{y1}' x2='{x2}' y2='{y2}' stroke='#000' stroke-opacity='{(heavy ? 0.35 : 0.13)}' stroke-width='{(heavy ? 1.2 : 0.6)}'/>");

    private static void DrawNumbers(StringBuilder svg, IReadOnlyDictionary<(int X, int Z), int> heights, ColumnRect crop,
        int cell, int every, Func<int, int> left, Func<int, int> top, Func<int, double> middleX, Func<int, double> middleZ)
    {
        var size = every == 1 ? Math.Clamp(cell * 0.52, 9, 18) : 10;
        for (var z = crop.MinZ; z < crop.MaxZ; z++)
        {
            if (z % every != 0) continue;
            for (var x = crop.MinX; x < crop.MaxX; x++)
            {
                if (x % every != 0 || !heights.TryGetValue((x, z), out var height)) continue;
                svg.Append(CultureInfo.InvariantCulture,
                    $"<text x='{middleX(x):0.#}' y='{middleZ(z) + size * 0.35:0.#}' font-size='{size:0.#}' font-weight='bold' text-anchor='middle' fill='#fff' stroke='#000' stroke-width='{size * 0.22:0.#}' stroke-opacity='0.8' paint-order='stroke'>{height}</text>");
            }
        }
    }

    private const double RegionStroke = 2.5;

    /// <summary>A region's outline is drawn half its width inside the region's blocks, so the stroke covers none of
    /// the blocks around it.</summary>
    private const double RegionInset = RegionStroke / 2;

    private static void DrawRegion(StringBuilder svg, DebugRegion region, int cell, bool labels, Func<int, int> left, Func<int, int> top)
    {
        var fill = region.Filled ? $"fill='{region.Color}' fill-opacity='0.2'" : "fill='none'";
        svg.Append(CultureInfo.InvariantCulture,
            $"<rect x='{left(region.Blocks.MinX) + RegionInset:0.##}' y='{top(region.Blocks.MinZ) + RegionInset:0.##}' width='{Math.Max(0, region.Blocks.Width * cell - 2 * RegionInset):0.##}' height='{Math.Max(0, region.Blocks.Depth * cell - 2 * RegionInset):0.##}' {fill} stroke='{region.Color}' stroke-width='{RegionStroke}'/>");
        if (labels && region.Label.Length > 0)
            svg.Append(CultureInfo.InvariantCulture,
                $"<text x='{left(region.Blocks.MinX) + 4}' y='{top(region.Blocks.MinZ) + 13}' font-size='12' font-weight='bold' fill='{region.Color}' stroke='#fff' stroke-width='3' paint-order='stroke'>{Esc(region.Label)}</text>");
    }

    private static void DrawEdges(StringBuilder svg, DebugEdges set, int cell, bool labels, Func<int, int> left, Func<int, int> top)
    {
        if (set.Edges.Count == 0) return;
        var dash = set.Dashed ? " stroke-dasharray='5 3'" : "";
        var width = Math.Max(1.5, cell * 0.1);
        var inset = width / 2;
        var path = new StringBuilder();
        foreach (var line in Lines(set.Edges))
        {
            // The stroke lies wholly inside the edged blocks: the line moves half its width toward the inside, and
            // an end at an inner corner reaches half its width on, so the corner block is outlined too.
            var before = line.ReachesBefore ? inset : 0;
            var after = line.ReachesAfter ? inset : 0;
            if (line.FromX == line.ToX)
            {
                var x = left(line.FromX) + line.Inward * inset;
                path.Append(CultureInfo.InvariantCulture, $"M{x:0.##},{top(line.FromZ) - before:0.##}L{x:0.##},{top(line.ToZ) + after:0.##}");
            }
            else
            {
                var z = top(line.FromZ) + line.Inward * inset;
                path.Append(CultureInfo.InvariantCulture, $"M{left(line.FromX) - before:0.##},{z:0.##}L{left(line.ToX) + after:0.##},{z:0.##}");
            }
        }
        svg.Append(CultureInfo.InvariantCulture,
            $"<path d='{path}' fill='none' stroke='{set.Color}' stroke-width='{width:0.#}' stroke-linecap='butt'{dash}/>");
        if (!labels || set.Tag.Length == 0) return;
        var corner = set.Edges.Select(edge => edge.Inside).MinBy(column => (column.Z, column.X));
        svg.Append(CultureInfo.InvariantCulture,
            $"<text x='{left(corner.X) + 3}' y='{top(corner.Z) + 11}' font-size='10' fill='{set.Color}' stroke='#fff' stroke-width='3' paint-order='stroke'>{Esc(set.Tag)}</text>");
    }

    /// <summary>The block edges as lines between block corners, an edge that continues another in the same line on the
    /// same side joined to it. A line across x runs west to east at one z, a line across z north to south at one x;
    /// <c>Inward</c> is +1 where the edged blocks lie toward larger coordinates and -1 where they lie toward smaller.
    /// An end reaches on where it meets an edge leaving away from the line's inside: an inner corner.</summary>
    private static IEnumerable<EdgeLine> Lines(IEnumerable<BlockEdge> edges)
    {
        // An edge between columns beside each other in x lies at the larger x, from z to z + 1; one between columns
        // beside each other in z lies at the larger z, from x to x + 1.
        var upright = new SortedSet<(int X, int Inward, int Z)>();
        var across = new SortedSet<(int Z, int Inward, int X)>();
        foreach (var edge in edges)
        {
            if (edge.Inside.Z == edge.Outside.Z)
                upright.Add((Math.Max(edge.Inside.X, edge.Outside.X), edge.Inside.X > edge.Outside.X ? 1 : -1, edge.Inside.Z));
            else
                across.Add((Math.Max(edge.Inside.Z, edge.Outside.Z), edge.Inside.Z > edge.Outside.Z ? 1 : -1, edge.Inside.X));
        }
        var uprightAt = upright.Select(edge => (edge.X, edge.Z)).ToHashSet();
        var acrossAt = across.Select(edge => (edge.Z, edge.X)).ToHashSet();
        foreach (var ((x, inward), fromZ, toZ) in Runs(upright.Select(edge => ((edge.X, edge.Inward), edge.Z))))
        {
            var outsideX = inward > 0 ? x - 1 : x;
            yield return new EdgeLine(x, fromZ, x, toZ, inward, acrossAt.Contains((fromZ, outsideX)), acrossAt.Contains((toZ, outsideX)));
        }
        foreach (var ((z, inward), fromX, toX) in Runs(across.Select(edge => ((edge.Z, edge.Inward), edge.X))))
        {
            var outsideZ = inward > 0 ? z - 1 : z;
            yield return new EdgeLine(fromX, z, toX, z, inward, uprightAt.Contains((fromX, outsideZ)), uprightAt.Contains((toX, outsideZ)));
        }
    }

    private readonly record struct EdgeLine(int FromX, int FromZ, int ToX, int ToZ, int Inward, bool ReachesBefore, bool ReachesAfter);

    private static IEnumerable<((int At, int Inward) Line, int From, int To)> Runs(IEnumerable<((int At, int Inward) Line, int At)> unit)
    {
        ((int At, int Inward) Line, int From, int To)? run = null;
        foreach (var (line, at) in unit)
        {
            if (run is { } open && open.Line == line && open.To == at) { run = (line, open.From, at + 1); continue; }
            if (run is { } done) yield return done;
            run = (line, at, at + 1);
        }
        if (run is { } last) yield return last;
    }

    private static void DrawPath(StringBuilder svg, DebugPath path, int cell, Func<int, double> middleX, Func<int, double> middleZ)
    {
        if (path.Blocks.Count < 2) return;
        var dash = path.Dashed ? " stroke-dasharray='6 4'" : "";
        var thin = Math.Max(1.5, cell * 0.12);

        // A roofed stretch is drawn thicker and darker, so where the walk goes under a roof is one look.
        for (var index = 1; index < path.Blocks.Count; index++)
        {
            var roofed = path.Roofed is { } flags && index < flags.Count && flags[index];
            var (from, to) = (path.Blocks[index - 1], path.Blocks[index]);
            var color = path.SegmentColors is { } colors && index < colors.Count && colors[index].Length > 0 ? colors[index] : path.Color;
            svg.Append(CultureInfo.InvariantCulture,
                $"<line x1='{middleX(from.X):0.#}' y1='{middleZ(from.Z):0.#}' x2='{middleX(to.X):0.#}' y2='{middleZ(to.Z):0.#}' stroke='{color}' stroke-width='{(roofed ? thin * 2 : thin):0.#}' stroke-opacity='{(roofed ? 1 : 0.8)}' stroke-linecap='round'{dash}/>");
        }
    }

    private static void DrawDistance(StringBuilder svg, DebugDistance distance, Func<int, double> middleX, Func<int, double> middleZ)
    {
        double x1 = middleX(distance.From.X), y1 = middleZ(distance.From.Z);
        double x2 = middleX(distance.To.X), y2 = middleZ(distance.To.Z);
        svg.Append(CultureInfo.InvariantCulture,
            $"<line x1='{x1:0.#}' y1='{y1:0.#}' x2='{x2:0.#}' y2='{y2:0.#}' stroke='{distance.Color}' stroke-width='2' marker-start='url(#§arrow)' marker-end='url(#§arrow)'/>");
        // The label sits in a white box on the line, bordered in the line's colour, so it reads over any ground.
        if (distance.Label.Length > 0)
        {
            var boxWidth = distance.Label.Length * 7.2 + 8;
            double middleBoxX = (x1 + x2) / 2, middleBoxY = (y1 + y2) / 2;
            svg.Append(CultureInfo.InvariantCulture,
                $"<rect x='{middleBoxX - boxWidth / 2:0.#}' y='{middleBoxY - 9:0.#}' width='{boxWidth:0.#}' height='18' fill='#fff' stroke='{distance.Color}' stroke-width='1.5'/>");
            svg.Append(CultureInfo.InvariantCulture,
                $"<text x='{middleBoxX:0.#}' y='{middleBoxY + 4.5:0.#}' font-size='12' font-weight='bold' text-anchor='middle' fill='{distance.Color}'>{Esc(distance.Label)}</text>");
        }
    }

    private static void DrawMark(StringBuilder svg, DebugMark mark, int cell, bool labels, Func<int, double> middleX, Func<int, double> middleZ)
    {
        double x = middleX(mark.X), y = middleZ(mark.Z);
        var radius = Math.Max(5, cell * 0.45);
        svg.Append(mark.Shape switch
        {
            DebugMarkShape.Square => string.Create(CultureInfo.InvariantCulture,
                $"<rect x='{x - radius:0.#}' y='{y - radius:0.#}' width='{radius * 2:0.#}' height='{radius * 2:0.#}' fill='{mark.Color}' fill-opacity='0.55' stroke='#000' stroke-width='2'/>"),
            DebugMarkShape.Ring => string.Create(CultureInfo.InvariantCulture,
                $"<circle cx='{x:0.#}' cy='{y:0.#}' r='{radius:0.#}' fill='none' stroke='{mark.Color}' stroke-width='3'/>"),
            _ => string.Create(CultureInfo.InvariantCulture,
                $"<circle cx='{x:0.#}' cy='{y:0.#}' r='{radius * 0.7:0.#}' fill='{mark.Color}' stroke='#000' stroke-width='1.5'/>"),
        });
        if (labels && mark.Label.Length > 0)
            svg.Append(CultureInfo.InvariantCulture,
                $"<text x='{x + radius + 3:0.#}' y='{y + 4:0.#}' font-size='12' font-weight='bold' fill='#000' stroke='#fff' stroke-width='3' paint-order='stroke'>{Esc(mark.Label)}</text>");
    }

    private static void DrawRulers(StringBuilder svg, ColumnRect crop, int cell, DebugPlane plane,
        Func<int, double> middleX, Func<int, double> middleZ)
    {
        var (across, down, sign) = plane switch
        {
            DebugPlane.CutAlongX => ("x", "y", -1),
            DebugPlane.CutAlongZ => ("z", "y", -1),
            _ => ("x", "z", 1),
        };
        svg.Append(CultureInfo.InvariantCulture,
            $"<text x='4' y='14' font-size='11' font-weight='bold' fill='#333'>{across} → {down} {(sign < 0 ? "↑" : "↓")}</text>");
        var step = Math.Max(1, (int)Math.Ceiling(46.0 / cell));
        step = step <= 1 ? 1 : step <= 2 ? 2 : step <= 5 ? 5 : step <= 10 ? 10 : step <= 16 ? 16 : step <= 32 ? 32 : 64;
        for (var x = crop.MinX; x < crop.MaxX; x++)
            if (x % step == 0)
                svg.Append(CultureInfo.InvariantCulture,
                    $"<text x='{middleX(x):0.#}' y='{Margin - 8}' font-size='11' text-anchor='middle' fill='#333'>{x}</text>");
        for (var z = crop.MinZ; z < crop.MaxZ; z++)
            if (z % step == 0)
                svg.Append(CultureInfo.InvariantCulture,
                    $"<text x='{Margin - 5}' y='{middleZ(z) + 4:0.#}' font-size='11' text-anchor='end' fill='#333'>{sign * z}</text>");
    }

    private static List<(string Color, string Text, bool Hatch)> LegendOf(DebugBoard board)
    {
        var legend = new List<(string, string, bool)>();
        if (board.Covered.Count > 0) legend.Add(("#7b2fa8", "roofed: a block over the head", true));
        foreach (var label in board.ColumnSets.Select(set => (set.Color, set.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add((label.Color, label.Label, false));
        foreach (var key in board.Keys) legend.Add((key.Color, key.Text, false));
        foreach (var label in board.Regions.Select(region => (region.Color, Label: region.Kind ?? region.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add((label.Color, label.Label, false));
        foreach (var label in board.EdgeSets.Select(set => (set.Color, set.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add((label.Color, label.Label, false));
        foreach (var label in board.Paths.Select(path => (path.Color, path.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add((label.Color, label.Label, false));
        foreach (var label in board.Marks.Select(mark => (mark.Color, mark.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add((label.Color, label.Label, false));
        // One entry a text, so two regions of one kind (a goal for each team) are named once.
        return legend.GroupBy(entry => entry.Item2).Select(group => group.First()).Take(12).ToList();
    }

    private static void DrawLegend(StringBuilder svg, List<(string Color, string Text, bool Hatch)> legend, int top)
    {
        var row = 0;
        foreach (var (color, text, hatch) in legend)
        {
            var y = top + row++ * 18;
            svg.Append(CultureInfo.InvariantCulture,
                $"<rect x='{Margin}' y='{y - 10}' width='14' height='12' fill='{(hatch ? "url(#§roof)" : color)}' stroke='{color}' stroke-width='1.5'/>");
            svg.Append(CultureInfo.InvariantCulture, $"<text x='{Margin + 22}' y='{y}' font-size='12' fill='#111'>{Esc(text)}</text>");
        }
    }

    private static string Esc(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("'", "&apos;");
}
