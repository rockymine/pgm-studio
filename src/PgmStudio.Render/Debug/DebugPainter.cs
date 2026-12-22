using PgmStudio.Geom;

namespace PgmStudio.Render.Debug;

/// <summary>One entry of a debug picture's legend.</summary>
internal readonly record struct DebugKey(string Color, string Text, bool Hatch);

/// <summary>Draws a <see cref="DebugBoard"/> on a canvas, the ground first and the marks last.</summary>
internal sealed class DebugPainter
{
    private const int Margin = 34;
    private const string VoidColor = "#1d2030";
    private const string FlatColor = "#b4b4b4";
    private const string AirColor = "#eef1f6";

    private readonly DebugBoard board;
    private readonly DebugView view;
    private readonly ColumnRect crop;
    private readonly int cell, head;
    private readonly List<DebugKey> shownLegend;

    public DebugPainter(DebugBoard board, DebugView view)
    {
        if (board.Plane != DebugPlane.Plan)
        {
            board = board.Upright();
            if (view.Crop is { } asked) view = view with { Crop = new ColumnRect(asked.MinX, 1 - asked.MaxZ, asked.MaxX, 1 - asked.MinZ) };
        }
        (this.board, this.view) = (board, view);
        crop = CropOf(board, view);
        if (crop.IsEmpty) crop = new ColumnRect(0, 0, 16, 16);
        cell = view.CellPixels > 0 ? view.CellPixels : AutoCell(crop.Width);

        Legend = LegendOf(board);
        shownLegend = view.Legend ? Legend : [];
        head = board.Title.Length > 0 ? 22 : 0;
        var bare = !view.Rulers && shownLegend.Count == 0 && head == 0;
        var offset = view.Rulers ? 0 : bare ? Margin : Margin - 4;
        var tail = bare ? 0 : 10;
        var legendHeight = shownLegend.Count == 0 ? 0 : 10 + shownLegend.Count * 18;
        Frame = new DebugFrame(offset, offset, crop.Width * cell + Margin + tail - offset,
            Margin + head + crop.Depth * cell + tail + legendHeight - offset);
    }

    /// <summary>The drawing coordinates the picture takes.</summary>
    public DebugFrame Frame { get; }

    /// <summary>What each colour stands for, whether or not the picture draws it.</summary>
    public List<DebugKey> Legend { get; }

    /// <summary>The largest cell whose plot stays within a number of pixels, at least one.</summary>
    public int CellWithin(int pixels) => Math.Max(1, (pixels - Margin * 2) / Math.Max(crop.Width, crop.Depth));

    private int Left(int x) => Margin + (x - crop.MinX) * cell;
    private int Top(int z) => Margin + (z - crop.MinZ) * cell;
    private double MiddleX(int x) => Margin + (x - crop.MinX + 0.5) * cell;
    private double MiddleZ(int z) => Margin + (z - crop.MinZ + 0.5) * cell;

    public void Paint(DebugCanvas canvas)
    {
        if (head > 0) canvas.Text(Margin, 20, board.Title, new DebugInk("#111", 15));

        canvas.Shifted(head, () =>
        {
            canvas.Clipped(Margin, Margin, crop.Width * cell, crop.Depth * cell, () => PaintPlot(canvas));
            if (view.Rulers) DrawRulers(canvas);
        });
        DrawLegend(canvas, shownLegend, Margin, Margin + head + crop.Depth * cell + 18);
    }

    private void PaintPlot(DebugCanvas canvas)
    {
        canvas.Crisp(() => DrawGround(canvas));
        DrawCovered(canvas);
        canvas.Crisp(() =>
        {
            foreach (var set in board.ColumnSets.Where(set => !set.Ground)) DrawColumns(canvas, set);
        });
        if (view.Grid) DrawGrid(canvas);
        if (view.Numbers && board.Heights is not null) DrawNumbers(canvas, board.Heights);

        foreach (var edges in board.EdgeSets) DrawEdges(canvas, edges);
        foreach (var region in board.Regions) DrawRegion(canvas, region);
        foreach (var path in board.Paths) DrawPath(canvas, path);
        foreach (var distance in board.Distances) DrawDistance(canvas, distance);
        foreach (var mark in board.Marks) DrawMark(canvas, mark);
    }

    /// <summary>The blocks a view shows: its crop, or the whole board.</summary>
    public static ColumnRect CropOf(DebugBoard board, DebugView view) => view.Crop ?? Extent(board);

