using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>
/// The one classification every analysis pass composes from. What is gated here is the part every pass has to agree on:
/// which blocks stand on the ground, which of those a pass
/// reading a build may look through, and which fill their cube.
/// </summary>
public sealed class BlockTagTests
{
    [Test]
    public async Task A_block_plays_at_most_one_part_on_the_ground()
    {
        BlockTag[] parts = [BlockTag.Liquid, BlockTag.Tree, BlockTag.Growing, BlockTag.Placed];
        for (var id = 0; id < Blocks.IdCount; id++)
            await Assert.That(parts.Count(part => Blocks.Is(id, part))).IsLessThanOrEqualTo(1).Because($"block {id}");
    }

    [Test]
    public async Task Air_and_liquid_are_not_things_standing_on_the_ground()
    {
        foreach (var id in new[] { 0, 8, 9, 10, 11 })
        {
            await Assert.That(Blocks.Is(id, BlockTag.OnGround)).IsFalse();
            await Assert.That(Blocks.Is(id, BlockTag.SeenThrough)).IsFalse();
        }
    }

    [Test]
    public async Task A_log_is_a_tree_to_the_ground_and_a_post_to_a_build()
    {
        // The distinction a per-render list would carry by accident and never state: a pass reading the
        // ground steps past a trunk with the rest of its tree, and a pass reading the shape of a build must see
        // it, because the corner posts of a house are logs.
        foreach (var log in new[] { 17, 162 })
        {
            await Assert.That(Blocks.Is(log, BlockTag.Log)).IsTrue();
            await Assert.That(Blocks.Is(log, BlockTag.OnGround)).IsTrue();
            await Assert.That(Blocks.Is(log, BlockTag.SeenThrough)).IsFalse();
        }
        foreach (var leaf in new[] { 18, 161 })
        {
            await Assert.That(Blocks.Is(leaf, BlockTag.Leaves)).IsTrue();
            await Assert.That(Blocks.Is(leaf, BlockTag.OnGround)).IsTrue();
            await Assert.That(Blocks.Is(leaf, BlockTag.SeenThrough)).IsTrue();
        }
    }

    [Test]
    public async Task The_blocks_that_were_in_no_list_at_all_now_have_a_role()
    {
        // These fifteen were in none of the eight lists, so every pass that met one read it as terrain — which
        // is exactly why mob heads and daylight sensors were reported as ground.
        foreach (var id in new[] { 81, 113, 116, 117, 122, 140, 144, 145, 151, 176, 177, 178, 52, 171, 27 })
            await Assert.That(Blocks.Is(id, BlockTag.OnGround)).IsTrue();
    }

    [Test]
    public async Task Fullness_is_shape_and_not_role()
    {
        // A dropper is placed and fills its cube; a stone slab is a material and does not. Neither answer can be
        // read off the other, which is the whole reason fullness is its own question.
        await Assert.That(Blocks.Is(158, BlockTag.Placed)).IsTrue();
        await Assert.That(Blocks.Is(158, BlockTag.Full)).IsTrue();
        await Assert.That(Blocks.Is(44, BlockTag.OnGround)).IsFalse();
        await Assert.That(Blocks.Is(44, BlockTag.Full)).IsFalse();
    }

    [Test]
    public async Task A_double_slab_is_whole_where_its_single_is_not()
    {
        foreach (var (whole, half) in new[] { (43, 44), (125, 126), (181, 182) })
        {
            await Assert.That(Blocks.Is(whole, BlockTag.Full)).IsTrue();
            await Assert.That(Blocks.Is(half, BlockTag.Full)).IsFalse();
        }
    }

    [Test]
    public async Task Nothing_that_grows_fills_its_cube()
    {
        for (var id = 0; id < 256; id++)
            if (Blocks.Is(id, BlockTag.Growing))
                await Assert.That(Blocks.Is(id, BlockTag.Full)).IsFalse();
    }

    [Test]
    public async Task Every_stair_and_pane_is_partial()
    {
        foreach (var id in new[] { 53, 67, 108, 109, 114, 128, 134, 135, 136, 156, 163, 164, 180, 102, 160 })
            await Assert.That(Blocks.Is(id, BlockTag.Full)).IsFalse();
    }

    [Test]
    public async Task A_flower_is_walked_through_and_a_fence_is_not()
    {
        // Both stand on the ground and only one is in the way, which is why the headroom read cannot use
        // StandsOnGround.
        foreach (var id in new[] { 37, 38, 31, 6, 106, 50, 171, 78, 66, 63, 70, 30 })
            await Assert.That(Blocks.Is(id, BlockTag.Passed)).IsTrue().Because($"block {id}");
        foreach (var id in new[] { 85, 139, 101, 54, 145, 118, 81, 96, 167, 23, 52 })
        {
            await Assert.That(Blocks.Is(id, BlockTag.OnGround)).IsTrue().Because($"block {id} is decoration");
            await Assert.That(Blocks.Is(id, BlockTag.Passed)).IsFalse().Because($"block {id} stops a player");
        }
    }

    [Test]
    public async Task A_ladder_is_climbed_and_a_door_is_opened_and_both_are_walked_through()
    {
        foreach (var id in new[] { 65, 106 })
        {
            await Assert.That(Blocks.Is(id, BlockTag.Climbable)).IsTrue().Because($"block {id}");
            await Assert.That(Blocks.Is(id, BlockTag.Passed)).IsTrue().Because($"block {id}");
        }
        foreach (var id in new[] { 64, 71, 193, 197, 107, 183, 187 })
        {
            await Assert.That(Blocks.Is(id, BlockTag.Openable)).IsTrue().Because($"block {id}");
            await Assert.That(Blocks.Is(id, BlockTag.Passed)).IsTrue().Because($"block {id}");
        }
        // A trapdoor is as often a floor as a hatch, so it is neither.
        foreach (var id in new[] { 96, 167 })
            await Assert.That(Blocks.Is(id, BlockTag.Openable) || Blocks.Is(id, BlockTag.Climbable)).IsFalse();
    }

    [Test]
    public async Task The_eye_passes_glass_bars_webs_plants_and_water()
    {
        foreach (var id in new[] { 0, 8, 9, 20, 95, 102, 160, 101, 30, 31, 38, 175, 50, 85, 171 })
            await Assert.That(Blocks.Is(id, BlockTag.StopsSight)).IsFalse();
    }

    [Test]
    public async Task Leaves_logs_lava_doors_and_full_blocks_stop_the_eye()
    {
        foreach (var id in new[] { 1, 2, 3, 5, 17, 18, 161, 10, 11, 64, 96, 23, 44, 53 })
            await Assert.That(Blocks.Is(id, BlockTag.StopsSight)).IsTrue();
    }
}
