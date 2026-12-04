using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// The ground lofted out from a polyline's edge on the sides it states: frames of two points square to the line,
/// one on its edge at the line's own height and one a setback out and a rise up, with at most one shelf between
/// them, lofted in runs along the line.
/// A frame that meets ground an earlier standing shape laid ends on that ground's rim at its height.
/// </summary>
public static class SideLoft
{
    /// <summary>The least and the most between two stations along the edge, in blocks.</summary>
    public const double StationLeast = 3, StationMost = 5;

    /// <summary>How close two neighbouring frames' far points, and their edge points, may lie.</summary>
    public const double FarApart = 3, EdgeApart = 2.5;

    /// <summary>The most a far point climbs or falls from its neighbour's, a block of the distance between
    /// them: on an ordinary side and on one stating <c>dramatic</c>.</summary>
    public const double Climb = 0.8, DramaticClimb = 1.6;

    /// <summary>The shortest frame laid, edge to far point.</summary>
    public const double Shortest = 3;

    /// <summary>How far past its setback a frame runs on to reach laid ground, and to reach the land's
    /// edge.</summary>
    public const double RimReach = 8, EdgeReach = 4;

    /// <summary>How far past the land's edge a frame that reaches it is aimed.</summary>
    public const double Overshoot = 4;

    /// <summary>How far from laid ground the lofted columns are graded to its rim.</summary>
    public const int SeatReach = 3;

    /// <summary>The frames in one loft; each loft starts on the last frame of the one before.</summary>
    public const int LoftFrames = 7;

    private const double WalkStep = 0.5;

    /// <summary>Whether the shape states a side to loft: a polyline of two points or more with a readable
    /// <c>sides</c>.</summary>
    public static bool Is(SketchShape shape)
        => shape.Sides is { } sides && (sides.Left ?? sides.Right) is not null && Unread(shape) is null;

    /// <summary>Why a stated <c>sides</c> is not read, or null where it is or none is stated.</summary>
    public static string? Unread(SketchShape shape)
    {
        if (shape.Sides is not { } sides) return null;
        if (shape.Type != ShapeKinds.Polyline || shape.Vertices is not { Length: >= 2 })
            return "states `sides` and is not a polyline of two points or more";
        foreach (var side in new[] { sides.Left, sides.Right })
            if (side is not null && (!Range(side.Setback) || !Range(side.Rise)))
                return "states a side whose `setback` and `rise` are not each `[least, most]`";
        return null;

        static bool Range(double[]? stated) => stated is { Length: 2 } && stated[0] <= stated[1];
    }

    /// <summary>One frame: its point on the line's edge, its far point, whether the far point stands on the rim
    /// of laid ground, and the shelf between the two where the side states one and the station drew one.</summary>
    public sealed record Frame(Vec3 Edge, Vec3 Far, bool OnRim, Vec3? Shelf = null)
    {
        /// <summary>The frame's points from the edge out: two, or three with a shelf.</summary>
        public Vec3[] Points => Shelf is { } shelf ? [Edge, shelf, Far] : [Edge, Far];
    }

    /// <summary>The share of a shelved side's stations that draw a shelf.</summary>
    public const double ShelfChance = 0.5;

    /// <summary>How far along a frame, and how far up it, a shelf lies: the least and the most, as shares of
    /// the frame's run and of its climb.</summary>
    public const double ShelfLeast = 0.3, ShelfMost = 0.7;

