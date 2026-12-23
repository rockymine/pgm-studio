using System.Text.Json.Serialization;

namespace PgmStudio.Geom;

/// <summary>One board's symmetry: the one place the making of a map asks which orbit member stands for all, where
/// images lie, how things turn.</summary>
/// <param name="Mode">How the board repeats.</param>
/// <param name="CenterX">The x of the symmetry centre.</param>
/// <param name="CenterZ">The z of the symmetry centre.</param>
public sealed record Fold(
    [property: JsonConverter(typeof(FoldModeConverter))] FoldMode Mode = FoldMode.None, double CenterX = 0, double CenterZ = 0)
{
    /// <summary>A board with no symmetry: every orbit is its one member.</summary>
    public static Fold None { get; } = new();

    private const double SamePoint = 0.01;

    /// <summary>How many images an orbit has, this one included.</summary>
    [JsonIgnore]
    public int Order => Mode.Order();

    /// <summary>The frame of every image, the drawn one first.</summary>
    [JsonIgnore]
    public IReadOnlyList<Frame> Frames => [.. Images(default)];

    /// <summary>The frame of every image beyond the drawn one, in image order.</summary>
    [JsonIgnore]
    public IReadOnlyList<Frame> Copies => [.. Images(default).Skip(1)];

    /// <summary>Whether every image of a block is a whole block.</summary>
    [JsonIgnore]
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
    public (double X, double Z) Point(double x, double z, int k) => ImageTurn(k).About(x, z, CenterX, CenterZ);

    /// <summary>Whether every image of a point lies within <paramref name="reach"/> of it on both axes.</summary>
    public bool HoldsNear(double x, double z, double reach) => Enumerable.Range(1, Order - 1).Select(k => Point(x, z, k))
        .All(image => Math.Abs(image.X - x) <= reach && Math.Abs(image.Z - z) <= reach);

    /// <summary>The <paramref name="k"/>-th image of a cell, as a cell.</summary>
    public (int X, int Z) ImageCell(int x, int z, int k) => ImageTurn(k).CellAbout(x, z, CenterX, CenterZ);

    /// <summary>The cell whose <paramref name="k"/>-th image is this one.</summary>
    public (int X, int Z) AuthoredCell(int x, int z, int k) => Enumerable.Range(0, Order).Select(other => ImageCell(x, z, other))
        .First(cell => ImageCell(cell.X, cell.Z, k) == (x, z));

    /// <summary>The <paramref name="k"/>-th image of an inclusive rectangle of cells.</summary>
    public (int MinX, int MinZ, int MaxX, int MaxZ) ImageCellRect(int minX, int minZ, int maxX, int maxZ, int k)
    {
        var image = Image(new ColumnRect(minX, minZ, maxX + 1, maxZ + 1), k);
        return (image.MinX, image.MinZ, image.LastX, image.LastZ);
    }

    /// <summary>The <paramref name="k"/>-th image of a rectangle whose bounds are positions, unrounded.</summary>
    public Rectangle Image(Rectangle rect, int k) => ImageTurn(k).RectAbout(rect, CenterX, CenterZ);

    /// <summary>Where the <paramref name="k"/>-th image carries a rectangle of columns, as many columns as it holds.</summary>
    public ColumnRect Image(ColumnRect rect, int k) => ColumnRect.Around(
    [
        ImageCell(rect.MinX, rect.MinZ, k), ImageCell(rect.MinX, rect.LastZ, k),
        ImageCell(rect.LastX, rect.MinZ, k), ImageCell(rect.LastX, rect.LastZ, k),
    ]);

    /// <summary>The <paramref name="k"/>-th image of a block volume, at the same heights.</summary>
    public BlockCuboid Image(BlockCuboid box, int k)
    {
        var footprint = Image(box.Footprint, k);
        return new BlockCuboid(footprint.MinX, box.MinY, footprint.MinZ, footprint.MaxX, box.MaxY, footprint.MaxZ);
    }

    /// <summary>Whether <paramref name="to"/> is the <paramref name="k"/>-th image of <paramref name="from"/>.</summary>
    public bool Carries(Columns from, Columns to, int k) =>
        from.Count == to.Count && from.All(column => ImageCell(column.X, column.Z, k) is var (x, z) && to.Contains(x, z));

    /// <summary>The <paramref name="k"/>-th image of a set of columns.</summary>
    public Columns Image(Columns columns, int k) =>
        Columns.Of(columns.Select(column => (Column)ImageCell(column.X, column.Z, k)));

    /// <summary>The frame each image of a frame is, in image order.</summary>
    public IEnumerable<Frame> Images(Frame frame) => Enumerable.Range(0, Order)
        .Select(k => new Frame(ImageCell(frame.Origin.X, frame.Origin.Z, k), frame.Turn.Then(ImageTurn(k))));

    /// <summary>The middle column of the <paramref name="k"/>-th image's footprint, the same column of the piece on every image.</summary>
    public Column Middle(ColumnRect footprint, int k)
    {
        var image = Images(default).ElementAt(k % Order);
        return image.ToMap((Column)image.ToLocal(footprint).Centre);
    }

    /// <summary>Whether two points are one place, less than a hundredth of a block apart on each axis.</summary>
    public static bool SamePlace((double X, double Z) one, (double X, double Z) other) =>
        Math.Abs(one.X - other.X) < SamePoint && Math.Abs(one.Z - other.Z) < SamePoint;

    /// <summary>Whether some image lands an open path back on itself, reversed.</summary>
    public bool RunsBack(IReadOnlyList<double[]> path) =>
        path.Count > 1 && Enumerable.Range(1, Order - 1).Any(k => Enumerable.Range(0, path.Count).All(at =>
        {
            var back = path[path.Count - 1 - at];
            return SamePlace(Point(path[at][0], path[at][1], k), (back[0], back[1]));
        }));

    /// <summary>The vertex each vertex lands on under each further image, or null where the ring is not symmetric.</summary>
    public int[][]? SelfImage(IReadOnlyList<double[]> ring)
    {
        if (Order == 1 || ring.Count < 3) return null;
        var vertices = ring.ToList();
        var images = new int[Order - 1][];
        for (var k = 1; k < Order; k++)
        {
            images[k - 1] = [.. vertices.Select(vertex =>
            {
                var image = Point(vertex[0], vertex[1], k);
                return vertices.FindIndex(other => SamePlace((other[0], other[1]), image));
            })];
            if (images[k - 1].Contains(-1)) return null;
        }
        return images;
    }

    /// <summary>The edge an edge lands on, each named by the vertex it leaves.</summary>
    /// <param name="lands">One image of <see cref="SelfImage"/>.</param>
    /// <param name="edge">The edge, by the vertex it leaves.</param>
    public static int ImageEdge(int[] lands, int edge)
    {
        var count = lands.Length;
        var (from, to) = (lands[edge], lands[(edge + 1) % count]);
        return to == (from + 1) % count ? from : to;
    }

    /// <summary>The turn that carries the authored unit onto the <paramref name="k"/>-th image.</summary>
    public Turn ImageTurn(int k) => k % Order == 0 ? Turn.None : Mode.Turns()[(k % Order + Order) % Order - 1];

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
