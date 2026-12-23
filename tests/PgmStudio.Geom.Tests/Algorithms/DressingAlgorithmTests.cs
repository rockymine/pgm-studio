using PgmStudio.Fields.Random;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>
/// The pure leaves the dressing stage is grown from. Each asserts the property the stage actually
/// depends on rather than a transcript of one output: that asking on the
/// orbit's representative makes it symmetric, that a blob is a closed volume, that a grown tree has a
/// continuous trunk, and that a crown keeps its seams.
/// </summary>
public sealed class DressingAlgorithmTests
{
    // ── the orbit representative ───────────────────────────────────────────────────────────────────
    [Test]
    public async Task Every_image_of_an_orbit_resolves_to_the_same_representative()
    {
        Func<int, int, Column> canonical = new Fold(FoldMode.Rot180).Canonical;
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
        Func<int, int, (int X, int Z)> canonical = (x, z) => new Fold(FoldMode.Rot180).Canonical(x, z);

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
        Func<int, int, Column> canonical = new Fold(FoldMode.None).Canonical;
        await Assert.That(canonical(4, -9)).IsEqualTo((4, -9));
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
