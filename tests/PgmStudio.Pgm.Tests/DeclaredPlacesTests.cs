using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

public sealed class DeclaredPlacesTests
{
    [Test]
    public async Task A_spawn_at_a_point_is_the_block_the_point_lies_in()
    {
        var map = MapParser.ParseXmlString("""
            <map proto="1.4.0"><name>Points</name><version>1.0</version><objective>None</objective>
              <teams><team id="red" color="red" max="8">Red</team></teams>
              <spawns><spawn team="red" region="at"/></spawns>
              <regions><point id="at">-2.5,35,10</point></regions>
            </map>
            """);

        var spawn = DeclaredPlaces.Of(map).Single(place => place.Kind == PieceKinds.Spawn);

        await Assert.That((spawn.Box.MinX, spawn.Box.MinY, spawn.Box.MinZ)).IsEqualTo((-3, 35, 10));
        await Assert.That((spawn.Box.LastX, spawn.Box.LastZ)).IsEqualTo((-3, 10));
    }
}
