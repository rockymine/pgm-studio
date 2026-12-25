using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>PGM's arithmetic over <see cref="HalfPlanes.Cover"/> holds exactly the cells <see cref="Polygon.CentresInside"/> gives.</summary>
public sealed class HalfPlaneTests
{
    public static IEnumerable<Func<(int X, int Z)[]>> Rings()
    {
        yield return () => [(0, -10), (10, 0), (0, 10), (-10, 0)];
        yield return () => [(-40, -30), (-30, -40), (40, 30), (30, 40)];
        yield return () => [(0, 0), (40, 20), (40, 30), (0, 10)];
        yield return () => [(0, 0), (20, 10), (0, 20), (6, 10)];
        yield return () => [(0, 0), (30, 0), (30, 8), (12, 8), (8, 26), (0, 26)];
        yield return () => [(0, 0), (0, 10), (0, 20), (20, 20), (25, 10), (20, 0), (10, 0), (0, 0)];
        yield return () => [(-16, -44), (44, 16), (16, 44), (-44, -16)];
    }

    [Test]
    public async Task A_plane_may_state_a_fractional_normal_and_holds_its_own_points()
    {
        var half = new HalfPlane(2, 0, 0.5, 0.25);
        await Assert.That(half.Contains(2, 0)).IsTrue();
        await Assert.That(half.Contains(0, 4.5)).IsTrue();
        await Assert.That(half.Contains(0, 3.5)).IsFalse();
    }

    [Test]
    public async Task A_plane_with_a_zero_normal_leaves_a_point_where_it_is() =>
        await Assert.That(new HalfPlane(2, 0, 0, 0).Image(5, 7)).IsEqualTo((5.0, 7.0));

    [Test]
    public async Task A_point_and_its_image_lie_as_far_from_the_plane_on_either_side()
    {
        await Assert.That(new HalfPlane(2, 0, 3, 0).Image(5, 7)).IsEqualTo((-1.0, 7.0));
        var (x, z) = new HalfPlane(0.5, 0.5, 1, 1).Image(-3.5, -1.5);
        await Assert.That(x).IsEqualTo(2.5).Within(1e-9);
        await Assert.That(z).IsEqualTo(4.5).Within(1e-9);
        await Assert.That(z).IsLessThan(4.5);
    }

    [Test]
    [MethodDataSource(nameof(Rings))]
    public async Task PGM_holds_exactly_the_blocks_the_studio_draws((int X, int Z)[] corners)
    {
        await Assert.That(Disagreements(corners)).IsEmpty();
    }

    [Test]
    public async Task Random_star_rings_hold_exactly_the_blocks_the_studio_draws()
    {
        var random = new Random(1218);
        var failures = new List<string>();
        for (var trial = 0; trial < 300; trial++)
        {
            var count = random.Next(3, 12);
            var angles = Enumerable.Range(0, count).Select(_ => random.NextDouble() * 2 * Math.PI).Order().ToList();
            var corners = angles
                .Select(angle => (X: (int)Math.Round(Math.Cos(angle) * random.Next(4, 40)),
                                  Z: (int)Math.Round(Math.Sin(angle) * random.Next(4, 40))))
                .ToArray();
            if (!Simple(corners)) continue;
            var disagreements = Disagreements(corners);
            if (disagreements.Count > 0)
                failures.Add($"{string.Join(" ", corners)}: {disagreements.Count} blocks, first {disagreements[0]}");
        }
        await Assert.That(failures).IsEmpty();
    }

    [Test]
    public async Task A_convex_ring_is_one_piece()
    {
        var pieces = HalfPlanes.Cover([(-40, -30), (-30, -40), (40, 30), (30, 40)]);

        await Assert.That(pieces.Count).IsEqualTo(1);
        await Assert.That(pieces[0].Halves.Count).IsEqualTo(4);
    }

    [Test]
    public async Task A_rectangle_needs_no_half()
    {
        var pieces = HalfPlanes.Cover([(0, 0), (10, 0), (10, 5), (0, 5)]);

        await Assert.That(pieces.Count).IsEqualTo(1);
        await Assert.That(pieces[0].Halves).IsEmpty();
        await Assert.That(pieces[0].Bounds).IsEqualTo(new Rectangle(0, 0, 10, 5));
    }

    [Test]
    public async Task Every_plane_keeps_its_margin_from_every_centre()
    {
        var close = new List<string>();
        foreach (var make in Rings())
            foreach (var piece in HalfPlanes.Cover(make()))
                foreach (var half in piece.Halves)
                {
                    var offset = half.NormalX * half.OriginX + half.NormalZ * half.OriginZ;
                    for (var x = -60; x <= 60; x++)
                        for (var z = -60; z <= 60; z++)
                        {
                            var distance = Math.Abs(half.NormalX * (x + 0.5) + half.NormalZ * (z + 0.5) - offset);
                            if (distance < HalfPlanes.Margin - 1e-9) close.Add($"{half} at {x}, {z}");
                        }
                }
        await Assert.That(close).IsEmpty();
    }

    [Test]
    public async Task A_ring_with_no_area_has_no_piece()
    {
        await Assert.That(HalfPlanes.Cover([(0, 0), (5, 5), (10, 10)])).IsEmpty();
    }

    private static List<(int X, int Z)> Disagreements((int X, int Z)[] corners)
    {
        var pieces = HalfPlanes.Cover(corners);
        var ring = corners.Select(corner => (IReadOnlyList<double>)[corner.X, corner.Z]).ToList();
        int minX = corners.Min(c => c.X) - 2, maxX = corners.Max(c => c.X) + 2;
        int minZ = corners.Min(c => c.Z) - 2, maxZ = corners.Max(c => c.Z) + 2;
        var drawn = Polygon.CentresInside(ring, minX, minZ, maxX, maxZ);

        var width = maxX - minX + 1;
        var disagreements = new List<(int X, int Z)>();
        for (var z = minZ; z <= maxZ; z++)
            for (var x = minX; x <= maxX; x++)
                if (drawn[(z - minZ) * width + (x - minX)] != pieces.Any(piece => piece.Contains(new Column(x, z))))
                    disagreements.Add((x, z));
        return disagreements;
    }

    private static bool Simple((int X, int Z)[] corners)
    {
        var count = corners.Length;
        for (var i = 0; i < count; i++)
        {
            if (corners[i] == corners[(i + 1) % count]) return false;
            for (var j = i + 1; j < count; j++)
            {
                if (j == i || (j + 1) % count == i || (i + 1) % count == j) continue;
                if (Cross(corners[i], corners[(i + 1) % count], corners[j], corners[(j + 1) % count])) return false;
            }
        }
        return true;
    }

    private static bool Cross((int X, int Z) a, (int X, int Z) b, (int X, int Z) c, (int X, int Z) d)
    {
        static long Side((int X, int Z) p, (int X, int Z) q, (int X, int Z) r) =>
            Math.Sign((long)(q.X - p.X) * (r.Z - p.Z) - (long)(q.Z - p.Z) * (r.X - p.X));
        return Side(a, b, c) * Side(a, b, d) <= 0 && Side(c, d, a) * Side(c, d, b) <= 0;
    }
}
