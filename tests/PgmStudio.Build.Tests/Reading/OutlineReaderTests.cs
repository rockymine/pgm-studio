using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

public class OutlineReaderTests
{
    private static StatedOutline Ellipse => new() { Type = OutlineKinds.Ellipse, CenterX = 10, CenterZ = 4, Radius = 6 };

    [Test]
    public async Task An_ellipse_with_one_radius_is_a_circle()
    {
        var shape = OutlineReader.ShapeOf(Ellipse)!;

        await Assert.That(shape.Contains(10, 9.9)).IsTrue();
        await Assert.That(shape.Contains(15.9, 4)).IsTrue();
        await Assert.That(shape.Contains(10, 10.1)).IsFalse();
    }

    [Test]
    public async Task An_ellipse_takes_its_second_radius_and_its_turn()
    {
        var outline = Ellipse;
        (outline.RadiusZ, outline.Turn) = (2, 90);
        var shape = OutlineReader.ShapeOf(outline)!;

        await Assert.That(shape.Contains(10, 9)).IsTrue();
        await Assert.That(shape.Contains(15, 4)).IsFalse();
    }

    [Test]
    public async Task A_polygons_handles_curve_its_edge()
    {
        double[][] corners = [[0, 0], [10, 0], [10, 10], [0, 10]];
        var straight = OutlineReader.ShapeOf(new() { Type = OutlineKinds.Polygon, Vertices = corners })!;
        var curved = OutlineReader.ShapeOf(new()
        {
            Type = OutlineKinds.Polygon, Vertices = corners,
            Controls = new() { ["0"] = new() { Out = [2, -6] }, ["1"] = new() { In = [8, -6] } },
        })!;

        await Assert.That(straight.Contains(5, -2)).IsFalse();
        await Assert.That(curved.Contains(5, -2)).IsTrue();
    }

    [Test]
    public async Task Every_kind_that_states_what_it_reads_draws()
    {
        StatedOutline[] outlines =
        [
            new() { Type = OutlineKinds.Point, Vertices = [[3, 5]] },
            new() { Type = OutlineKinds.Rectangle, MinX = 0, MinZ = 0, MaxX = 4, MaxZ = 6 },
            new() { Type = OutlineKinds.Polygon, Vertices = [[0, 0], [8, 0], [4, 8]] },
            Ellipse,
            new() { Type = OutlineKinds.Polyline, Vertices = [[0, 0], [8, 0]], Radius = 2 },
        ];

        await Assert.That(outlines.Select(outline => outline.Type)).IsEquivalentTo(OutlineKinds.Drawn);
        foreach (var outline in outlines)
            await Assert.That(OutlineReader.ShapeOf(outline)?.Cells().Any()).IsTrue().Because(outline.Type);
    }

    [Test]
    public async Task An_outline_that_states_too_little_draws_nothing()
    {
        StatedOutline[] outlines =
        [
            new() { Type = "blob", CenterX = 0, CenterZ = 0, Radius = 5 },
            new() { Type = OutlineKinds.Point },
            new() { Type = OutlineKinds.Rectangle, MinX = 0, MinZ = 0, MaxX = 4 },
            new() { Type = OutlineKinds.Polygon, Vertices = [[0, 0], [8, 0]] },
            new() { Type = OutlineKinds.Polygon, Vertices = [[0, 0], [8, 0], [double.NaN, 8]] },
            new() { Type = OutlineKinds.Polygon, Vertices = [[0, 0], [8, 0], [4]] },
            new() { Type = OutlineKinds.Ellipse, Radius = 5 },
            new() { Type = OutlineKinds.Ellipse, CenterX = 0, CenterZ = 0 },
            new() { Type = OutlineKinds.Ellipse, CenterX = 0, CenterZ = 0, Radius = 5, RadiusZ = 0 },
            new() { Type = OutlineKinds.Polyline, Vertices = [[0, 0]], Radius = 2 },
            new() { Type = OutlineKinds.Polyline, Vertices = [[0, 0], [8, 0]] },
        ];

        foreach (var outline in outlines)
            await Assert.That(OutlineReader.ShapeOf(outline)).IsNull().Because($"a {outline.Type} that lacks a field");
    }
}
