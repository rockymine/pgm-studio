using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Brushes;

/// <summary>How a channel is banked and how its bed is cut, a band with its own width and depth.</summary>
public enum ChannelForm
{
    /// <summary>A clean, uniform width the whole way, deepest on the centerline — a dug canal.</summary>
    Canal,
    /// <summary>The band with its width wandered by a noise field, so the shoreline is organic, not ruled.</summary>
    Natural,
    /// <summary>A course that beads along its length — the width pinches and swells on a fixed beat down the
    /// arc (never wider than the nominal, pinching to half it), and the fluid runs shallower throughout, so it
    /// reads as a stream running out into a string of riffles rather than one even channel.</summary>
    Stream,
}

/// <summary>One cell a channel carves: where it is, and how deep the bed is cut below the line there —
/// deepest on the centerline, one block at the shore.</summary>
public readonly record struct BedCell(int X, int Z, int Depth);

/// <summary>The bed a drawn channel cuts: a depth for each cell, deepest on the line and one block at the edge.</summary>
public static class FluidBed
{
    private const double StreamBeat = 0.42;    // radians of the width sine per block of arc — a pinch every ~π/beat ≈ 7.5 blocks
    private const double StreamDepth = 0.6;    // a stream runs this much of a canal's depth throughout
    private const int WidthNoiseScale = 5;     // blocks per wander of the natural/stream edge wobble

    /// <summary>The cells the channel through <paramref name="points"/> carves, each with the depth its bed is
    /// cut to below the line. <paramref name="radius"/> is the nominal half-width, <paramref name="depth"/>
    /// the deepest cut on the centerline, and <paramref name="edge"/> the amplitude of the width wobble a natural
    /// or stream form carries (in blocks).</summary>
    public static IEnumerable<BedCell> Cells(
        IReadOnlyList<double[]> points, double radius, double depth, ChannelForm form, double edge, uint seed,
        LineEnds ends = LineEnds.Square)
    {
        var centreline = Centreline.Of(points);
        if (centreline.Count < 2 || radius <= 0 || depth <= 0) yield break;

        var reach = (int cx, int cz, PolylineHit hit) => WidthAt(form, radius, edge, cx, cz, hit, seed);
        foreach (var (x, z, hit) in Shape.Line(centreline, radius + Math.Max(0, edge) + 1, ends: ends).Hits(reach))
        {
            var here = WidthAt(form, radius, edge, x, z, hit, seed);
            if (here <= 0) continue;

            // How far this cell sits from the centerline, as a fraction of the local half-width: 0 on the line,
            // 1 at the shore. The bowl is deepest at 0 and one block deep at 1.
            var offset = Math.Clamp(hit.Distance / here, 0, 1);
            var bowl = 1 - offset * offset;
            // A stream runs shallow throughout, not just at its ends — its whole length is a riffle.
            var run = form == ChannelForm.Stream ? StreamDepth : 1.0;

            var cellDepth = (int)Math.Round(1 + (depth - 1) * bowl * run);
            yield return new BedCell(x, z, Math.Max(1, cellDepth));
        }
    }

    /// <summary>The cells a pool fills inside <paramref name="ring"/>, each with the depth its bed is cut to
    /// below the line. The same bowl a channel cuts, measured inward from the shore instead of out from
    /// a centerline: one block deep at the ring and full <paramref name="depth"/> once
    /// <paramref name="shelf"/> blocks in, so a harbour shelves off its quays rather than dropping to a
    /// trench at the wall. A ring narrower than twice the shelf never reaches full depth, which is what a
    /// shallow pool is.</summary>
    public static IEnumerable<BedCell> PoolCells(
        IReadOnlyList<double[]> ring, double shelf, double depth, double edge, uint seed)
    {
        if (ring.Count < 3 || depth <= 0) yield break;
        var reach = Math.Max(1.0, shelf);

        foreach (var (x, z, inset) in RingCells(ring, edge, seed))
        {
            var bowl = Math.Clamp(inset / reach, 0, 1);
            yield return new BedCell(x, z, Math.Max(1, (int)Math.Round(1 + (depth - 1) * bowl)));
        }
    }

    /// <summary>Every cell inside a basin's <paramref name="ring"/>, with a pool's natural edge: the most the basin can wet.</summary>
    public static IEnumerable<Column> BasinCells(IReadOnlyList<double[]> ring, double edge, uint seed) =>
        ring.Count < 3 ? [] : RingCells(ring, edge, seed).Select(cell => new Column(cell.X, cell.Z));

    // Every cell inside the ring with how far into it that cell stands, in blocks. A natural edge wobbles the
    // boundary in and out by `edge` blocks so a lake does not read as a ruled polygon; the wobble is a value
    // field on the cell, the same one a channel's width carries, so the two edges are the same roughness at
    // the same setting. The inset rides along because the caller's bowl is a function of it and computing the
    // distance twice for one cell is the same walk twice.
    private static IEnumerable<(int X, int Z, double Inset)> RingCells(
        IReadOnlyList<double[]> ring, double edge, uint seed)
    {
        var (minX, minZ, maxX, maxZ) = Rectangle.Around(ring.Select(point => (point[0], point[1])));
        var slack = Math.Max(0, edge) + 1;
        var outline = Cast(ring);
        var closed = Closed(ring);
        for (var x = (int)Math.Floor(minX - slack); x <= (int)Math.Ceiling(maxX + slack); x++)
        for (var z = (int)Math.Floor(minZ - slack); z <= (int)Math.Ceiling(maxZ + slack); z++)
        {
            var wobble = edge <= 0 ? 0 : Shore(edge).At(x, z, SeedOf(seed));
            var reach = Polyline.Nearest(closed, x + 0.5, z + 0.5).Distance;
            var inset = Polygon.Contains(outline, x + 0.5, z + 0.5) ? reach : -reach;
            if (inset + wobble > 0) yield return (x, z, Math.Max(0, inset + wobble));
        }
    }

    private static Roughness Shore(double edge) => new(edge / 2, WidthNoiseScale, Whole: true);

    private static int SeedOf(uint seed) => unchecked((int)(seed + 5));

    private static List<double[]> Closed(IReadOnlyList<double[]> ring)
        => [.. ring, ring[0]];

    private static List<IReadOnlyList<double>> Cast(IReadOnlyList<double[]> ring)
        => [.. ring.Select(point => (IReadOnlyList<double>)point)];

    // The half-width the fluid reaches at a cell. A canal holds the nominal
    // radius. A natural edge wobbles it by an absolute amount (a value field, ±edge blocks). A stream beads: the
    // width runs a rectified sine along the arc — pinching to half the radius and swelling back to it on a fixed
    // beat — with the same small wobble on top, so it narrows and widens down its length rather than tapering once.
    private static double WidthAt(ChannelForm form, double radius, double edge, int x, int z, PolylineHit hit, uint seed)
    {
        var wobble = Shore(edge).At(x, z, SeedOf(seed));
        return form switch
        {
            ChannelForm.Natural => radius + 2 * wobble,
            ChannelForm.Stream  => radius * (0.5 + 0.5 * Math.Abs(Math.Sin(hit.Arc * StreamBeat))) + wobble,
            _                   => radius,
        };
    }
}
