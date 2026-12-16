using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Minecraft.Tests;

public sealed class VoxelWorldTests
{
    [Test]
    public async Task A_recording_inside_another_answers_its_own_spans_and_the_outer_keeps_them()
    {
        var world = new VoxelWorld();
        world.BeginRecording();
        world.SetBlock(0, 5, 0, 1);
        world.BeginRecording();
        world.SetBlock(0, 9, 0, 1);
        world.SetBlock(3, 2, 3, 1);
        var inner = world.EndRecording();
        var outer = world.EndRecording();

        await Assert.That(inner[(0, 0)]).IsEqualTo((9, 9));
        await Assert.That(inner.ContainsKey((3, 3))).IsTrue();
        await Assert.That(outer[(0, 0)]).IsEqualTo((5, 9));
        await Assert.That(outer[(3, 3)]).IsEqualTo((2, 2));
    }
}
