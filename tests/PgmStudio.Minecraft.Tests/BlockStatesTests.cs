using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>An id and its data named as the game's state files name them.</summary>
public class BlockStatesTests
{
    [Test]
    [Arguments(Blocks.Wool, 14, "red_wool")]
    [Arguments(Blocks.Wool, 8, "silver_wool")]
    [Arguments(Blocks.StainedGlassPane, 0, "white_stained_glass_pane")]
    [Arguments(Blocks.StainedClay, 11, "blue_stained_hardened_clay")]
    [Arguments(Blocks.Planks, 5, "dark_oak_planks")]
    [Arguments(Blocks.Leaves2, 1, "dark_oak_leaves")]
    [Arguments(Blocks.QuartzBlock, 0, "quartz_block")]
    [Arguments(Blocks.QuartzBlock, 3, "quartz_column")]
    [Arguments(Blocks.QuartzBlock, 9, "quartz_block")]
    public async Task A_block_names_the_state_file_of_its_kind(int id, int data, string name)
    {
        await Assert.That(BlockStates.Of(id, data)!.Name).IsEqualTo(name);
    }

    [Test]
    [Arguments(Blocks.Log, 4, "axis=x")]
    [Arguments(Blocks.Log, 12, "axis=none")]
    [Arguments(Blocks.HayBale, 12, "axis=y")]
    [Arguments(Blocks.QuartzBlock, 4, "axis=z")]
    [Arguments(Blocks.StoneSlab, 8, "half=top")]
    [Arguments(Blocks.Torch, 5, "facing=up")]
    [Arguments(Blocks.Stone, 0, "normal")]
    public async Task The_data_gives_the_key_of_the_state(int id, int data, string key)
    {
        await Assert.That(BlockStates.Of(id, data)!.Key).IsEqualTo(key);
    }

    [Test]
    public async Task What_the_neighbours_decide_replaces_what_the_data_gave()
    {
        var stair = BlockStates.Of(Blocks.OakStairs, 0, new Dictionary<string, string> { ["shape"] = "outer_left" })!;

        await Assert.That(stair.Key).IsEqualTo("facing=east,half=bottom,shape=outer_left");
    }

    [Test]
    public async Task A_stem_turned_to_its_fruit_states_no_age()
    {
        var stem = BlockStates.Of(Blocks.PumpkinStem, 7, new Dictionary<string, string> { ["facing"] = "west" })!;

        await Assert.That(stem.Key).IsEqualTo("facing=west");
    }

    [Test]
    public async Task A_property_with_no_value_is_written_as_its_name_alone()
    {
        var key = GameState.KeyOf(new Dictionary<string, string> { ["all"] = "" });

        await Assert.That(key).IsEqualTo("all");
    }

    [Test]
    public async Task A_double_plant_half_takes_the_kind_of_the_plant()
    {
        var upper = BlockStates.Of(Blocks.DoublePlant, 8 | 4)!;

        await Assert.That(upper.Name).IsEqualTo("double_rose");
        await Assert.That(upper.Key).IsEqualTo("half=upper");
    }

    [Test]
    public async Task A_block_with_no_state_file_has_no_state()
    {
        await Assert.That(BlockStates.Of(Blocks.EndPortal, 0)).IsNull();
    }
}
