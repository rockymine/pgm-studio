using PgmStudio.Geom;

namespace PgmStudio.Build.Stamping;

/// <summary>Anchoring structures on authored positions: X and Z snap to whole blocks, Y to the terrain column top.</summary>
public static class PositionSnap
{
    /// <summary>Round X/Z to whole integers (halves away from zero, so the result is deterministic — .NET's
    /// default <see cref="Math.Round(double)"/> is banker's rounding).</summary>
    public static (int X, int Z) SnapXZ(double x, double z)
        => ((int)Math.Round(x, MidpointRounding.AwayFromZero), (int)Math.Round(z, MidpointRounding.AwayFromZero));

    /// <summary>Round X/Z to the half-block lattice (nearest 0.5) — the marker lattice a room pad reads its
    /// parity from (WX3): a whole value is a grid line (2×2 pad), a .5 value
    /// a block centre (1×1/3×3 pad).</summary>
    public static (double X, double Z) SnapHalfXZ(double x, double z)
        => (Math.Round(x * 2, MidpointRounding.AwayFromZero) / 2, Math.Round(z * 2, MidpointRounding.AwayFromZero) / 2);

    /// <summary>The surface top at <paramref name="cell"/> (the first air Y — where a structure floor rests),
    /// or <paramref name="fallback"/> when the cell has no terrain column.</summary>
    public static int SurfaceY((int X, int Z) cell, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int fallback)
        => surfaceTop.GetValueOrDefault(cell, fallback);

    /// <summary>The highest surface top among <paramref name="columns"/>, or <paramref name="fallback"/> where none has ground.</summary>
    public static int SurfaceYOver(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<Column> columns, int fallback)
    {
        var top = int.MinValue;
        foreach (var column in columns)
            if (surfaceTop.TryGetValue(column, out var t) && t > top) top = t;
        return top == int.MinValue ? fallback : top;
    }

    /// <summary>The lowest surface top among <paramref name="columns"/>, or <paramref name="fallback"/> where none has ground.</summary>
    public static int SurfaceYUnder(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<Column> columns, int fallback)
    {
        var low = int.MaxValue;
        foreach (var column in columns)
            if (surfaceTop.TryGetValue(column, out var t) && t < low) low = t;
        return low == int.MaxValue ? fallback : low;
    }
}