    private static ColumnRect Extent(DebugBoard board)
    {
        var bounds = new List<ColumnRect>(board.Ground);
        if (board.Heights is { Count: > 0 } heights) bounds.Add(ColumnRect.Around(heights.Keys));
        foreach (var painted in board.ColumnSets.Where(set => set.Ground && set.Blocks.Count > 0)) bounds.Add(ColumnRect.Around(painted.Blocks));
        bounds.AddRange(board.Regions.Select(region => region.Blocks));
        foreach (var path in board.Paths.Where(path => path.Blocks.Count > 0))
            bounds.Add(ColumnRect.Around(path.Blocks));
        foreach (var mark in board.Marks) bounds.Add(new ColumnRect(mark.X, mark.Z, mark.X + 1, mark.Z + 1));
        foreach (var edges in board.EdgeSets.Where(set => set.Edges.Count > 0))
            bounds.Add(ColumnRect.Around(edges.Edges.Select(edge => (edge.Inside.X, edge.Inside.Z))));
        return bounds.Count == 0 ? default : bounds.Aggregate((all, next) => all.Around(next));
    }

    private static int AutoCell(int widthBlocks) => widthBlocks switch
    {
        <= 48 => 28,
        <= 96 => 16,
        <= 200 => 8,
        <= 400 => 4,
        _ => 2,
    };

    private static int NumberEvery(int cell) => cell >= 14 ? 1 : (24 + cell - 1) / cell;

