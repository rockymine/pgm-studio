namespace PgmStudio.Geom;

/// <summary>One straight line across a column set.</summary>
/// <param name="Columns">The held columns it crosses; no edge step passes them.</param>
/// <param name="Length">How long the line runs over held columns, in blocks.</param>
/// <param name="From">The unheld column it ends at behind its middle.</param>
/// <param name="To">The unheld column it ends at ahead of it.</param>
public sealed record StraightCut(Columns Columns, double Length, Column From, Column To)
{
    /// <summary>How many directions a cut is tried in, evenly over a half turn.</summary>
    public const int Directions = 24;

    /// <summary>How many times its length a cut along an axis may be and still stand in for it.</summary>
    public const double Straighter = 1.15;

    /// <summary>The cuts through the middle of <paramref name="at"/> up to <paramref name="longest"/> long, one a direction, shortest first.</summary>
    public static IEnumerable<StraightCut> Through(Column at, Columns within, double longest) =>
        !within.Contains(at) ? []
        : Enumerable.Range(0, Directions).Select(step => Along(at, Math.PI * step / Directions, within, longest))
            .OfType<StraightCut>().OrderBy(cut => cut.Length);

    /// <summary>The nearest of the shortest cuts along an axis close by that <paramref name="holds"/> allows, or this one.</summary>
    public StraightCut Squared(Columns within, Func<StraightCut, bool> holds) =>
        Columns.Grown(1 + (int)(Length / 8), Neighbours.Four).Intersect(within)
            .SelectMany(at => new[] { Along(at, 0, within, Straighter * Length), Along(at, Math.PI / 2, within, Straighter * Length) }).OfType<StraightCut>()
            .Where(holds).OrderBy(cut => Math.Round(cut.Length, 6)).ThenBy(cut => cut.Columns.Min(at => Columns.DistanceTo(at))).FirstOrDefault() ?? this;

    /// <summary>How far <paramref name="land"/> reaches in the direction of the cut.</summary>
    public double Along(Columns land)
    {
        double dx = To.X - From.X, dz = To.Z - From.Z, whole = Math.Sqrt(dx * dx + dz * dz);
        var places = land.Select(at => (at.X * dx + at.Z * dz) / whole).ToList();
        return places.Max() - places.Min() + 1;
    }

    private static StraightCut? Along(Column at, double angle, Columns within, double longest)
    {
        var crossed = new List<Column> { at };
        var (ahead, to) = Side(at, Math.Cos(angle), Math.Sin(angle), within, longest, crossed);
        if (to is not { } far) return null;
        var (behind, from) = Side(at, -Math.Cos(angle), -Math.Sin(angle), within, longest - ahead, crossed);
        return from is { } near ? new StraightCut(Columns.Of(crossed), ahead + behind, near, far) : null;
    }

    private static (double Length, Column? Out) Side(Column at, double dx, double dz, Columns within, double longest, List<Column> crossed)
    {
        const double nothing = 1e-9;
        double everyX = Math.Abs(dx) < nothing ? double.PositiveInfinity : 1 / Math.Abs(dx);
        double everyZ = Math.Abs(dz) < nothing ? double.PositiveInfinity : 1 / Math.Abs(dz);
        double nextX = everyX / 2, nextZ = everyZ / 2;
        while (true)
        {
            var length = Math.Min(nextX, nextZ);
            if (length > longest + nothing) return (length, null);
            bool overX = nextX <= length + nothing, overZ = nextZ <= length + nothing;
            var next = at.Shifted(overX ? Math.Sign(dx) : 0, overZ ? Math.Sign(dz) : 0);
            if (overX && overZ)
                crossed.AddRange(new[] { at.Shifted(Math.Sign(dx), 0), at.Shifted(0, Math.Sign(dz)) }.Where(within.Contains));
            if (!within.Contains(next)) return (length, next);
            crossed.Add(next);
            at = next;
            if (overX) nextX += everyX;
            if (overZ) nextZ += everyZ;
        }
    }
}
