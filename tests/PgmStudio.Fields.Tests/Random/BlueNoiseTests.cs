using PgmStudio.Fields.Random;

namespace PgmStudio.Fields.Tests.Random;

/// <summary>Scatter sites keep their distance from each other.</summary>
public sealed class BlueNoiseTests
{
    private static List<(int X, int Z)> Grid(int size)
        => [.. Enumerable.Range(0, size).SelectMany(z => Enumerable.Range(0, size).Select(x => (x, z)))];

    [Test]
    public async Task No_two_scatter_sites_land_within_the_spacing_radius()
    {
        const int radius = 3;
        var sites = BlueNoise.Sites(Grid(60), seed: 7, radius).ToList();

        await Assert.That(sites.Count).IsGreaterThan(10);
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
}
