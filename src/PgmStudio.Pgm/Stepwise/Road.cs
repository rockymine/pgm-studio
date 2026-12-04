using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Stepwise;

/// <summary>How a road is laid.</summary>
/// <param name="Width">The ribbon's full width across the line, in blocks.</param>
/// <param name="Thickness">The ribbon's thickness, in courses, down from the line's height.</param>
/// <param name="Bedded">Whether the ground under the ribbon is filled down to what stands below it.</param>
/// <param name="Leaves">The road place this one branches from, laid by an earlier step: the branch's first knot moves
/// onto the nearest point of that road's line. Null for a road that leaves none.</param>
public sealed record RoadParameters(double Width = 4, int Thickness = 2, bool Bedded = true, string? Leaves = null);

/// <summary>A road laid through the ground along a <c>road</c> line place: a ribbon along a natural spline through
/// its knots, each knot at the centre of its block and at its own height.</summary>
public static class Road
{
    /// <summary>How far apart a road's line is sampled where a branch looks for the point it leaves from, in
    /// blocks.</summary>
    public const double LineStep = 0.25;

    /// <summary>How far under a whole block a height on the line may fall and still lie in that block's course: the
    /// error the spline's arithmetic leaves on a run of knots at one height.</summary>
    public const double HeightTolerance = 1e-9;

    /// <summary>Samples of the ribbon per block of the line's length.</summary>
    public const int SamplesPerBlock = 5;

    /// <summary>The name of the step that lays the road place <paramref name="placeId"/>.</summary>
    public static string StepName(string placeId) => $"road {placeId}";

    /// <summary>The step that lays the road place <paramref name="placeId"/>. The ribbon is laid along the whole
    /// line, every block folded onto the drawn part, so a road crossing a seam is the same seen from either side;
    /// a bedded road then fills every column it stands in down to the ground below it. Throws, when it runs, for a
    /// place that is not a road line with a height at every knot, and for a road it leaves that no earlier step
    /// laid.</summary>
    public static GroundStep Lay(string placeId, RoadParameters parameters) => new(StepName(placeId), (volume, record, writer) =>
    {
        writer.Read(placeId);
        if (parameters.Leaves is { } leaves) writer.Read(leaves);
        var line = Line(volume.Board, record, placeId, parameters.Leaves);
        foreach (var (x, y, z) in Ribbon(line, parameters.Width))
            for (var course = y - parameters.Thickness + 1; course <= y; course++)
                writer.Place(x, course, z, GroundVolume.Stone);
        if (parameters.Bedded) Bed(volume, record, writer);
    });

    /// <summary>The spline the road place <paramref name="placeId"/> is laid along. A road whose first knot lies on
    /// the board's centre, where the symmetry leaves it in place, runs on through the centre into its first image, so
    /// the line is one curve across the seam. A branch of <paramref name="leaves"/> starts at the point of that road's
    /// line nearest its first knot, on the drawn part, at that point's course.</summary>
    public static BezierSpline Line(StepwiseBoard board, GroundRecord record, string placeId, string? leaves)
    {
        var knots = Knots(board, placeId);
        if (leaves is not null)
        {
            var left = record.Entry(StepName(leaves))
                ?? throw new ArgumentException($"the road '{placeId}' leaves '{leaves}', which no earlier step laid", nameof(leaves));
            var from = Nearest(board, Line(board, record, leaves, left.Read.Count > 1 ? left.Read[1] : null), knots[0]);
            knots[0] = new Vec3(from.X, Course(from.Y), from.Z);
        }
        else if (board.Images > 1 && Enumerable.Range(1, board.Images - 1).All(image =>
                     Symmetry.Point(knots[0].X, knots[0].Z, board.Symmetry, board.CentreX, board.CentreZ, image) is var (ix, iz)
                     && Math.Abs(ix - knots[0].X) < 1e-9 && Math.Abs(iz - knots[0].Z) < 1e-9))
        {
            var turned = knots.Skip(1).Reverse().Select(knot =>
                Symmetry.Point(knot.X, knot.Z, board.Symmetry, board.CentreX, board.CentreZ, 1) is var (ix, iz)
                    ? new Vec3(ix, knot.Y, iz) : knot);
            knots = [.. turned, .. knots];
        }
        return new BezierSpline(knots);
    }

    /// <summary>The points of <paramref name="line"/> about <see cref="LineStep"/> apart, from its first knot to its
    /// last.</summary>
    public static IReadOnlyList<Vec3> Sampled(BezierSpline line)
    {
        return line.Sample(Math.Max(2, (int)(line.Length / LineStep)));
    }

