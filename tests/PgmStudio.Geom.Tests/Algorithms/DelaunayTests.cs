using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>Bowyer–Watson answers a Delaunay triangulation of the points' convex hull.</summary>
public sealed class DelaunayTests
{
    private static List<double[]> Scattered(int count, int seed, double width, double depth)
    {
        var random = new Random(seed);
        return [.. Enumerable.Range(0, count).Select(_ => new[] { random.NextDouble() * width, random.NextDouble() * depth })];
    }

    private static double Cross(double[] a, double[] b, double[] c)
        => (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);

    private static double HullArea(List<double[]> points)
    {
        var sorted = points.OrderBy(p => p[0]).ThenBy(p => p[1]).ToList();
        var hull = new List<double[]>();
        foreach (var pass in new[] { sorted, Enumerable.Reverse(sorted).ToList() })
        {
            var start = hull.Count;
            foreach (var point in pass)
            {
                while (hull.Count >= start + 2 && Cross(hull[^2], hull[^1], point) <= 0) hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            hull.RemoveAt(hull.Count - 1);
        }
        var area = 0.0;
        for (var i = 0; i < hull.Count; i++) area += hull[i][0] * hull[(i + 1) % hull.Count][1] - hull[(i + 1) % hull.Count][0] * hull[i][1];
        return area / 2;
    }

    [Test]
    public async Task No_triangles_circumcircle_holds_another_point()
    {
        var points = Scattered(120, 4, 60, 40);
        var triangles = Delaunay.Triangulate(points);
        foreach (var (a, b, c) in triangles)
        {
            double[] pa = points[a], pb = points[b], pc = points[c];
            var twice = 2 * Cross(pa, pb, pc);
            await Assert.That(twice).IsGreaterThan(0);
            double bx = pb[0] - pa[0], bz = pb[1] - pa[1], cx = pc[0] - pa[0], cz = pc[1] - pa[1];
            double bb = bx * bx + bz * bz, cc = cx * cx + cz * cz;
            double centreX = (cz * bb - bz * cc) / twice, centreZ = (bx * cc - cx * bb) / twice;
            var radiusSquared = centreX * centreX + centreZ * centreZ;
            for (var other = 0; other < points.Count; other++)
            {
                if (other == a || other == b || other == c) continue;
                double dx = points[other][0] - pa[0] - centreX, dz = points[other][1] - pa[1] - centreZ;
                await Assert.That(dx * dx + dz * dz).IsGreaterThanOrEqualTo(radiusSquared * (1 - 1e-9));
            }
        }
    }

    [Test]
    public async Task The_triangles_tile_the_convex_hull()
    {
        var points = Scattered(200, 9, 90, 50);
        points.AddRange(Enumerable.Range(0, 30).Select(i => new double[] { i * 3, 0 }));
        var triangles = Delaunay.Triangulate(points);
        var area = triangles.Sum(t => Cross(points[t.A], points[t.B], points[t.C]) / 2);
        await Assert.That(area).IsEqualTo(HullArea(points)).Within(1e-6);
        await Assert.That(triangles.Count).IsEqualTo(2 * points.Count - 2 - HullCount(points));
    }

    /// <summary>The points on the hull's boundary, a point in the middle of a hull edge included.</summary>
    private static int HullCount(List<double[]> points)
    {
        var sorted = points.OrderBy(p => p[0]).ThenBy(p => p[1]).ToList();
        var count = 0;
        foreach (var pass in new[] { sorted, Enumerable.Reverse(sorted).ToList() })
        {
            var chain = new List<double[]>();
            foreach (var point in pass)
            {
                while (chain.Count >= 2 && Cross(chain[^2], chain[^1], point) < 0) chain.RemoveAt(chain.Count - 1);
                chain.Add(point);
            }
            count += chain.Count - 1;
        }
        return count;
    }

    [Test]
    public async Task A_repeated_point_is_left_out_and_a_line_has_no_triangle()
    {
        var points = new List<double[]> { new[] { 0.0, 0 }, new[] { 4.0, 0 }, new[] { 0.0, 4 }, new[] { 4.0, 0 } };
        var triangles = Delaunay.Triangulate(points);
        await Assert.That(triangles.Count).IsEqualTo(1);
        await Assert.That(triangles.SelectMany(t => new[] { t.A, t.B, t.C }).Contains(3)).IsFalse();

        var line = Enumerable.Range(0, 6).Select(i => new double[] { i, 2 * i }).ToList();
        await Assert.That(Delaunay.Triangulate(line)).IsEmpty();
    }

    [Test]
    public async Task Heights_over_the_triangles_match_scipys_linear_interpolator()
    {
        // scipy.interpolate.LinearNDInterpolator over these five points answers 2.5, 2.25 and 4.0.
        var points = new List<double[]> { new[] { 0.0, 0, 0 }, new[] { 4.0, 0, 4 }, new[] { 0.0, 4, 8 }, new[] { 4.0, 4, 1 }, new[] { 2.0, 1, 3 } };
        var triangles = Delaunay.Triangulate(points);
        await Assert.That(Triangulation.Interpolate(points, triangles, 1, 1)).IsEqualTo(2.5).Within(1e-12);
        await Assert.That(Triangulation.Interpolate(points, triangles, 3, 3)).IsEqualTo(2.25).Within(1e-12);
        await Assert.That(Triangulation.Interpolate(points, triangles, 2, 3)).IsEqualTo(4.0).Within(1e-12);
    }

    private static List<double[]> Lattice(double step, double moved)
    {
        var random = new Random(3);
        return [.. from x in Enumerable.Range(0, 9) from z in Enumerable.Range(0, 7)
                   select new[] { x * step + moved, z * step + moved, random.Next(4, 12) }];
    }

    private static double[] Surface(List<double[]> points, Func<double, double, (double X, double Z)> at)
    {
        var triangles = Delaunay.Triangulate(points);
        return [.. from x in Enumerable.Range(1, 30) from z in Enumerable.Range(1, 22)
                   let place = at(x + 0.25, z + 0.75) select Triangulation.Interpolate(points, triangles, place.X, place.Z)];
    }

    private static async Task Same(double[] surface, double[] other)
    {
        for (var at = 0; at < surface.Length; at++) await Assert.That(other[at]).IsEqualTo(surface[at]).Within(1e-6);
    }

    [Test]
    [Arguments(0.5)]
    [Arguments(0.1)]
    [Arguments(-333.35)]
    public async Task A_lattice_has_the_same_surface_wherever_it_starts(double moved)
    {
        await Same(Surface(Lattice(4.1, 0), (x, z) => (x, z)), Surface(Lattice(4.1, moved), (x, z) => (x + moved, z + moved)));
    }

    [Test]
    public async Task A_lattice_has_the_same_surface_in_any_order_and_mirrored()
    {
        var points = Lattice(4.1, 0.3);
        var surface = Surface(points, (x, z) => (x, z));
        var shuffled = points.ToList();
        new Random(8).Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(shuffled));
        await Same(surface, Surface(shuffled, (x, z) => (x, z)));
        await Same(surface, Surface([.. points.Select(point => new[] { -point[0], point[1], point[2] })], (x, z) => (-x, z)));
        await Same(surface, Surface([.. points.Select(point => new[] { point[1], point[0], point[2] })], (x, z) => (z, x)));
    }

