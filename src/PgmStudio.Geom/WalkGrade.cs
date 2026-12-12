using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom;

/// <summary>The steepest climb of a route: how many degrees from level it rises over a stretch of its length,
/// and where that stretch starts and ends.</summary>
/// <param name="Degrees">The rise over the stretch against its run, in whole degrees from level.</param>
/// <param name="From">Where the stretch starts.</param>
/// <param name="To">Where it ends.</param>
public readonly record struct WalkClimb(int Degrees, WalkPlace From, WalkPlace To);

/// <summary>
/// A route read stretch by stretch rather than column by column. Every step a walk takes may be a walk on its
/// own, one block up at a time, and still add up to a cliff a player scrambles up; the grade over a stretch is
/// what says so. A stretch is <see cref="Span"/> blocks of the route's own run (<see cref="Walk.Run"/>), and its
/// climb is the rise from its first place to its last, as an angle (<see cref="SurfaceGradient.Angle"/>).
/// </summary>
public static class WalkGrade
{
    /// <summary>How long a stretch of route is, in blocks of run.</summary>
    public const int Span = 8;

    /// <summary>Every stretch of <paramref name="places"/>: each place with run ahead of it, the first place
    /// <see cref="Span"/> blocks of run further on (or the route's last), and the run between them in blocks.
    /// A cell is <paramref name="blocksPerCell"/> blocks across.</summary>
    public static IEnumerable<(int Start, int End, double Run)> Stretches(IReadOnlyList<WalkPlace> places,
        int blocksPerCell)
    {
        var along = Walk.Run(places, blocksPerCell);
        var end = 0;
        for (var start = 0; start < places.Count; start++)
        {
            if (end < start) end = start;
            while (end < places.Count - 1 && along[end] - along[start] < Span) end++;
            var run = along[end] - along[start];
            if (run > 0) yield return (start, end, run);
        }
    }

    /// <summary>The steepest climb over any stretch of <paramref name="places"/>, in the order walked. A
    /// stretch cut short by the route's end is read over the full span, so a last step up does not read as a
    /// cliff. A route that never rises climbs 0 degrees from its start. Null for an empty route.</summary>
    public static WalkClimb? Steepest(IReadOnlyList<WalkPlace> places, int blocksPerCell)
    {
        if (places.Count == 0) return null;
        var best = new WalkClimb(0, places[0], places[0]);
        var bestRatio = 0.0;
        foreach (var (start, end, run) in Stretches(places, blocksPerCell))
        {
            var ratio = Ratio(places, start, end, run);
            if (ratio <= bestRatio) continue;
            bestRatio = ratio;
            best = new WalkClimb(SurfaceGradient.Angle(ratio), places[start], places[end]);
        }
        return best;
    }

    /// <summary>The grade at each place of <paramref name="places"/>: the rise over the stretch that starts
    /// there, in whole degrees from level, negative where it falls, a short stretch read over the full span. The
    /// largest of them is <see cref="Steepest"/>'s climb, and the last place reads 0.</summary>
    public static int[] Grades(IReadOnlyList<WalkPlace> places, int blocksPerCell)
    {
        var grades = new int[places.Count];
        foreach (var (start, end, run) in Stretches(places, blocksPerCell))
            grades[start] = SurfaceGradient.Angle(Ratio(places, start, end, run));
        return grades;
    }

    /// <summary>A steepest climb as a line of text, every place as <c>(x, y, z)</c>.</summary>
    public static string Describe(WalkClimb? climb) => climb is { Degrees: > 0 } steepest
        ? $"steepest climb {steepest.Degrees} degrees over {Span} blocks from "
          + $"({steepest.From.X}, {steepest.From.Y}, {steepest.From.Z}) to ({steepest.To.X}, {steepest.To.Y}, {steepest.To.Z})"
        : "no climb";

    private static double Ratio(IReadOnlyList<WalkPlace> places, int start, int end, double run) =>
        (places[end].Y - places[start].Y) / Math.Max(run, Span);
}
