using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>Ear-clip triangulation + barycentric height interpolation (the TIN surface for anchor heights).</summary>
public sealed class TriangulationTests
{
    private static double[] P(double x, double z) => [x, z];

    [Test]
    public async Task Square_triangulates_to_two_triangles()
    {
        var poly = new List<double[]> { P(0, 0), P(4, 0), P(4, 4), P(0, 4) };
        var tris = Triangulation.EarClip(poly);
        await Assert.That(tris.Count).IsEqualTo(2);          // a quad → 2 triangles
    }

    [Test]
    public async Task Concave_L_triangulates_without_leaving_the_shape()
    {
        // L on a 2×3 grid (the library L) — 6 vertices, one reflex corner → 4 triangles.
        var poly = new List<double[]> { P(0, 0), P(1, 0), P(1, 2), P(2, 2), P(2, 3), P(0, 3) };
        var tris = Triangulation.EarClip(poly);
        await Assert.That(tris.Count).IsEqualTo(4);          // n-2 for a simple polygon
    }

    [Test]
    public async Task Ramp_interpolates_linearly()
    {
        // A unit-scaled square ramp: north edge (z=0) at height 0, south edge (z=10) at height 10.
        var poly = new List<double[]> { P(0, 0), P(10, 0), P(10, 10), P(0, 10) };
        var heights = new double[] { 0, 0, 10, 10 };
        var tris = Triangulation.EarClip(poly);
        // Mid-height at z=5, regardless of x.
        await Assert.That(Triangulation.Interpolate(poly, heights, tris, 3, 5)).IsEqualTo(5).Within(1e-6);
        await Assert.That(Triangulation.Interpolate(poly, heights, tris, 8, 5)).IsEqualTo(5).Within(1e-6);
        await Assert.That(Triangulation.Interpolate(poly, heights, tris, 5, 2)).IsEqualTo(2).Within(1e-6);
    }

    [Test]
    public async Task Vertex_query_returns_its_own_height()
    {
        var poly = new List<double[]> { P(0, 0), P(10, 0), P(10, 10), P(0, 10) };
        var heights = new double[] { 1, 2, 3, 4 };
        var tris = Triangulation.EarClip(poly);
        // A point just inside the (10,10) corner reads ~its height (3).
        await Assert.That(Triangulation.Interpolate(poly, heights, tris, 9.99, 9.99)).IsEqualTo(3).Within(0.05);
    }

    [Test]
    public async Task Outside_point_falls_back_to_nearest_vertex_height()
    {
        var poly = new List<double[]> { P(0, 0), P(10, 0), P(10, 10), P(0, 10) };
        var heights = new double[] { 0, 0, 0, 50 };          // only the (0,10) corner is tall
        var tris = Triangulation.EarClip(poly);
        // Well outside, nearest to (0,10) → 50.
        await Assert.That(Triangulation.Interpolate(poly, heights, tris, -5, 15)).IsEqualTo(50).Within(1e-6);
    }

    [Test]
    public async Task A_raster_reproduces_a_plane_exactly_inside_the_hull()
    {
        var random = new Random(21);
        var points = Enumerable.Range(0, 40).Select(_ => new[] { random.NextDouble() * 24 - 2, random.NextDouble() * 18 - 2 }).ToList();
        points.AddRange([P(-3, -3), P(23, -3), P(-3, 19), P(23, 19)]);
        var heights = points.Select(p => 4 + 0.75 * p[0] - 1.5 * p[1]).ToList();
        var field = Triangulation.Raster(points, heights, PgmStudio.Geom.Algorithms.Delaunay.Triangulate(points), 20, 16);
        for (var cell = 0; cell < field.Length; cell++)
            await Assert.That(field[cell]).IsEqualTo(4 + 0.75 * (cell % 20) - 1.5 * (cell / 20)).Within(1e-9);
    }

    [Test]
    public async Task A_cell_outside_the_hull_reads_its_nearest_points_height()
    {
        var points = new List<double[]> { P(2, 2), P(5, 2), P(2, 5) };
        double[] heights = [1, 7, 4];
        var field = Triangulation.Raster(points, heights, PgmStudio.Geom.Algorithms.Delaunay.Triangulate(points), 10, 10);
        await Assert.That(field[9 * 10 + 0]).IsEqualTo(4);
        await Assert.That(field[0]).IsEqualTo(1);
        await Assert.That(field[2 * 10 + 9]).IsEqualTo(7);
        await Assert.That(field[3 * 10 + 3]).IsEqualTo(Triangulation.Interpolate(points, heights, [(0, 1, 2)], 3, 3)).Within(1e-12);
    }
}
