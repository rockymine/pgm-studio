namespace PgmStudio.Geom.Tests;

public sealed class LineOfBlocksTests
{
    [Test]
    public async Task A_line_passes_every_block_from_the_one_after_its_start_to_the_one_holding_its_end()
    {
        var level = new Vec3(0.5, 4.5, 0.5).BlocksTo(new Vec3(3.5, 4.5, 0.5));
        await Assert.That(level).IsEquivalentTo(new BlockPlace[] { new(1, 4, 0), new(2, 4, 0), new(3, 4, 0) });

        var slanted = new Vec3(0.5, 4.5, 0.5).BlocksTo(new Vec3(-1.5, 5.5, 2.75)).Prepend(new BlockPlace(0, 4, 0)).ToList();
        await Assert.That(slanted[^1]).IsEqualTo(new BlockPlace(-2, 5, 2));
        await Assert.That(slanted.Zip(slanted.Skip(1)).All(pair => BlockStep.Faces.Any(face => face.From(pair.First) == pair.Second))).IsTrue();
    }

    [Test]
    public async Task A_line_inside_one_block_passes_no_other() =>
        await Assert.That(new Vec3(0.2, 4.1, 0.2).BlocksTo(new Vec3(0.8, 4.9, 0.8))).IsEmpty();

    [Test]
    public async Task The_middle_of_a_volume_and_of_a_column_lie_between_their_edges()
    {
        await Assert.That(BlockCuboid.FromLast(0, 10, -3, 4, 11, -3).Middle()).IsEqualTo(new Vec3(2.5, 11, -2.5));
        await Assert.That(new Column(-1, 3).At(7.62)).IsEqualTo(new Vec3(-0.5, 7.62, 3.5));
    }
}