    /// <summary>The blocks of a ribbon <paramref name="width"/> wide along <paramref name="line"/>, each at the
    /// course of the line's height where it was laid: <see cref="SamplesPerBlock"/> samples a block of the line,
    /// each laying the blocks under a run of points square to the line through it. Throws for a line of 5 blocks
    /// or shorter.</summary>
    public static IEnumerable<(int X, int Y, int Z)> Ribbon(BezierSpline line, double width)
    {
        var length = line.Length;
        if (length <= 5) throw new ArgumentException("a road must be longer than 5 blocks", nameof(line));
        var samples = (int)(SamplesPerBlock * length);
        var across = Spaced(-width / 2, width / 2, Math.Max(2, (int)Math.Ceiling(width * 3)));
        for (var i = 0; i < samples; i++)
        {
            var at = line.Point((double)i / samples * line.Segments);
            var ahead = line.Point((i + 1e-4) / samples * line.Segments);
            var (dx, dz) = (at.X - ahead.X, at.Z - ahead.Z);
            var norm = double.Hypot(dx, dz);
            if (norm == 0) norm = 1e-9;
            (dx, dz) = (dx / norm, dz / norm);
            var y = Course(at.Y);
            var cells = new HashSet<(int X, int Z)>();
            foreach (var offset in across)
                cells.Add(((int)Math.Floor(at.X + -dz * offset), (int)Math.Floor(at.Z + dx * offset)));
            foreach (var (x, z) in cells) yield return (x, y, z);
        }
    }

    /// <summary>The course a height on the line lies in: the block it falls in, a height within
    /// <see cref="HeightTolerance"/> under a whole block taken as that block, so a run of knots at one height lays
    /// one course.</summary>
    public static int Course(double height) => (int)Math.Floor(height + HeightTolerance);

    private static Vec3[] Knots(StepwiseBoard board, string placeId)
    {
        var place = board.PlaceOf(placeId)
            ?? throw new ArgumentException($"the board has no place '{placeId}'", nameof(placeId));
        if (place.Kind != PlaceKinds.Road || place.Shape != PlaceShapes.Line || place.Points.Length < 2
            || place.Points.Any(point => point.Length < 3))
            throw new ArgumentException(
                $"the place '{placeId}' is not a road line of two knots or more, each with its height", nameof(placeId));
        return [.. place.Points.Select(point => new Vec3(point[0] + 0.5, point[2], point[1] + 0.5))];
    }

    private static Vec3 Nearest(StepwiseBoard board, BezierSpline line, Vec3 to)
    {
        Vec3? best = null;
        var bestDistance = double.MaxValue;
        foreach (var point in Sampled(line))
        {
            var (x, z) = ((int)Math.Floor(point.X), (int)Math.Floor(point.Z));
            if (x < board.Drawn.MinX || x >= board.Drawn.MaxX || z < board.Drawn.MinZ || z >= board.Drawn.MaxZ) continue;
            var distance = double.Hypot(point.X - to.X, point.Z - to.Z);
            if (distance < bestDistance) (best, bestDistance) = (point, distance);
        }
        return best ?? throw new ArgumentException("the road it leaves does not cross the drawn part");
    }

    // The ground under every column a road owns a block in, filled from the road's lowest block down to the next
    // block below it.
    private static void Bed(GroundVolume volume, GroundRecord record, StepWriter writer)
    {
        var roads = new HashSet<int> { record.Entries.Count };
        for (var i = 0; i < record.Entries.Count; i++)
            if (record.Entries[i].Read is [var first, ..] && volume.Board.PlaceOf(first)?.Kind == PlaceKinds.Road) roads.Add(i);
        var (board, drawn) = (volume.Board, volume.Board.Drawn);
        for (var x = drawn.MinX; x < drawn.MaxX; x++)
            for (var z = drawn.MinZ; z < drawn.MaxZ; z++)
            {
                var lowest = int.MaxValue;
                for (var y = board.Bottom; y < board.Bottom + board.Height && lowest == int.MaxValue; y++)
                    if (roads.Contains(volume.OwnerAt(x, y, z))) lowest = y;
                if (lowest == int.MaxValue) continue;
                for (var y = volume.GroundBelow(x, lowest - 1, z) + 1; y < lowest; y++) writer.Place(x, y, z, GroundVolume.Stone);
            }
    }

    // Count values from start to stop, evenly spaced, the last exactly stop.
    private static double[] Spaced(double start, double stop, int count)
    {
        var values = new double[count];
        var step = (stop - start) / (count - 1);
        for (var i = 0; i < count; i++) values[i] = i * step + start;
        values[^1] = stop;
        return values;
    }
}
