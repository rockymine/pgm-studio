using PgmStudio.Fields.Random;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>The ground lofted out from a polyline's edge on the sides it states, over rungs square to the line.</summary>
public static class SideLoft
{
    /// <summary>The least and the most between two stations along the edge, in blocks.</summary>
    public const double StationLeast = 3, StationMost = 5;

    /// <summary>How close two neighbouring rungs' far points, and their edge points, may lie.</summary>
    public const double FarApart = 3, EdgeApart = 2.5;

    /// <summary>The most a far point climbs or falls from its neighbour's, a block of the distance between
    /// them: on an ordinary side and on one stating <c>dramatic</c>.</summary>
    public const double Climb = 0.8, DramaticClimb = 1.6;

    /// <summary>The shortest rung laid, edge to far point.</summary>
    public const double Shortest = 3;

    /// <summary>How far past its setback a rung reaches for laid ground, and for the land's edge.</summary>
    public const double RimReach = 5, EdgeReach = 4;

    /// <summary>How far past the land's edge a rung that reaches it is aimed.</summary>
    public const double Overshoot = 4;

    /// <summary>How far a rung may aim across laid ground that hugs the line to reach the end of the land.</summary>
    public const double AimEdge = 15;

    /// <summary>How far from laid ground the lofted columns are graded to its rim.</summary>
    public const int SeatReach = 3;

    /// <summary>The rungs in one loft; each loft starts on the last rung of the one before.</summary>
    public const int LoftRungs = 7;

    /// <summary>How far out from the edge a side is measured for a bay, the share of the edge's own spacing
    /// the spacing out there falls under in one, and how far apart two bays lie along the line.</summary>
    public const double BayOut = 8, BayLeast = 0.7, BayApart = 6;

    /// <summary>How far either way along the line a bay's spacing is measured.</summary>
    private const double BaySpan = 2;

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

    private sealed record Rung(Shape Line, bool OnRim, bool Held)
    {
        public double[] Edge => Line.Points[0];
        public double[] Far => Line.Points[^1];

        public Rung To(params double[][] beyondEdge) => this with { Line = Shape.Line([Edge, .. beyondEdge], 0) };
    }

    /// <summary>The share of a shelved side's stations that draw a shelf.</summary>
    public const double ShelfChance = 0.5;

    /// <summary>The least and the most share of a rung's run and climb a shelf lies at.</summary>
    public const double ShelfLeast = 0.3, ShelfMost = 0.7;

    /// <summary>The rungs of one side in order along the line, each from its edge out, with a shelf or without.</summary>
    /// <param name="centerline">The line's dense curve, each point <c>[x, z]</c>.</param>
    /// <param name="halfWidth">Blocks from the line to its edge.</param>
    /// <param name="left">Whether the side is on the left of the line as drawn.</param>
    /// <param name="side">The setback and the rise the far points are drawn from.</param>
    /// <param name="rng">The row the stations, setbacks and rises are drawn from.</param>
    /// <param name="top">The course a column's ground tops at, null where none is.</param>
    /// <param name="laid">Whether a column is ground an earlier standing shape laid.</param>
    /// <param name="own">Whether a column is the line's own band.</param>
    public static List<Shape> Rungs(IReadOnlyList<double[]> centerline, double halfWidth, bool left, SketchSide side,
        Rng rng, Func<int, int, int?> top, Func<int, int, bool> laid, Func<int, int, bool> own)
    {
        var rungs = new List<Rung>();
        var length = Polyline.Length(centerline);
        if (length <= 0) return [];
        var climb = side.Dramatic ? DramaticClimb : Climb;
        var bays = Bays(centerline, halfWidth, left, length);

        foreach (var (station, forced) in Stations(length, rng, bays))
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
            if (rim is { } hugging && hugging.Distance < Shortest)
            {
                if (station <= 0 || station >= length) continue;
                var across = hugging.Distance;
                while (across <= AimEdge + WalkStep && top(Cell(Out(across).X), Cell(Out(across).Z)) is not null) across += WalkStep;
                var landAt = across - WalkStep;
                if (landAt <= Shortest || landAt > AimEdge) continue;
                (reach, height) = (landAt + Overshoot, course + rise);
            }
            else if (rim is { } found)
                (reach, height, onRim) = (found.Distance, top(found.X, found.Z)!.Value, true);
            else if (landEnds is { } ends && ends <= setback + EdgeReach)
                (reach, height) = (Math.Max(setback, ends + Overshoot), course + rise);
            else (reach, height) = (setback, course + rise);

            var far = Out(reach);
            if (own(Cell(far.X), Cell(far.Z)) || reach < Shortest) continue;
            var rung = new Rung(Shape.Line([[edge.X, edge.Z, course], [far.X, far.Z, height]], 0), onRim, forced);

            bool Crowded(Rung before) => Apart(rung.Far, before.Far) < FarApart || Apart(rung.Edge, before.Edge) < EdgeApart;
            bool Blocked() => rungs.Count > 0 && (Crowded(rungs[^1]) || Behind(rungs[^1], rung));
            if (Blocked() && !forced) continue;
            while (Blocked() && !rungs[^1].Held) rungs.RemoveAt(rungs.Count - 1);

            if (rungs.Count > 0)
            {
                var before = rungs[^1];
                var limit = climb * Apart(rung.Far, before.Far);
                var step = rung.Far[2] - before.Far[2];
                if (Math.Abs(step) > limit && !onRim)
                    rung = rung.To([.. rung.Far[..2], before.Far[2] + Math.Sign(step) * Math.Floor(limit)]);

                var pulled = reach;
                while (pulled > 2 && (Cross(before, rung) || Apart(rung.Far, before.Far) < FarApart / 2))
                {
                    pulled -= WalkStep;
                    rung = rung.To([Out(pulled).X, Out(pulled).Z, rung.Far[2]]) with { OnRim = false };
                }
                if (Cross(before, rung) && !forced) continue;
            }

            if (shelved)
                rung = rung.To([edge.X + (rung.Far[0] - edge.X) * shelfOut, edge.Z + (rung.Far[1] - edge.Z) * shelfOut,
                                Math.Round(course + (rung.Far[2] - course) * shelfUp, MidpointRounding.AwayFromZero)], rung.Far);

            rungs.Add(rung);
        }

