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

    [Test]
    public async Task A_copy_with_changed_blocks_leaves_the_world_it_came_from_as_it_was()
    {
        var world = new VoxelWorld();
        world.SetBlock(1, 5, 1, 1, 3);
        world.SetBlock(2, 5, 2, 17, 1);
        world.SetBlock(1, 40, 1, 24);
        world.SetBlock(40, 5, 1, 35, 14);

        var copy = world.With([((1, 5, 1), 4, 0), ((3, 90, 3), 5, 2), ((80, 5, 80), 6, 0)]);

        await Assert.That((copy.GetBlock(1, 5, 1), copy.GetBlock(3, 90, 3), copy.GetBlock(80, 5, 80))).IsEqualTo(((4, 0), (5, 2), (6, 0)));
        await Assert.That((world.GetBlock(1, 5, 1), world.GetBlock(3, 90, 3), world.GetBlock(80, 5, 80))).IsEqualTo(((1, 3), (0, 0), (0, 0)));
        await Assert.That(world.Chunks.Count).IsEqualTo(2);
        foreach (var (x, y, z) in new[] { (2, 5, 2), (1, 40, 1), (40, 5, 1) })
            await Assert.That(copy.GetBlock(x, y, z)).IsEqualTo(world.GetBlock(x, y, z)).Because($"nothing was set at ({x}, {y}, {z})");
    }
}