    /// <summary>The frames of one side of <paramref name="centerline"/>, in order along it. A point's
    /// <c>Y</c> is the course its column tops at.</summary>
    /// <param name="centerline">The line's dense curve, each point <c>[x, z]</c>.</param>
    /// <param name="halfWidth">The line's half-width, which is where its edge lies.</param>
    /// <param name="left">Whether the side is on the left of the line as it is drawn, or on the right.</param>
    /// <param name="side">The setback and the rise the far points are drawn from.</param>
    /// <param name="rng">The row the stations, setbacks and rises are drawn from.</param>
    /// <param name="top">The course the ground tops at in a column, or null where there is none.</param>
    /// <param name="laid">Whether a column is ground an earlier standing shape laid.</param>
    /// <param name="own">Whether a column is the line's own band.</param>
    public static List<Frame> Frames(IReadOnlyList<double[]> centerline, double halfWidth, bool left, SketchSide side,
        Rng rng, Func<int, int, int?> top, Func<int, int, bool> laid, Func<int, int, bool> own)
    {
        var frames = new List<Frame>();
        var length = Polyline.Length(centerline);
        if (length <= 0) return frames;
        var climb = side.Dramatic ? DramaticClimb : Climb;

        foreach (var station in Stations(length, rng))
        {
            var (at, along) = At(centerline, station);
            var normal = left ? (X: along.Z, Z: -along.X) : (X: -along.Z, Z: along.X);
            var setback = rng.Range(side.Setback![0], side.Setback[1]);
            var rise = Math.Round(rng.Range(side.Rise![0], side.Rise[1]), MidpointRounding.AwayFromZero);
            // The line's height is read on its own band where it has one: at an end of the line, where the
            // band is cut square through the point, from up to a block back along it.
            var inward = station < length / 2 ? 1 : -1;
            var read = at;
            for (var back = WalkStep; halfWidth > 0 && !own(Cell(read.X), Cell(read.Z)) && back <= 1; back += WalkStep)
                read = (at.X + along.X * back * inward, at.Z + along.Z * back * inward);
            // A shelved side draws for every station, laid or not, so leaving a frame out moves no other.
            var shelved = side.Shelf && rng.Chance(ShelfChance);
            var (shelfOut, shelfUp) = side.Shelf ? (rng.Range(ShelfLeast, ShelfMost), rng.Range(ShelfLeast, ShelfMost)) : (0, 0);
            if (top(Cell(read.X), Cell(read.Z)) is not { } course) continue;

            var edge = (X: at.X + normal.X * halfWidth, Z: at.Z + normal.Z * halfWidth);
            (double X, double Z) Out(double distance) => (edge.X + normal.X * distance, edge.Z + normal.Z * distance);

            // What lies within reach, walking out from the edge: laid ground, or the end of the land.
            (double Distance, int X, int Z)? rim = null;
            double? landEnds = null;
            for (var distance = 1.0; distance <= setback + RimReach; distance += WalkStep)
            {
                var (x, z) = Out(distance);
                var (cellX, cellZ) = (Cell(x), Cell(z));
                if (top(cellX, cellZ) is null) { landEnds = distance - WalkStep; break; }
                if (laid(cellX, cellZ) && !own(cellX, cellZ)) { rim = (distance, cellX, cellZ); break; }
            }

            double reach, height;
            var onRim = false;
            if (rim is { } found)
            {
                if (found.Distance < Shortest) continue;
                (reach, height, onRim) = (found.Distance, top(found.X, found.Z)!.Value, true);
            }
            else if (landEnds is { } ends && ends <= setback + EdgeReach)
                (reach, height) = (Math.Max(setback, ends + Overshoot), course + rise);
            else (reach, height) = (setback, course + rise);

            var far = Out(reach);
            if (own(Cell(far.X), Cell(far.Z)) || reach < Shortest) continue;
            var frame = new Frame(Click(edge, course), Click(far, height), onRim);

            if (frames.Count > 0)
            {
                var before = frames[^1];
                if (Apart(frame.Far, before.Far) < FarApart || Apart(frame.Edge, before.Edge) < EdgeApart) continue;
                if (Behind(before, frame)) continue;

                var limit = climb * Apart(frame.Far, before.Far);
                var step = frame.Far.Y - before.Far.Y;
                if (Math.Abs(step) > limit && !onRim)
                    frame = frame with { Far = frame.Far with { Y = before.Far.Y + Math.Sign(step) * Math.Floor(limit) } };

                // Inside a bend the frames draw together: the far point is pulled in until the frame clears
                // the one before it.
                var pulled = reach;
                while (pulled > 2 && (Cross(before, frame) || Apart(frame.Far, before.Far) < FarApart / 2))
                {
                    pulled -= WalkStep;
                    frame = frame with { Far = Click(Out(pulled), frame.Far.Y), OnRim = false };
                }
                if (Cross(before, frame)) continue;
            }

            if (shelved)
            {
                var (farX, farZ) = (frame.Far.X + 0.5, frame.Far.Z + 0.5);
                var shelf = (edge.X + (farX - edge.X) * shelfOut, edge.Z + (farZ - edge.Z) * shelfOut);
                frame = frame with { Shelf = Click(shelf, Math.Round(course + (frame.Far.Y - course) * shelfUp, MidpointRounding.AwayFromZero)) };
            }

            frames.Add(frame);
        }

        // Laid ground is joined by a run of frames or by none.
        return [.. frames.Where((frame, at) => !frame.OnRim
            || at > 0 && frames[at - 1].OnRim || at + 1 < frames.Count && frames[at + 1].OnRim)];
    }

