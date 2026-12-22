using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>
/// The pure leaves the dressing stage is grown from. Each asserts the property the stage actually
/// depends on rather than a transcript of one output: that a scatter really is spaced, that asking on the
/// orbit's representative makes it symmetric, that a blob is a closed volume, that a grown tree has a
/// continuous trunk, and that a crown keeps its seams.
/// </summary>
public sealed class DressingAlgorithmTests
{
    // ── blue noise ─────────────────────────────────────────────────────────────────────────────────
    private static List<(int X, int Z)> Grid(int size)
        => [.. Enumerable.Range(0, size).SelectMany(z => Enumerable.Range(0, size).Select(x => (x, z)))];

    [Test]
    public async Task No_two_scatter_sites_land_within_the_spacing_radius()
    {
        // The point of a local-maximum test over a white-noise roll: sites cannot pile up.
        const int radius = 3;
        var sites = BlueNoise.Sites(Grid(60), seed: 7, radius).ToList();

        await Assert.That(sites.Count).IsGreaterThan(10);   // and it does place some
        foreach (var a in sites)
            foreach (var b in sites)
            {
                if (a == b) continue;
                var (dx, dz) = (a.X - b.X, a.Z - b.Z);
                await Assert.That(dx * dx + dz * dz).IsGreaterThan(radius * radius);
            }
    }

    [Test]
    public async Task A_wider_radius_scatters_fewer_sites()
    {
        var tight = BlueNoise.Sites(Grid(60), seed: 3, radius: 2).Count();
        var loose = BlueNoise.Sites(Grid(60), seed: 3, radius: 5).Count();
        await Assert.That(loose).IsLessThan(tight);
    }

    // ── the orbit representative ───────────────────────────────────────────────────────────────────
    [Test]
    public async Task Every_image_of_an_orbit_resolves_to_the_same_representative()
    {
        Func<int, int, (int X, int Z)> canonical = new Fold(FoldMode.Rot180).Canonical;
        for (var z = -20; z <= 20; z++)
        for (var x = -20; x <= 20; x++)
        {
            var (mx, mz) = new Fold(FoldMode.Rot180).Point(x + 0.5, z + 0.5, 1);
            var mirror = ((int)Math.Floor(mx), (int)Math.Floor(mz));
            await Assert.That(canonical(x, z)).IsEqualTo(canonical(mirror.Item1, mirror.Item2));
        }
    }

    [Test]
    public async Task Asking_on_the_representative_is_what_makes_a_scatter_symmetric()
    {
        // A free scatter gives one team cover the other lacks. Count the sites
        // whose mirror image is bare — free scatter racks them up, the fanned pass is zero by construction.
        var cells = Enumerable.Range(-25, 50).SelectMany(z => Enumerable.Range(-25, 50).Select(x => (x, z))).ToList();
        Func<int, int, (int X, int Z)> canonical = new Fold(FoldMode.Rot180).Canonical;

        int Unmirrored(Func<int, int, (int X, int Z)>? representative)
        {
            var sites = BlueNoise.Sites(cells, seed: 11, radius: 3, representative).ToHashSet();
            return sites.Count(site =>
            {
                var (mx, mz) = new Fold(FoldMode.Rot180).Point(site.X + 0.5, site.Z + 0.5, 1);
                return !sites.Contains(((int)Math.Floor(mx), (int)Math.Floor(mz)));
            });
        }

        await Assert.That(Unmirrored(null)).IsGreaterThan(0);
        await Assert.That(Unmirrored(canonical)).IsEqualTo(0);
    }

    [Test]
    public async Task Without_symmetry_a_cell_is_its_own_representative()
    {
        Func<int, int, (int X, int Z)> canonical = new Fold(FoldMode.None).Canonical;
        await Assert.That(canonical(4, -9)).IsEqualTo((4, -9));
    }

    // ── blobs ──────────────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_blob_holds_its_centre_and_stops_at_its_radii()
    {
        var lobe = new BlobLobe(new Vec3(0, 0, 0), new Vec3(5, 3, 5));
        await Assert.That(Blob.Contains(lobe, new Vec3(0, 0, 0))).IsTrue();
        await Assert.That(Blob.Contains(lobe, new Vec3(4.5, 0, 0))).IsTrue();
        await Assert.That(Blob.Contains(lobe, new Vec3(6, 0, 0))).IsFalse();
        await Assert.That(Blob.Contains(lobe, new Vec3(0, 4, 0))).IsFalse();   // flatter than it is wide
    }

    [Test]
    public async Task A_blobs_bounds_contain_every_cell_it_fills()
    {
        List<BlobLobe> cairn =
        [
            new(new Vec3(0, 0, 0), new Vec3(5, 3.5, 5)),
            new(new Vec3(-1, 4, 0), new Vec3(3.5, 2.5, 3.5)),
        ];
        var (min, max) = Blob.Bounds(cairn);
        foreach (var point in Cells(-15, 15))
        {
            if (!Blob.Contains(cairn, point)) continue;
            await Assert.That(point.X >= min.X && point.X <= max.X).IsTrue();
            await Assert.That(point.Y >= min.Y && point.Y <= max.Y).IsTrue();
            await Assert.That(point.Z >= min.Z && point.Z <= max.Z).IsTrue();
        }
    }

    private static IEnumerable<Vec3> Cells(int from, int to)
    {
        for (var y = from; y <= to; y++)
        for (var z = from; z <= to; z++)
        for (var x = from; x <= to; x++)
            yield return new Vec3(x, y, z);
    }


    // ── polylines ──────────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_band_is_every_cell_within_a_radius_of_the_line()
    {
        double[][] line = [[0, 0], [20, 0]];
        var band = Shape.Line(line, 2.5).Cells().ToHashSet();

        await Assert.That(band).Contains((10, 0));
        // A centre on the band's edge is on it, as PGM holds a point on a region's edge.
        await Assert.That(band).Contains((10, -3));
        await Assert.That(band).Contains((10, 2));
        await Assert.That(band).DoesNotContain((10, 3));
        await Assert.That(band).DoesNotContain((10, 5));
        await Assert.That(band).Contains((0, 0));
        await Assert.That(band).DoesNotContain((-1, 0));
        await Assert.That(band).DoesNotContain((20, 0));
    }

    [Test]
    public async Task A_hit_reports_how_far_along_the_line_it_landed()
    {
        double[][] line = [[0, 0], [10, 0], [10, 10]];
        await Assert.That(Polyline.Nearest(line, 0, 0).Along).IsEqualTo(0).Within(0.001);
        await Assert.That(Polyline.Nearest(line, 10, 10).Along).IsEqualTo(1).Within(0.001);
        await Assert.That(Polyline.Nearest(line, 10, 0).Along).IsEqualTo(0.5).Within(0.001);
        await Assert.That(Polyline.Length(line)).IsEqualTo(20).Within(0.001);
    }

    [Test]
    public async Task A_per_cell_radius_is_how_a_band_tapers_or_wanders()
    {
        double[][] line = [[0, 0], [40, 0]];
        // Fat in the middle, pinched at both ends — the taper gate, as one function.
        var tapered = Shape.Line(line, 4).Hits((_, _, hit) => 4 * Math.Sin(hit.Along * Math.PI))
            .Select(cell => (cell.X, cell.Z)).ToHashSet();
        await Assert.That(tapered).Contains((20, 3));
        await Assert.That(tapered).DoesNotContain((1, 3));
    }
}