    [Test]
    public async Task Points_on_one_circle_are_joined_where_their_heights_are_nearest()
    {
        double[][] square = [[0, 0, 9], [4, 0, 5], [4, 4, 1], [0, 4, 6]];
        var joined = Delaunay.Triangulate(square);
        await Assert.That(joined.Count).IsEqualTo(2);
        await Assert.That(joined.All(triangle => new[] { triangle.A, triangle.B, triangle.C }.Intersect([1, 3]).Count() == 2)).IsTrue();

        List<double[]> ring = [.. Enumerable.Range(0, 12).Select(i => new[] { 5 * Math.Cos(i * Math.PI / 6), 5 * Math.Sin(i * Math.PI / 6), i % 5 })];
        var triangles = Delaunay.Triangulate(ring);
        await Assert.That(triangles.Count).IsEqualTo(10);
        await Assert.That(triangles.Sum(t => Cross(ring[t.A], ring[t.B], ring[t.C]) / 2)).IsEqualTo(HullArea(ring)).Within(1e-9);
    }

    [Test]
    public async Task Of_points_a_hair_apart_the_first_stands()
    {
        double[][] square = [[0, 0, 1], [8, 0, 1], [8, 8, 1], [0, 8, 1]];

        var triangles = Delaunay.Triangulate([.. square, [8 + 1e-12, 8 - 1e-12, 5]]);

        await Assert.That(triangles.Count).IsEqualTo(2);
        await Assert.That(triangles.All(corners => corners.A < 4 && corners.B < 4 && corners.C < 4)).IsTrue();
    }
}
