using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Build.Composition;

/// <summary>One box edge read off the compound filling it: its side, its length in cells and each piece's stretch with its part.</summary>
public sealed record BoxEdgeInterface(Side Edge, int LengthCells, IReadOnlyList<EdgeSpan> Intervals, IReadOnlyList<string> Parts)
{
    /// <summary>The stretch the piece of <paramref name="part"/> presents on this edge, or null.</summary>
    public EdgeSpan? Of(string part) => Intervals.Zip(Parts).Where(pair => pair.Second == part).Select(pair => (EdgeSpan?)pair.First).FirstOrDefault();
}

/// <summary>
/// The valid-edges <b>data model</b>: read a box's four edges as
/// <see cref="BoxEdgeInterface"/> <b>facts</b> off the compound filling it. It <b>observes; it does not
/// judge</b> — each edge carries the per-piece intervals on it. The <b>rules</b> that turn these facts into a dockability verdict — which edges are legal docks, which
/// parts never connect, how many a family demands — are the <see cref="DockingGate"/> over this model.
/// The box-perimeter sibling of the shape-relative boundary read (<see cref="CompoundEdges"/>): this reads the
/// box's four edge lines, that reads the shape's whole classified outline — the two agree wherever the shape
/// reaches the box edge.
/// </summary>
public static class BoxInterfaces
{
    /// <summary>The four edges of a <paramref name="boxW"/>×<paramref name="boxH"/> box as
    /// <see cref="BoxEdgeInterface"/> facts for the <paramref name="compound"/> filling it (box-local cells), its
    /// room included where it has one. Every edge is returned — the gate decides which are dockable.</summary>
    public static IReadOnlyList<BoxEdgeInterface> Of(Compound compound, int boxW, int boxH)
    {
        BoxEdgeInterface Edge(Side e, int length, Func<ColumnRect, bool> on, Func<ColumnRect, (int Start, int Len)> along)
        {
            var intervals = new List<(EdgeSpan Span, string Part)>();
            foreach (var (r, part) in compound.Pieces)
                if (on(r)) { var (start, len) = along(r); intervals.Add((new EdgeSpan(e, new Span(start, start + len)), part)); }
            intervals.Sort((a, b) => a.Span.Span.Min.CompareTo(b.Span.Span.Min));
            return new(e, length, [.. intervals.Select(i => i.Span)], [.. intervals.Select(i => i.Part)]);
        }
        (int, int) AlongX(ColumnRect r) => (r.MinX, r.Width);
        (int, int) AlongZ(ColumnRect r) => (r.MinZ, r.Depth);
        return
        [
            Edge(Side.North,    boxW, r => r.MinZ == 0, AlongX),
            Edge(Side.South, boxW, r => r.MinZ + r.Depth == boxH, AlongX),
            Edge(Side.West,   boxH, r => r.MinX == 0, AlongZ),
            Edge(Side.East,  boxH, r => r.MinX + r.Width == boxW, AlongZ),
        ];
    }

    /// <summary>An edge's per-piece stretches merged into contiguous runs, a gap between pieces keeping two runs.</summary>
    public static IReadOnlyList<EdgeSpan> Runs(IReadOnlyList<EdgeSpan> intervals)
    {
        var runs = new List<EdgeSpan>();
        foreach (var iv in intervals.OrderBy(i => i.Span.Min))
            if (runs.Count > 0 && iv.Span.Min <= runs[^1].Span.Max)
            {
                var last = runs[^1];
                runs[^1] = last with { Span = last.Span.Around(iv.Span) };
            }
            else runs.Add(iv);
        return runs;
    }
}
