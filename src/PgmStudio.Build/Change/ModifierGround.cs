using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Build.Change;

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

    /// <summary>What the distance of column <paramref name="i"/> is multiplied by to read a rough edge.</summary>
    public double Rough(int i) => Area.RoughAt(_xs[i], _zs[i]);

    /// <summary>Where a column stands in the drawn outline's frame.</summary>
    public (double X, double Z, Turn Turn) Drawn(int i) => Area.ToDrawn(_xs[i], _zs[i]);

    /// <summary>Every place a column stands at in the drawn outline's frame, more than one where that is its own copy.</summary>
    public IReadOnlyList<(double X, double Z)> DrawnPlaces(int i) => Area.DrawnPlaces(_xs[i], _zs[i]);

    public bool Is(params ShapeKind[] kinds) => !Area.IsBoard && Array.IndexOf(kinds, Area.Kind) >= 0;
}

/// <summary>The ground as it stood when a modifier began: a frozen copy of the heights, and the columns found by
/// the cell they stand in, so an operation can read a neighbour, sample the ground along a path or resample it at
/// a shifted position without seeing its own change.</summary>
internal sealed class Ground
{
    private static readonly Vec3 ToLowCorner = new(-0.5, 0, -0.5);

    private Dictionary<Column, int>? _index;

    public double[] Heights { get; }
    public double[] Xs { get; }
    public double[] Zs { get; }

    /// <summary>The surface of the water earlier modifiers left standing on each column, NaN where there is none.</summary>
    public double[]? Standing { get; }

    public Ground(double[] heights, double[] xs, double[] zs, double[]? standing = null) =>
        (Heights, Xs, Zs, Standing) = ((double[])heights.Clone(), xs, zs, standing);

    /// <summary>The index of the column standing in <paramref name="cell"/>, or -1.</summary>
    public int IndexAt(Column cell)
    {
        if (_index is null)
        {
            _index = new Dictionary<Column, int>(Heights.Length);
            for (var i = 0; i < Heights.Length; i++) _index[Column.Holding(Xs[i], Zs[i])] = i;
        }
        return _index.TryGetValue(cell, out var found) ? found : -1;
    }

    /// <summary>The height of the column a point of an area falls in, the same on every image; null without ground.</summary>
    public double? HeightAt(MaskArea area, double x, double z)
    {
        var (drawnX, drawnZ, turn) = area.ToDrawn(x, z);
        var middle = Column.Holding(Math.Round(drawnX, 6), Math.Round(drawnZ, 6)).Centre;
        var (hereX, hereZ) = area.FromDrawn(middle[0], middle[1], turn);
        var at = IndexAt(Column.Holding(hereX, hereZ));
        return at < 0 ? null : Heights[at];
    }

    /// <summary>The line of an area with the ground's height about every block; null where it crosses no ground.</summary>
    public Shape? Under(MaskArea area)
    {
        var line = area.Line!;
        var places = new List<double[]>();
        foreach (var (from, to) in line.Points.Zip(line.Points.Skip(1)))
        {
            var samples = Math.Max(1, (int)Math.Round(Polyline.Length([from, to]), 6));
            for (var k = 0; k < samples; k++)
            {
                var along = (double)k / samples;
                places.Add([from[0] + (to[0] - from[0]) * along, from[1] + (to[1] - from[1]) * along]);
            }
        }
        places.Add(line.Points[^1]);

        var heights = places.Select(place => HeightAt(area, place[0], place[1])).ToArray();
        if (heights.FirstOrDefault(height => height is not null) is not { } held) return null;
        return Shape.Line([.. places.Zip(heights, (place, height) => new[] { place[0], place[1], held = height ?? held })], line.HalfWidth);
    }

    /// <summary>The ground bilinearly interpolated between column centres at a point; a corner over no ground
    /// reads as <paramref name="fallback"/>.</summary>
    public double Sample(double x, double z, double fallback)
    {
        var (gridX, gridZ) = ToLowCorner.Moves(x, z);
        var low = Column.Holding(gridX, gridZ);
        var (cellX, cellZ) = low;
        double blendX = gridX - cellX, blendZ = gridZ - cellZ;
        double Corner(int dx, int dz)
        {
            var at = IndexAt(low.Shifted(dx, dz));
            return at < 0 ? fallback : Heights[at];
        }
        var near = Corner(0, 0) * (1 - blendX) + Corner(1, 0) * blendX;
        var far = Corner(0, 1) * (1 - blendX) + Corner(1, 1) * blendX;
        return near * (1 - blendZ) + far * blendZ;
    }
}
