namespace PgmStudio.Geom.Tests;

public sealed class BlockStepTests
{
    [Test]
    public async Task The_steps_across_faces_and_corners_reach_every_block_round_one_once()
    {
        var round = BlockStep.Faces.Concat(BlockStep.Corners).Select(step => step.From((5, 6, 7))).ToList();

        await Assert.That(BlockStep.Faces.Count).IsEqualTo(6);
        await Assert.That(BlockStep.Faces.All(step => Math.Abs(step.X) + Math.Abs(step.Y) + Math.Abs(step.Z) == 1)).IsTrue();
        await Assert.That(round).IsEquivalentTo(new BlockCuboid(4, 5, 6, 7, 8, 9).Blocks().Where(block => block != (5, 6, 7)).Select(block => (BlockPlace)block));
    }
}
