namespace PgmStudio.Geom;

/// <summary>One board's symmetry: the one place the making of a map asks which orbit member stands for all, where
/// images lie, how things turn.</summary>
/// <param name="Mode">The symmetry mode, such as <c>rot_180</c>; null for none.</param>
/// <param name="CenterX">The x of the symmetry centre.</param>
/// <param name="CenterZ">The z of the symmetry centre.</param>
public sealed record Fold(string? Mode = null, double CenterX = 0, double CenterZ = 0)
{
    /// <summary>A board with no symmetry: every orbit is its one member.</summary>
    public static Fold None { get; } = new();

    /// <summary>How many images an orbit has, this one included.</summary>
    public int Order => Symmetry.Order(Mode);

    /// <summary>The frame of every image beyond the drawn one, in image order.</summary>
    public IReadOnlyList<Frame> Copies => [.. Images(default).Skip(1)];

    /// <summary>Whether every image of a block is a whole block.</summary>
    public bool KeepsBlocks => Enumerable.Range(0, Order).Select(k => Point(0, 0, k))
        .All(corner => double.IsInteger(corner.X) && double.IsInteger(corner.Z));

    /// <summary>The cell standing for the whole orbit of a cell: of its images, the least z, then the least x.</summary>
    public (int X, int Z) Canonical(int x, int z)
    {
        var best = (X: x, Z: z);
        for (var k = 1; k < Order; k++)
        {
            var image = ImageCell(x, z, k);
            if (image.Z < best.Z || (image.Z == best.Z && image.X < best.X)) best = image;
        }
        return best;
    }

    /// <summary>The point standing for the whole orbit of a point, by the cell rule, to a millionth of a block.</summary>
    public (double X, double Z) Canonical(double x, double z)
    {
        (double X, double Z) best = (Math.Round(x, 6), Math.Round(z, 6));
        for (var k = 1; k < Order; k++)
        {
            var (imageX, imageZ) = Point(x, z, k);
            (double X, double Z) image = (Math.Round(imageX, 6), Math.Round(imageZ, 6));
            if (image.Z < best.Z || (image.Z == best.Z && image.X < best.X)) best = image;
        }
        return best;
    }

    /// <summary>Whether the <paramref name="k"/>-th image is a reflection, whose left and right hands are swapped.</summary>
    public bool Reflects(int k) => ImageTurn(k).Reflects();

    /// <summary>The <paramref name="k"/>-th image of a point.</summary>
    public (double X, double Z) Point(double x, double z, int k) => Symmetry.Point(x, z, Mode, CenterX, CenterZ, k);

    /// <summary>The <paramref name="k"/>-th image of a cell, as a cell.</summary>
    public (int X, int Z) ImageCell(int x, int z, int k) => Symmetry.Cell(x, z, Mode, CenterX, CenterZ, k);

    /// <summary>The cell whose <paramref name="k"/>-th image is this one.</summary>
    public (int X, int Z) AuthoredCell(int x, int z, int k) => Enumerable.Range(0, Order).Select(other => ImageCell(x, z, other))
        .First(cell => ImageCell(cell.X, cell.Z, k) == (x, z));

    /// <summary>The <paramref name="k"/>-th image of an inclusive rectangle of cells.</summary>
    public (int MinX, int MinZ, int MaxX, int MaxZ) ImageCellRect(int minX, int minZ, int maxX, int maxZ, int k)
        => Symmetry.InclusiveRect(minX, minZ, maxX, maxZ, Mode, CenterX, CenterZ, k);

    /// <summary>The <paramref name="k"/>-th image of a rectangle whose bounds are positions, unrounded.</summary>
    public (double MinX, double MinZ, double MaxX, double MaxZ) Rect(double minX, double minZ, double maxX, double maxZ, int k)
        => Symmetry.Rect(minX, minZ, maxX, maxZ, Mode, CenterX, CenterZ, k);

    /// <summary>Where the <paramref name="k"/>-th image carries a rectangle of columns, as many columns as it holds.</summary>
    public ColumnRect Image(ColumnRect rect, int k) => Symmetry.Image(rect, Mode, CenterX, CenterZ, k);

    /// <summary>The frame each image of a frame is, in image order.</summary>
    public IEnumerable<Frame> Images(Frame frame) => Enumerable.Range(0, Order)
        .Select(k => new Frame(ImageCell(frame.Origin.X, frame.Origin.Z, k), frame.Turn.Then(ImageTurn(k))));

    /// <summary>Whether some image lands an open path back on itself, reversed.</summary>
    public bool RunsBack(IReadOnlyList<double[]> path)
    {
        (double X, double Z)[] points = [.. path.Select(point => (point[0], point[1]))];
        return Mode is { } mode && Symmetry.OrbitAxes(mode).Any(axis => Symmetry.Reverses(points, axis, CenterX, CenterZ));
    }

    /// <summary>The turn that carries the authored unit onto the <paramref name="k"/>-th image.</summary>
    public Turn ImageTurn(int k) => Symmetry.ImageTurn(Mode, k);

    /// <summary>The <paramref name="k"/>-th image of a drawn outline, point by point.</summary>
    public List<double[]> ImageRing(IReadOnlyList<double[]> ring, int k)
    {
        if (k == 0) return [.. ring.Select(point => new[] { point[0], point[1] })];
        return [.. ring.Select(point =>
        {
            var (x, z) = Point(point[0], point[1], k);
            return new[] { x, z };
        })];
    }
}
