namespace PgmStudio.Geom;

/// <summary>The steepest climb of a route: how many degrees from level it rises over a stretch of its length,
/// and where that stretch starts and ends.</summary>
/// <param name="Degrees">The rise over the stretch against its run, in whole degrees from level.</param>
/// <param name="From">Where the stretch starts.</param>
/// <param name="To">Where it ends.</param>
public readonly record struct WalkClimb(int Degrees, WalkPlace From, WalkPlace To);

/// <summary>
/// The grade of a route, read along it rather than column by column. Every step a walk takes may be a walk
/// on its own, one block up at a time, and still add up to a cliff a player scrambles up; the grade over a
/// stretch is what says so. The stretch is <see cref="Span"/> blocks of the route's own run, a diagonal step
/// counting as <see cref="Walk.Diagonal"/>, and the climb is the rise from its first place to its last.
/// </summary>
public static class WalkGrade
{
    /// <summary>How long a stretch of route a climb is read over, in blocks of run.</summary>
    public const int Span = 8;

    /// <summary>The steepest climb over any <paramref name="span"/> blocks of <paramref name="places"/>, in
    /// the order walked. A stretch cut short by the route's end is read over the full span, so a last step up
    /// does not read as a cliff. A route that never rises climbs 0 degrees from its start. Null for an empty
    /// route.</summary>
    public static WalkClimb? Steepest(IReadOnlyList<WalkPlace> places, int span = Span)
    {
        if (places.Count == 0) return null;
        var best = new WalkClimb(0, places[0], places[0]);
        var bestRatio = 0.0;
        foreach (var (start, end, ratio) in Stretches(places, span))
        {
            if (ratio <= bestRatio) continue;
            bestRatio = ratio;
            best = new WalkClimb(Degrees(ratio), places[start], places[end]);
        }
        return best;
    }

    /// <summary>The grade at each place of <paramref name="places"/>: the rise over the <paramref name="span"/>
    /// blocks of route that start there, in whole degrees from level, negative where the stretch falls. The
    /// largest of them is <see cref="Steepest"/>'s climb, and the last place reads 0.</summary>
    public static int[] Along(IReadOnlyList<WalkPlace> places, int span = Span)
    {
        var grades = new int[places.Count];
        foreach (var (start, _, ratio) in Stretches(places, span)) grades[start] = Degrees(ratio);
        return grades;
    }

    private static int Degrees(double ratio) => (int)Math.Round(Math.Atan(ratio) * 180 / Math.PI);

    /// <summary>Each place with a run ahead of it, the place <paramref name="span"/> blocks of run further on
    /// (or the route's last), and the rise between them against the run, a short run read over the full
    /// span.</summary>
    private static IEnumerable<(int Start, int End, double Ratio)> Stretches(IReadOnlyList<WalkPlace> places,
        int span)
    {
        var along = new int[places.Count];
        for (var i = 1; i < places.Count; i++)
            along[i] = along[i - 1] + (places[i].X != places[i - 1].X && places[i].Z != places[i - 1].Z
                ? Walk.Diagonal : Walk.Straight);

        var reach = span * Walk.Straight;
        var end = 0;
        for (var start = 0; start < places.Count; start++)
        {
            if (end < start) end = start;
            while (end < places.Count - 1 && along[end] - along[start] < reach) end++;
            var run = (along[end] - along[start]) / (double)Walk.Straight;
            if (run <= 0) continue;
            yield return (start, end, (places[end].Y - places[start].Y) / Math.Max(run, span));
        }
    }
}
