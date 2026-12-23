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

    [Test]
    public async Task The_highest_differing_course_counts_a_changed_data_value_and_passes_blocks_that_agree()
    {
        var before = new VoxelWorld();
        var after = new VoxelWorld();
        foreach (var world in new[] { before, after }) world.SetBlock(0, 9, 0, 1);
        before.SetBlock(0, 5, 0, 35, 14);
        after.SetBlock(0, 5, 0, 35, 11);
        after.SetBlock(0, 2, 0, 1);

        await Assert.That(before.HighestDiffering(after, 0, 0)).IsEqualTo(5);
        await Assert.That(before.HighestDiffering(after, 1, 0)).IsNull();
    }
}
