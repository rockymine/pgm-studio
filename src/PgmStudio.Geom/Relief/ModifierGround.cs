namespace PgmStudio.Geom.Relief;

/// <summary>One mask outline measured against every column a modifier runs over: <see cref="E"/> for all of them,
/// and for a line also the arc length of the nearest point on it and which hand each column lies on.</summary>
internal sealed class AreaView
{
    public MaskArea Area { get; }
    public double[] E { get; }
    public double[]? Along { get; }
    public int[]? Side { get; }

    private readonly double[] _xs, _zs;

    public AreaView(MaskArea area, double[] xs, double[] zs)
    {
        Area = area;
        (_xs, _zs) = (xs, zs);
        E = new double[xs.Length];
        if (area.Kind == ShapeKind.Line)
        {
            Along = new double[xs.Length];
            Side = new int[xs.Length];
            for (var i = 0; i < xs.Length; i++)
            {
                var fix = area.Fix(xs[i], zs[i]);
                (E[i], Along[i], Side[i]) = (fix.Distance / area.Scale, fix.Arc, fix.Side);
            }
            return;
        }
        for (var i = 0; i < xs.Length; i++) E[i] = area.E(xs[i], zs[i]);
    }

    /// <summary>How many blocks column <paramref name="i"/> lies from the middle or the line, in the mask's own
    /// measure.</summary>
    public double Blocks(int i) => E[i] * Area.Scale;

    /// <summary>Where column <paramref name="i"/> stands in the frame of the outline as drawn
    /// (<see cref="MaskArea.ToDrawn"/>): what noise and scatter are read at, so each image of an area is the same.</summary>
    public (double X, double Z, string? Axis) Drawn(int i) => Area.ToDrawn(_xs[i], _zs[i]);

    public bool Is(params ShapeKind[] kinds) => !Area.IsBoard && Array.IndexOf(kinds, Area.Kind) >= 0;
}

/// <summary>The ground as it stood when a modifier began: a frozen copy of the heights, and the columns found by
/// the cell they stand in, so an operation can read a neighbour, sample the ground along a path or resample it at
/// a shifted position without seeing its own change.</summary>
internal sealed class Ground
{
    private Dictionary<(int X, int Z), int>? _index;

    public double[] Heights { get; }
    public double[] Xs { get; }
    public double[] Zs { get; }

    /// <summary>The surface of the water earlier modifiers left standing on each column, NaN where there is none.</summary>
    public double[]? Standing { get; }

    public Ground(double[] heights, double[] xs, double[] zs, double[]? standing = null) =>
        (Heights, Xs, Zs, Standing) = ((double[])heights.Clone(), xs, zs, standing);

    /// <summary>The index of the column standing in cell (<paramref name="cellX"/>, <paramref name="cellZ"/>), or -1.</summary>
    public int IndexAt(int cellX, int cellZ)
    {
        if (_index is null)
        {
            _index = new Dictionary<(int X, int Z), int>(Heights.Length);
            for (var i = 0; i < Heights.Length; i++) _index[((int)Math.Floor(Xs[i]), (int)Math.Floor(Zs[i]))] = i;
        }
        return _index.TryGetValue((cellX, cellZ), out var found) ? found : -1;
    }

    /// <summary>The height of the column the point falls in, or null over no ground.</summary>
    public double? HeightAt(double x, double z)
    {
        var at = IndexAt((int)Math.Floor(x), (int)Math.Floor(z));
        return at < 0 ? null : Heights[at];
    }

    /// <summary>The line with the ground's height about every block; null where it crosses no ground.</summary>
    public Shape? Under(Shape line)
    {
        var places = new List<double[]>();
        foreach (var (from, to) in line.Points.Zip(line.Points.Skip(1)))
        {
            var samples = Math.Max(1, (int)double.Hypot(to[0] - from[0], to[1] - from[1]));
            for (var k = 0; k < samples; k++)
            {
                var along = (double)k / samples;
                places.Add([from[0] + (to[0] - from[0]) * along, from[1] + (to[1] - from[1]) * along]);
            }
        }
        places.Add(line.Points[^1]);

        var heights = places.Select(place => HeightAt(place[0], place[1])).ToArray();
        if (heights.FirstOrDefault(height => height is not null) is not { } held) return null;
        return Shape.Line([.. places.Zip(heights, (place, height) => new[] { place[0], place[1], held = height ?? held })], line.HalfWidth);
    }

    /// <summary>The ground bilinearly interpolated between column centres at a point; a corner over no ground
    /// reads as <paramref name="fallback"/>.</summary>
    public double Sample(double x, double z, double fallback)
    {
        double gridX = x - 0.5, gridZ = z - 0.5;
        int cellX = (int)Math.Floor(gridX), cellZ = (int)Math.Floor(gridZ);
        double blendX = gridX - cellX, blendZ = gridZ - cellZ;
        double Corner(int dx, int dz)
        {
            var at = IndexAt(cellX + dx, cellZ + dz);
            return at < 0 ? fallback : Heights[at];
        }
        var near = Corner(0, 0) * (1 - blendX) + Corner(1, 0) * blendX;
        var far = Corner(0, 1) * (1 - blendX) + Corner(1, 1) * blendX;
        return near * (1 - blendZ) + far * blendZ;
    }
}
