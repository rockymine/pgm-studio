namespace PgmStudio.Geom;

/// <summary>A place on or beside a line, with the unit way the line runs there.</summary>
/// <param name="X">The place on the x axis.</param>
/// <param name="Z">The place on the z axis.</param>
/// <param name="AlongX">The way's part along x.</param>
/// <param name="AlongZ">The way's part along z.</param>
public readonly record struct LinePlace(double X, double Z, double AlongX, double AlongZ)
{
    /// <summary>The column holding it.</summary>
    public Column Column => Column.Holding(X, Z);

    /// <summary>The place as a point of a line, <c>[x, z]</c>.</summary>
    public double[] Point => [X, Z];

    /// <summary>The place <paramref name="blocks"/> further the way the line runs, negative back along it.</summary>
    public LinePlace Ahead(double blocks) => this with { X = X + AlongX * blocks, Z = Z + AlongZ * blocks };

    /// <summary>The place <paramref name="blocks"/> square to the line, toward its <see cref="Algorithms.PolylineHit.Side"/> +1, or the other side where negative.</summary>
    public LinePlace Beside(double blocks) => this with { X = X + -AlongZ * blocks, Z = Z + AlongX * blocks };

    /// <summary>How far ahead of it <paramref name="point"/> lies the way the line runs, negative behind it.</summary>
    public double AheadTo(IReadOnlyList<double> point) => (point[0] - X) * AlongX + (point[1] - Z) * AlongZ;
}
