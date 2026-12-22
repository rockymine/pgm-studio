using PgmStudio.Build.Brushes;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Brushes;

/// <summary>A blob keeps its heart and its base whole and leaves a share of its rim open.</summary>
public sealed class BlobTests
{
    [Test]
    public async Task Only_the_rim_over_the_base_is_left_open()
    {
        Ellipsoid[] lobes = [new(new Vec3(0, 0, 0), new Vec3(9, 7, 8))];
        var whole = Ellipsoid.Blocks(lobes).ToDictionary(block => (block.X, block.Y, block.Z), block => block.Quadric);
        var blob = Blob.Blocks(lobes, seed: 3).ToDictionary(block => (block.X, block.Y, block.Z), block => block.OnRim);
        var open = whole.Where(block => !blob.ContainsKey(block.Key)).ToList();

        await Assert.That(open).IsNotEmpty();
        await Assert.That(open.All(block => block.Key.Y > 0 && block.Value > Blob.Rim)).IsTrue();
        await Assert.That(blob.All(block => block.Value == whole[block.Key] > Blob.Rim)).IsTrue();
        await Assert.That(blob.Any(block => block.Value && block.Key.Y > 0)).IsTrue();
    }
}
