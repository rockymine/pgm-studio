namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Arceon's loft: a surface drawn through a run of frames, each frame a line of clicked blocks. Every frame is
/// brought to the click count of the longest by sampling its own <see cref="BezierSpline"/> at even steps of
/// the parameter (a frame already that long keeps its clicks; a one-click frame is that click repeated), and
/// the j-th points of the frames are joined by a rail spline from the first frame to the last. The surface is
/// cut across the rails <c>5 × longest rail</c> times; each cut is the spline through the rails' points
/// there, sampled <c>perBlock</c> times a block of its length (two at least). A click names a block and the
/// curves run through its centre.
/// </summary>
public static class Loft
{
    /// <summary>The block under every sample, one per sample in the order drawn, so a block can repeat. A
    /// single frame lofts against itself. What a sample does to its column — stacking down to the ground
    /// below, or nothing where a mask keeps the column — is the caller's.</summary>
    public static List<(int X, int Y, int Z)> Blocks(IReadOnlyList<IReadOnlyList<Vec3>> frames, int perBlock = 3)
    {
        if (frames.Count == 0) throw new ArgumentException("A loft needs a frame.", nameof(frames));
        var centred = frames
            .Select(frame => frame.Select(click => click + new Vec3(0.5, 0.5, 0.5)).ToArray())
            .ToList();
        var points = Math.Max(2, centred.Max(frame => frame.Length));
        var resampled = centred.Select(frame => Resampled(frame, points)).ToList();
        if (resampled.Count == 1) resampled.Add(resampled[0]);

        var rails = Enumerable.Range(0, points)
            .Select(j => new BezierSpline([.. resampled.Select(frame => frame[j])]))
            .ToArray();
        var cuts = Math.Max(1, (int)(5 * rails.Max(rail => rail.Length)));
        var spans = resampled.Count - 1;

        var blocks = new List<(int X, int Y, int Z)>();
        var across = new Vec3[points];
        for (var cut = 0; cut <= cuts; cut++)
        {
            var at = (double)cut / cuts * spans;
            for (var j = 0; j < points; j++) across[j] = rails[j].Point(at);
            var section = new BezierSpline(across);
            foreach (var sample in section.Sample(Math.Max(2, (int)(section.Length * perBlock))))
                blocks.Add(((int)Math.Floor(sample.X), (int)Math.Floor(sample.Y), (int)Math.Floor(sample.Z)));
        }
        return blocks;
    }

    private static Vec3[] Resampled(Vec3[] frame, int points)
    {
        if (frame.Length == points) return frame;
        if (frame.Length == 1) return Enumerable.Repeat(frame[0], points).ToArray();
        return new BezierSpline(frame).Sample(points);
    }
}