    private void DrawGround(DebugCanvas canvas)
    {
        canvas.Fill(Left(crop.MinX), Top(crop.MinZ), crop.Width * cell, crop.Depth * cell, board.Plane == DebugPlane.Plan ? VoidColor : AirColor);

        var tones = GroundTones();
        if (board.Heights is null && tones is null)
        {
            foreach (var rect in board.Ground)
                if (rect.Intersect(crop) is { } shown)
                    canvas.Fill(Left(shown.MinX), Top(shown.MinZ), shown.Width * cell, shown.Depth * cell, FlatColor);
            return;
        }

        var heights = board.Heights ?? new Dictionary<(int X, int Z), int>();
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
            if (tones is not null && tones.TryGetValue((x, z), out var rgb))
            {
                var shade = 1 + (lit - 1) * 0.5;
                int Channel(int shift) => Math.Clamp((int)Math.Round(((rgb >> shift) & 0xff) * shade), 0, 255);
                return $"#{Channel(16):x2}{Channel(8):x2}{Channel(0):x2}";
            }
            if (!hasHeight || board.Tones is not null) return null;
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
                if (runColor is not null) canvas.Fill(Left(runStart), Top(z), (x - runStart) * cell, cell, runColor);
                runStart = x;
                runColor = color;
            }
        }
    }

    private IReadOnlyDictionary<(int X, int Z), int>? GroundTones()
    {
        var sets = board.ColumnSets.Where(set => set.Ground).ToList();
        if (sets.Count == 0) return board.Tones;
        var tones = board.Tones?.ToDictionary() ?? [];
        foreach (var set in sets)
            foreach (var column in set.Blocks)
                tones[column] = Convert.ToInt32(set.Color.TrimStart('#'), 16);
        return tones;
    }

    private static int At(IReadOnlyDictionary<(int X, int Z), int> heights, int x, int z, int fallback) =>
        heights.TryGetValue((x, z), out var height) ? height : fallback;

    private void DrawColumns(DebugCanvas canvas, DebugColumns set)
    {
        var blocks = set.Blocks as ISet<(int X, int Z)> ?? new HashSet<(int X, int Z)>(set.Blocks);
        foreach (var (x, z, length) in RowsOf(blocks.Contains)) canvas.Fill(Left(x), Top(z), length * cell, cell, set.Color, set.Opacity);
    }

    private void DrawCovered(DebugCanvas canvas)
    {
        foreach (var (x, z, length) in RowsOf(board.Covered.Contains)) canvas.Roof(Left(x), Top(z), length * cell, cell);
    }

    private IEnumerable<(int X, int Z, int Length)> RowsOf(Func<(int X, int Z), bool> holds)
    {
        for (var z = crop.MinZ; z < crop.MaxZ; z++)
        {
            int? start = null;
            for (var x = crop.MinX; x <= crop.MaxX; x++)
            {
                var inside = x < crop.MaxX && holds((x, z));
                if (inside) start ??= x;
                else if (start is { } from)
                {
                    yield return (from, z, x - from);
                    start = null;
                }
            }
        }
    }

    private void DrawGrid(DebugCanvas canvas)
    {
        var every = cell >= 12 ? 1 : 8;
        static DebugPen Pen(int at) => at % 16 == 0 ? new DebugPen("#000", 1.2, 0.35) : new DebugPen("#000", 0.6, 0.13);
        for (var x = crop.MinX; x <= crop.MaxX; x++)
            if (x % every == 0) canvas.Line(Left(x), Top(crop.MinZ), Left(x), Top(crop.MaxZ), Pen(x));
        for (var z = crop.MinZ; z <= crop.MaxZ; z++)
            if (z % every == 0) canvas.Line(Left(crop.MinX), Top(z), Left(crop.MaxX), Top(z), Pen(z));
    }

    private void DrawNumbers(DebugCanvas canvas, IReadOnlyDictionary<(int X, int Z), int> heights)
    {
        var every = NumberEvery(cell);
        var size = every == 1 ? Math.Clamp(cell * 0.52, 9, 18) : 10;
        var ink = new DebugInk("#fff", size, DebugAnchor.Middle, Halo: "#000", HaloWidth: size * 0.22, HaloOpacity: 0.8);
        for (var z = crop.MinZ; z < crop.MaxZ; z++)
        {
            if (z % every != 0) continue;
            for (var x = crop.MinX; x < crop.MaxX; x++)
                if (x % every == 0 && heights.TryGetValue((x, z), out var height))
                    canvas.Text(MiddleX(x), MiddleZ(z) + size * 0.35, $"{height}", ink);
        }
    }

    private const double RegionStroke = 2.5;

    private const double RegionInset = RegionStroke / 2;

    private void DrawRegion(DebugCanvas canvas, DebugRegion region)
    {
        var blocks = region.Blocks;
        canvas.Box(Left(blocks.MinX) + RegionInset, Top(blocks.MinZ) + RegionInset, Math.Max(0, blocks.Width * cell - 2 * RegionInset),
            Math.Max(0, blocks.Depth * cell - 2 * RegionInset), region.Filled ? region.Color : null, region.Filled ? 0.2 : 1, region.Color, RegionStroke);
        if (view.Labels && region.Label.Length > 0)
            canvas.Text(Left(blocks.MinX) + 4, Top(blocks.MinZ) + 13, region.Label, new DebugInk(region.Color, 12, Halo: "#fff"));
    }

    private void DrawEdges(DebugCanvas canvas, DebugEdges set)
    {
        if (set.Edges.Count == 0) return;
        var width = Math.Max(1.5, cell * 0.1);
        var inset = width / 2;
        var strokes = new List<(double, double, double, double)>();
        foreach (var line in Lines(set.Edges))
        {
            var before = line.ReachesBefore ? inset : 0;
            var after = line.ReachesAfter ? inset : 0;
            if (line.FromX == line.ToX)
            {
                var x = Left(line.FromX) + line.Inward * inset;
                strokes.Add((x, Top(line.FromZ) - before, x, Top(line.ToZ) + after));
            }
            else
            {
                var z = Top(line.FromZ) + line.Inward * inset;
                strokes.Add((Left(line.FromX) - before, z, Left(line.ToX) + after, z));
            }
        }
        canvas.Lines(strokes, new DebugPen(set.Color, width, Dash: set.Dashed ? (5, 3) : null));
        if (!view.Labels || set.Tag.Length == 0) return;
        var corner = set.Edges.Select(edge => edge.Inside).MinBy(column => (column.Z, column.X));
        canvas.Text(Left(corner.X) + 3, Top(corner.Z) + 11, set.Tag, new DebugInk(set.Color, 10, Bold: false, Halo: "#fff"));
    }

    private static IEnumerable<EdgeLine> Lines(IEnumerable<BlockEdge> edges)
    {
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

    private void DrawPath(DebugCanvas canvas, DebugPath path)
    {
        var thin = Math.Max(1.5, cell * 0.12);

        for (var index = 1; index < path.Blocks.Count; index++)
        {
            var roofed = path.Roofed is { } flags && index < flags.Count && flags[index];
            var (from, to) = (path.Blocks[index - 1], path.Blocks[index]);
            var color = path.SegmentColors is { } colors && index < colors.Count && colors[index].Length > 0 ? colors[index] : path.Color;
            canvas.Line(MiddleX(from.X), MiddleZ(from.Z), MiddleX(to.X), MiddleZ(to.Z),
                new DebugPen(color, roofed ? thin * 2 : thin, roofed ? 1 : 0.8, path.Dashed ? (6, 4) : null, Round: true));
        }
    }

    private void DrawDistance(DebugCanvas canvas, DebugDistance distance)
    {
        double fromX = MiddleX(distance.From.X), fromY = MiddleZ(distance.From.Z);
        double toX = MiddleX(distance.To.X), toY = MiddleZ(distance.To.Z);
        canvas.Line(fromX, fromY, toX, toY, new DebugPen(distance.Color, 2, Arrows: true));
        if (distance.Label.Length == 0) return;

        var boxWidth = distance.Label.Length * canvas.CharacterWidth(12) + 8;
        double middleX = (fromX + toX) / 2, middleY = (fromY + toY) / 2;
        canvas.Box(middleX - boxWidth / 2, middleY - 9, boxWidth, 18, "#fff", 1, distance.Color, 1.5);
        canvas.Text(middleX, middleY + 4.5, distance.Label, new DebugInk(distance.Color, 12, DebugAnchor.Middle));
    }

    private void DrawMark(DebugCanvas canvas, DebugMark mark)
    {
        double x = MiddleX(mark.X), y = MiddleZ(mark.Z);
        var radius = Math.Max(5, cell * 0.45);
        switch (mark.Shape)
        {
            case DebugMarkShape.Square: canvas.Box(x - radius, y - radius, radius * 2, radius * 2, mark.Color, 0.55, "#000", 2); break;
            case DebugMarkShape.Ring: canvas.Dot(x, y, radius, null, mark.Color, 3); break;
            default: canvas.Dot(x, y, radius * 0.7, mark.Color, "#000", 1.5); break;
        }
        if (view.Labels && mark.Label.Length > 0)
            canvas.Text(x + radius + 3, y + 4, mark.Label, new DebugInk("#000", 12, Halo: "#fff"));
    }

    private void DrawRulers(DebugCanvas canvas)
    {
        var (across, down, sign) = board.Plane switch
        {
            DebugPlane.CutAlongX => ("x", "y", -1),
            DebugPlane.CutAlongZ => ("z", "y", -1),
            _ => ("x", "z", 1),
        };
        canvas.Text(4, 14, $"{across} → {down} {(sign < 0 ? "↑" : "↓")}", new DebugInk("#333", 11));
        var step = Math.Max(1, (int)Math.Ceiling(46.0 / cell));
        step = step <= 1 ? 1 : step <= 2 ? 2 : step <= 5 ? 5 : step <= 10 ? 10 : step <= 16 ? 16 : step <= 32 ? 32 : 64;
        for (var x = crop.MinX; x < crop.MaxX; x++)
            if (x % step == 0) canvas.Text(MiddleX(x), Margin - 8, $"{x}", new DebugInk("#333", 11, DebugAnchor.Middle, Bold: false));
        for (var z = crop.MinZ; z < crop.MaxZ; z++)
            if (z % step == 0) canvas.Text(Margin - 5, MiddleZ(z) + 4, $"{sign * z}", new DebugInk("#333", 11, DebugAnchor.End, Bold: false));
    }

    private static List<DebugKey> LegendOf(DebugBoard board)
    {
        var legend = new List<DebugKey>();
        if (board.Covered.Count > 0) legend.Add(new DebugKey("#7b2fa8", "roofed: a block over the head", true));
        foreach (var label in board.ColumnSets.Select(set => (set.Color, set.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add(new DebugKey(label.Color, label.Label, false));
        foreach (var key in board.Keys) legend.Add(new DebugKey(key.Color, key.Text, false));
        foreach (var label in board.Regions.Select(region => (region.Color, Label: region.Kind ?? region.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add(new DebugKey(label.Color, label.Label, false));
        foreach (var label in board.EdgeSets.Select(set => (set.Color, set.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add(new DebugKey(label.Color, label.Label, false));
        foreach (var label in board.Paths.Select(path => (path.Color, path.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add(new DebugKey(label.Color, label.Label, false));
        foreach (var label in board.Marks.Select(mark => (mark.Color, mark.Label)).Distinct().Where(pair => pair.Label.Length > 0))
            legend.Add(new DebugKey(label.Color, label.Label, false));
        return legend.GroupBy(entry => entry.Text).Select(group => group.First()).Take(12).ToList();
    }

    /// <summary>Draws legend entries one under another, the first with its baseline at <paramref name="top"/>.</summary>
    public static void DrawLegend(DebugCanvas canvas, IEnumerable<DebugKey> legend, int left, int top)
    {
        foreach (var (color, text, hatch) in legend)
        {
            if (hatch) canvas.Roof(left, top - 10, 14, 12);
            canvas.Box(left, top - 10, 14, 12, hatch ? null : color, 1, color, 1.5);
            canvas.Text(left + 22, top, text, new DebugInk("#111", 12, Bold: false));
            top += 18;
        }
    }
}