        return [.. rungs.Where((rung, at) => !rung.OnRim || at > 0 && rungs[at - 1].OnRim || at + 1 < rungs.Count && rungs[at + 1].OnRim)
            .Select(rung => rung.Line)];
    }

    /// <summary>The course each column tops at under the sides' rungs, lofted in runs of <see cref="LoftRungs"/>.</summary>
    public static Dictionary<(int X, int Z), int> Columns(IEnumerable<IReadOnlyList<Shape>> sides)
        => sides.SelectMany(Lofts).SelectMany(loft => loft.Tops)
            .GroupBy(column => column.Key, column => column.Value)
            .ToDictionary(column => column.Key, column => column.Max());

    private static IEnumerable<Shape> Lofts(IReadOnlyList<Shape> rungs)
    {
        for (var first = 0; first < rungs.Count - 1; first += LoftRungs - 1)
            yield return Shape.Loft([.. rungs.Skip(first).Take(LoftRungs)]);
    }

    private static IEnumerable<(double Station, bool Forced)> Stations(double length, Rng rng, IReadOnlyList<double> bays)
    {
        var bay = 0;
        IEnumerable<(double, bool)> Before(double station)
        {
            for (; bay < bays.Count && bays[bay] < station; bay++) yield return (bays[bay], true);
            if (bay < bays.Count && bays[bay] == station) bay++;
        }

        yield return (0, false);
        for (var at = rng.Range(StationLeast, StationMost); at < length - StationLeast / 2; at += rng.Range(StationLeast, StationMost))
        {
            foreach (var forced in Before(at)) yield return forced;
            yield return (at, false);
        }
        foreach (var forced in Before(length)) yield return forced;
        yield return (length, true);
    }

    /// <summary>Where along the line a side is the inside of a bend, as arcs: points <see cref="BayOut"/> out
    /// from its edge lie under <see cref="BayLeast"/> as far apart as the edge points they stand over, and the
    /// place they lie closest is the bay. Two bays within <see cref="BayApart"/> are the deeper one.</summary>
    public static List<double> Bays(IReadOnlyList<double[]> centerline, double halfWidth, bool left, double length)
    {
        var count = (int)Math.Floor(length / WalkStep) + 1;
        var span = (int)Math.Round(BaySpan / WalkStep);
        var edges = new (double X, double Z)[count];
        var fars = new (double X, double Z)[count];
        for (var at = 0; at < count; at++)
        {
            var (point, along) = At(centerline, at * WalkStep);
            var normal = left ? (X: along.Z, Z: -along.X) : (X: -along.Z, Z: along.X);
            edges[at] = (point.X + normal.X * halfWidth, point.Z + normal.Z * halfWidth);
            fars[at] = (edges[at].X + normal.X * BayOut, edges[at].Z + normal.Z * BayOut);
        }
        static double Between((double X, double Z) one, (double X, double Z) other)
            => Math.Sqrt((one.X - other.X) * (one.X - other.X) + (one.Z - other.Z) * (one.Z - other.Z));

        var bays = new List<(double Arc, double Ratio)>();
        (double Arc, double Ratio)? deepest = null;
        for (var at = span; at <= count - span; at++)
        {
            var ratio = at < count - span
                ? Between(fars[at + span], fars[at - span]) / (Between(edges[at + span], edges[at - span]) + 1e-9)
                : 1;
            if (ratio < BayLeast)
            {
                if (deepest is null || ratio < deepest.Value.Ratio) deepest = (at * WalkStep, ratio);
                continue;
            }
            if (deepest is not { } found) continue;
            deepest = null;
            if (bays.Count > 0 && found.Arc - bays[^1].Arc < BayApart)
            {
                if (found.Ratio < bays[^1].Ratio) bays[^1] = found;
            }
            else bays.Add(found);
        }
        return [.. bays.Select(found => found.Arc)];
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

    private static double Apart(double[] one, double[] other) => Math.Sqrt((one[0] - other[0]) * (one[0] - other[0]) + (one[1] - other[1]) * (one[1] - other[1]));

    private static bool Behind(Rung before, Rung next)
    {
        double dx = next.Edge[0] - before.Edge[0], dz = next.Edge[1] - before.Edge[1];
        var norm = Math.Sqrt(dx * dx + dz * dz) + 1e-9;
        return ((next.Far[0] - before.Far[0]) * dx + (next.Far[1] - before.Far[1]) * dz) / norm < 1.0;
    }

    private static bool Cross(Rung one, Rung other)
    {
        static double Turn(double[] a, double[] b, double[] c) => (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);
        return Turn(one.Edge, one.Far, other.Edge) * Turn(one.Edge, one.Far, other.Far) < 0
            && Turn(other.Edge, other.Far, one.Edge) * Turn(other.Edge, other.Far, one.Far) < 0;
    }
}
