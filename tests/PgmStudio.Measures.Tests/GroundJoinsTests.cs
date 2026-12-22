using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class GroundJoinsTests
{
    [Test]
    public async Task A_column_with_a_thing_on_it_is_no_ground_and_makes_no_lip()
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 9, 9, 0, 9);
        record.LayRect(4, 4, 5, 5, 10, 14, new PieceId(PieceKinds.House, "hut", 0));
        record.LayRect(0, 0, 0, 9, 10, 14, new PieceId(PieceKinds.Shape, "pad", 0));
        var surface = Enumerable.Range(0, 100).ToDictionary(at => (at % 10, at / 10),
            at => at % 10 == 0 || (at % 10 is 4 or 5 && at / 10 is 4 or 5) ? 15 : 10);

        var ground = GroundJoins.Ground(surface, record);

        await Assert.That(ground.Count).IsEqualTo(96);
        await Assert.That(GroundJoins.Lips(ground).All(lip => lip is { Key.X: 0, Value: 5 })).IsTrue();
        await Assert.That(GroundJoins.Lips(ground).Count).IsEqualTo(10);
    }
}
