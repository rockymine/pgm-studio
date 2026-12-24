using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Export.Authors;

/// <summary>
/// Simplifies the outline of a real island into shapes: its Douglas-Peucker exterior as one "add" polygon, and each hole as a "subtract" one.
/// </summary>
public static class IslandSimplifier
{
    /// <summary>An island as shapes, none where its outline holds no area.</summary>
    public sealed record Result(IReadOnlyList<SketchShape> Shapes, int ExteriorVertices, int Holes);

    /// <summary>Simplify one island outline (exterior + holes) into the shapes that draw it.</summary>
    public static Result Simplify(IReadOnlyList<double[]> exterior,
        IReadOnlyList<IReadOnlyList<double[]>>? holes = null, double tolerance = 2.0)
    {
        if (exterior.Count < 3) return new Result([], 0, 0);

        var simple = PolygonSimplify.Simplify(exterior, holes ?? [], tolerance, minHoleArea: 8);
        List<SketchShape> shapes = [Poly("island", simple.Exterior, "add"), .. simple.Holes.Select((hole, at) => Poly($"hole{at}", hole, "subtract"))];
        return new Result(shapes, simple.Exterior.Count, shapes.Count - 1);
    }

    /// <summary>The layout that draws every island of a map, each an unmirrored group whose id leads its shapes' ids.</summary>
    public static string SimplifyMap(
        IReadOnlyList<(string Id, IReadOnlyList<double[]> Exterior, IReadOnlyList<IReadOnlyList<double[]>> Holes)> islands,
        double tolerance = 2.0)
    {
        var shapes = new List<SketchShape>();
        var groups = new List<SketchGroup>();
        foreach (var (id, exterior, holes) in islands)
        {
            var drawn = Simplify(exterior, holes, tolerance).Shapes;
            if (drawn.Count == 0) continue;
            foreach (var shape in drawn) shape.Id = $"i{id}_{shape.Id}";
            shapes.AddRange(drawn);
            groups.Add(new SketchGroup { Id = $"i{id}", Name = $"Island {id}", Mirrors = false, ShapeIds = [.. drawn.Select(shape => shape.Id)] });
        }
        return LayoutText.Ground(shapes, groups);
    }

    private static SketchShape Poly(string id, IReadOnlyList<double[]> ring, string op) =>
        new() { Id = id, Type = "polygon", Operation = op, Vertices = [.. ring] };
}
