using PgmStudio.Geom;

namespace PgmStudio.Migrations;

/// <summary>The line whose two sides once wandered by a seed.</summary>
internal static class RoughLine
{
    private const int Period = 8;
    private const double Swing = 0.45;
    private const int RightRow = 64;

    /// <summary>The line <paramref name="radius"/> to each side of a centreline, both sides drawn from <paramref name="seed"/>.</summary>
    public static Shape Of(IReadOnlyList<double[]> centreline, double radius, uint seed, bool round) =>
        Shape.Line(centreline, radius, round ? LineEnds.Round : LineEnds.Square,
            LineWidths.Of([.. Enumerable.Range(0, centreline.Count).Select(at => (Share(at, 0, seed), Share(at, RightRow, seed)))]));

    private static double Share(int at, uint row, uint seed)
    {
        var (lattice, along) = (at / Period, at % Period / (double)Period);
        double from = Unit((uint)lattice, row, seed), to = Unit((uint)lattice + 1, row, seed);
        return 1 - Swing + 2 * Swing * (from + (to - from) * along * along * (3 - 2 * along));
    }

    private static double Unit(uint x, uint z, uint seed)
    {
        var hash = unchecked((uint.RotateLeft((seed + 0x9E3779B9u) ^ (x * 0x85EBCA77u), 13)) * 0xC2B2AE3Du);
        hash = unchecked(uint.RotateLeft(hash ^ (z * 0x27D4EB2Fu), 15) * 0x165667B1u);
        return ((hash ^ (hash >> 16)) & 0xFFFFFF) / (double)0x1000000;
    }
}
