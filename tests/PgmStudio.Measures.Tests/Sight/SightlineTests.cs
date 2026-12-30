using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class SightlineTests
{
    private static readonly PieceId Near = new("chest", "red", 0);
    private static readonly PieceId Far = new("chest", "blue", 0);

    [Test]
    public async Task A_wall_between_two_chests_stops_the_sight_and_open_ground_does_not()
    {
        var record = SpaceFixtures.Record();
        record.LayRect(-6, 0, -6, 0, 10, 10, Near);
        record.LayRect(6, 0, 6, 0, 10, 10, Far);
        var world = SpaceFixtures.World();
        var space = new Space(record, world, SpaceFixtures.Ground());
        var seat = new WalkPlace(-5, 0, 9);

        await Assert.That(Sightline.Sees(space, seat, Far)).IsTrue();
        await Assert.That(Relations.InSightOf(space, Near, Far).Holds).IsTrue();

        for (var z = -10; z <= 10; z++)
            for (var y = 10; y <= 20; y++)
                world.SetBlock(0, y, z, Blocks.Stone);

        await Assert.That(Sightline.Sees(space, seat, Far)).IsFalse();
        await Assert.That(Relations.InSightOf(space, Near, Far).Holds).IsFalse();
        await Assert.That(Sightline.Sees(new Space(record), seat, Far)).IsNull();
    }
}
