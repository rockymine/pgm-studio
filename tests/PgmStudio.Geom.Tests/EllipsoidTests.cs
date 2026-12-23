namespace PgmStudio.Geom.Tests;

/// <summary>An ellipsoid holds what lies within its radii, and several together are read block by block.</summary>
public sealed class EllipsoidTests
{
    [Test]
    public async Task An_ellipsoid_is_whole_at_its_centre_and_ends_at_its_radii()
    {
        var body = new Ellipsoid(new Vec3(0, 0, 0), new Vec3(5, 3, 5));

        await Assert.That(body.Quadric(new Vec3(0, 0, 0))).IsEqualTo(0);
        await Assert.That(body.Quadric(new Vec3(5, 0, 0))).IsEqualTo(1);
        await Assert.That(body.Quadric(new Vec3(0, 4, 0))).IsGreaterThan(1);
    }

    [Test]
    public async Task The_blocks_of_several_ellipsoids_are_every_block_one_of_them_holds()
    {
        Ellipsoid[] bodies = [new(new Vec3(0, 0, 0), new Vec3(5, 3.5, 5)), new(new Vec3(-4, 4, 1), new Vec3(3.5, 2.5, 3.5))];
        var blocks = Ellipsoid.Blocks(bodies).ToDictionary(block => (block.X, block.Y, block.Z), block => (block.Quadric, block.Body));

        for (var y = 0; y <= 12; y++)
            for (var z = -12; z <= 12; z++)
                for (var x = -12; x <= 12; x++)
                {
                    var nearest = bodies.Min(body => body.Quadric(new Vec3(x, y, z)));
                    await Assert.That(blocks.TryGetValue((x, y, z), out var block)).IsEqualTo(nearest <= 1);
                    if (nearest <= 1) await Assert.That((block.Quadric, bodies[block.Body].Quadric(new Vec3(x, y, z)))).IsEqualTo((nearest, nearest));
                }
        await Assert.That(blocks.Keys.Min(block => block.Y)).IsEqualTo(0);
    }
}
