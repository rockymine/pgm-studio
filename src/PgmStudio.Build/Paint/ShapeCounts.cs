using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>A block as its own shape counts it.</summary>
/// <param name="Local">Its column from the shape's corner, on the drawn side.</param>
/// <param name="Shape">The id of the shape.</param>
/// <param name="Turn">How its image turns a direction.</param>
/// <param name="Image">The number of that image.</param>
/// <param name="Start">The shape's corner on the drawn side.</param>
public readonly record struct ShapeCount(Column Local, string Shape, Turn Turn, int Image, Column Start);

/// <summary>Counts the blocks of painted ground from the shape each belongs to.</summary>
/// <param name="record">The record that names the shape of a block.</param>
/// <param name="drawn">Every shape with its images.</param>
/// <param name="images">One frame for each team image.</param>
/// <param name="sampleOf">The drawn column that a copy repeats.</param>
public sealed class ShapeCounts(WorldProvenance record, IReadOnlyList<DrawnShape> drawn, IReadOnlyList<Frame> images, Func<int, int, Column> sampleOf)
{
    private readonly Dictionary<string, Column> starts = drawn.Where(shape => shape is { Cuts: false, Piece.Image: 0 } && shape.Courses.Count > 0)
        .GroupBy(shape => shape.Piece.Unit, StringComparer.Ordinal)
        .ToDictionary(shapes => shapes.Key, shapes => new Column(
            shapes.Min(shape => shape.Courses.Keys.Min(cell => cell.X)), shapes.Min(shape => shape.Courses.Keys.Min(cell => cell.Z))), StringComparer.Ordinal);

    private readonly Lazy<ILookup<string, Column>> owned = new(() => record.Every
        .Where(held => held.Held.Piece is { Kind: PieceKinds.Shape, Image: 0 })
        .ToLookup(held => held.Held.Piece.Unit, held => held.Cell, StringComparer.Ordinal));

    private readonly Dictionary<string, GroundEdge> edges = new(StringComparer.Ordinal);

    /// <summary>The count of the block at a column and course, or null where no shape owns the column.</summary>
    /// <param name="cell">The column.</param>
    /// <param name="y">The course.</param>
    public ShapeCount? At(Column cell, int y)
    {
        if (ShapeAt(cell, y) is not { } piece || !starts.TryGetValue(piece.Unit, out var start)) return null;
        var image = piece.Image;
        if (image == 0 && sampleOf(cell.X, cell.Z) is var half && half != cell && ShapeAt(half, y) == piece)
            for (var other = 1; other < images.Count; other++)
                if (images[other].ToMap(half) == cell) image = other;
        var back = images[image].Inverse().ToMap(cell);
        var local = back.Shifted(-start.X, -start.Z);
        return new ShapeCount(local, piece.Unit, images[image].Turn, image, start);
    }

    /// <summary>Where a counted block lies by its shape's edge.</summary>
    public EdgePlace PlaceOf(ShapeCount count) => Edge(count.Shape).At(count.Local);

    private PieceId? ShapeAt(Column cell, int y)
    {
        PieceId? last = null;
        foreach (var held in record.StackAt(cell.X, cell.Z))
        {
            if (held.Piece.Kind != PieceKinds.Shape) continue;
            if (held.Courses.Contains(y)) return held.Piece;
            last = held.Piece;
        }
        return last;
    }

    private GroundEdge Edge(string shape)
    {
        if (edges.TryGetValue(shape, out var known)) return known;
        var start = starts[shape];
        var cells = owned.Value[shape].Select(cell => cell.Shifted(-start.X, -start.Z));
        return edges[shape] = new GroundEdge(Columns.Of(cells), (x, z) => (x, z));
    }
}
