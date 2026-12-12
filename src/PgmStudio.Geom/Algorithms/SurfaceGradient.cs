namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// How steeply a surface of whole-block heights is inclined at a cell — <b>the one formula</b>, so a paint
/// that picks a material by angle, a read-back that prints one, and a rule that measures how much of a board
/// is level cannot answer differently about the same ground.
///
/// <para>Horn's 3×3 gradient: the two central differences taken with the 1-2-1 weighting that reads the
/// diagonals at half the weight of the orthogonals, which gives the inclination of the plane that best fits
/// the nine tops rather than the sharpest single step. A ramp climbing one block a cell answers 45 exactly and
/// level ground answers 0.</para>
///
/// <para><b>The window is what the reading turns on</b>, because a gentle slope on ground quantised to whole
/// blocks is a staircase. Ground falling one block every four cells is four flat treads and a one-block riser,
/// and a window one cell wide reads each riser on its own — 27° on the riser, nothing on the treads. A
/// sustained slope reads its true angle at every window, so widening costs a real slope nothing; what it costs
/// is a face, whose drop is spread over more cells. <see cref="Window"/> is where that trade is settled.</para>
/// </summary>
public static class SurfaceGradient
{
    /// <summary>How far either side of a cell the gradient is read, in cells. <b>Two</b>, because at one an
    /// isolated one-block contour answers 27° and speckles level ground with whatever a mask paints there,
    /// and at three the lip of a six-block face answers 45° and can no longer be told from a walkable ramp.
    /// Two puts the contour at 14° — under any threshold an author would set — and the face at 56°.</summary>
    public const int Window = 2;

    /// <summary>Ground level enough to stand, build and fight on, in degrees. One decade, which is the unit
    /// the incline read prints in, and a rise of less than one block in five cells.</summary>
    public const int Level = 10;

    /// <summary>The steepest ground a reading answers, in degrees — the clamp <see cref="Degrees(Func{int, int, int}, int)"/>
    /// returns at. A vertical face is 90° and no gradient over a heightmap reaches it, so the last degree a
    /// surface can be graded at is what a band covering the steepest ground has to span.</summary>
    public const int Steepest = 89;

    /// <summary>The inclination at one cell, in whole degrees from level, 0..89. <paramref name="topAt"/>
    /// answers the surface top at an offset from the cell, and answers the cell's own top where there is
    /// nothing there: the void is not a slope, and a coastline is level ground that stops.</summary>
    public static int Degrees(Func<int, int, int> topAt, int window = Window)
    {
        var (riseX, riseZ) = Rise(topAt, window);
        if (riseX == 0 && riseZ == 0) return 0;
        return Angle(Math.Sqrt(riseX * riseX + riseZ * riseZ));
    }

    /// <summary>The angle of a climb of <paramref name="rise"/> blocks per block of run, in whole degrees from
    /// level, negative where it falls, and no steeper than <see cref="Steepest"/> either way.</summary>
    public static int Angle(double rise) =>
        Math.Clamp((int)Math.Round(Math.Atan(rise) * 180.0 / Math.PI), -Steepest, Steepest);

    /// <summary>Which way and how fast the surface climbs at one cell: blocks of rise per block of run along +x
    /// and +z, the plane <see cref="Degrees(Func{int, int, int}, int)"/> takes its angle from.</summary>
    public static (double X, double Z) Rise(Func<int, int, int> topAt, int window = Window)
    {
        var step = Math.Max(1, window);
        int Top(int dx, int dz) => topAt(dx * step, dz * step);

        var fallX = Top(-1, -1) + 2 * Top(-1, 0) + Top(-1, 1) - Top(1, -1) - 2 * Top(1, 0) - Top(1, 1);
        var fallZ = Top(-1, -1) + 2 * Top(0, -1) + Top(1, -1) - Top(-1, 1) - 2 * Top(0, 1) - Top(1, 1);
        // The 1-2-1 weighting sums to 4 a side and the two sides are 2*step apart, so 8*step is what turns the
        // weighted difference back into blocks of rise per block of run.
        return (-fallX / (8.0 * step), -fallZ / (8.0 * step));
    }

    /// <summary>The same reading over a surface map. A cell the surface does not carry reads as level with the
    /// cell asked about.</summary>
    public static int Degrees(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int x, int z,
                              int window = Window)
    {
        if (!surfaceTop.TryGetValue((x, z), out var self)) return 0;
        return Degrees((dx, dz) => surfaceTop.TryGetValue((x + dx, z + dz), out var top) ? top : self, window);
    }

    /// <summary>The same climb over a surface map. A cell the surface does not carry reads as level with the
    /// cell asked about.</summary>
    public static (double X, double Z) Rise(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int x, int z,
                                            int window = Window)
    {
        if (!surfaceTop.TryGetValue((x, z), out var self)) return (0, 0);
        return Rise((dx, dz) => surfaceTop.TryGetValue((x + dx, z + dz), out var top) ? top : self, window);
    }
}