    /// <summary>The course each column tops at under the frames lofted in runs of <see cref="LoftFrames"/>.</summary>
    public static Dictionary<(int X, int Z), int> Columns(IReadOnlyList<Frame> frames)
    {
        var columns = new Dictionary<(int X, int Z), int>();
        for (var first = 0; first < frames.Count - 1; first += LoftFrames - 1)
        {
            var run = frames.Skip(first).Take(LoftFrames).Select(frame => (IReadOnlyList<Vec3>)frame.Points).ToList();
            if (run.Count < 2) break;
            foreach (var (x, y, z) in Loft.Blocks(run))
                if (!columns.TryGetValue((x, z), out var held) || y > held) columns[(x, z)] = y;
        }
        return columns;
    }

    private static IEnumerable<double> Stations(double length, Rng rng)
    {
        yield return 0;
        for (var at = rng.Range(StationLeast, StationMost); at < length - StationLeast / 2; at += rng.Range(StationLeast, StationMost))
            yield return at;
        yield return length;
    }

    private static ((double X, double Z) At, (double X, double Z) Along) At(IReadOnlyList<double[]> centerline, double arc)
    {
        var walked = 0.0;
        for (var at = 0; at < centerline.Count - 1; at++)
        {
            double dx = centerline[at + 1][0] - centerline[at][0], dz = centerline[at + 1][1] - centerline[at][1];
            var segment = Math.Sqrt(dx * dx + dz * dz);
            if (segment <= 0) continue;
            if (arc <= walked + segment || at == centerline.Count - 2)
            {
                var along = Math.Clamp((arc - walked) / segment, 0, 1);
                return ((centerline[at][0] + dx * along, centerline[at][1] + dz * along), (dx / segment, dz / segment));
            }
            walked += segment;
        }
        return ((centerline[0][0], centerline[0][1]), (1, 0));
    }

    private static int Cell(double at) => (int)Math.Floor(at);

    /// <summary>A plan point at a course as the block a loft is clicked on, whose centre the curve runs
    /// through.</summary>
    private static Vec3 Click((double X, double Z) at, double course) => new(at.X - 0.5, course, at.Z - 0.5);

    private static double Apart(Vec3 one, Vec3 other) => Math.Sqrt((one.X - other.X) * (one.X - other.X) + (one.Z - other.Z) * (one.Z - other.Z));

    /// <summary>Whether <paramref name="next"/>'s far point lands behind <paramref name="before"/>'s, seen
    /// along the line between their edge points.</summary>
    private static bool Behind(Frame before, Frame next)
    {
        double dx = next.Edge.X - before.Edge.X, dz = next.Edge.Z - before.Edge.Z;
        var norm = Math.Sqrt(dx * dx + dz * dz) + 1e-9;
        return ((next.Far.X - before.Far.X) * dx + (next.Far.Z - before.Far.Z) * dz) / norm < 1.0;
    }

    private static bool Cross(Frame one, Frame other)
    {
        static double Turn(Vec3 a, Vec3 b, Vec3 c) => (b.X - a.X) * (c.Z - a.Z) - (b.Z - a.Z) * (c.X - a.X);
        return Turn(one.Edge, one.Far, other.Edge) * Turn(one.Edge, one.Far, other.Far) < 0
            && Turn(other.Edge, other.Far, one.Edge) * Turn(other.Edge, other.Far, one.Far) < 0;
    }
}
