using System.Text.Json;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>How long a block takes to break, and the hardness and tool each block states.</summary>
public sealed class DigTests
{
    [Test]
    [Arguments(Blocks.Obsidian, null, 0, 250)]
    [Arguments(Blocks.Obsidian, "stone_pickaxe", 1, 41.7)]
    [Arguments(Blocks.Obsidian, "iron_pickaxe", 1, 31.25)]
    [Arguments(Blocks.Obsidian, "diamond_pickaxe", 1, 7.5)]
    [Arguments(Blocks.EmeraldBlock, null, 0, 25)]
    [Arguments(Blocks.EmeraldBlock, "stone_pickaxe", 1, 4.2)]
    [Arguments(Blocks.EmeraldBlock, "iron_pickaxe", 1, 0.95)]
    [Arguments(Blocks.EmeraldBlock, "diamond_pickaxe", 1, 0.75)]
    [Arguments(Blocks.GoldBlock, null, 0, 15)]
    [Arguments(Blocks.GoldBlock, "stone_pickaxe", 1, 2.5)]
    [Arguments(Blocks.GoldBlock, "iron_pickaxe", 1, 0.6)]
    [Arguments(Blocks.GoldBlock, "diamond_pickaxe", 1, 0.45)]
    [Arguments(Blocks.Wool, "shears", 0, 0.25)]
    [Arguments(Blocks.Cobweb, "iron_sword", 0, 0.4)]
    [Arguments(Blocks.Stone, "gold_pickaxe", 0, 0.2)]
    public async Task A_block_takes_the_games_time(int block, string? item, int efficiency, double seconds)
    {
        var taken = Dig.Seconds(block, item is null ? null : Dig.ToolOf(item), efficiency);

        await Assert.That(Math.Abs(taken!.Value - seconds)).IsLessThan(0.051);
    }

    [Test]
    public async Task Every_block_of_the_catalogue_states_how_it_is_broken()
        => await Assert.That(Blocks.All.Select(block => block.Id).Where(id => !Blocks.StatesDigging(id)).Distinct()).IsEmpty();

    [Test]
    public async Task No_player_breaks_bedrock()
        => await Assert.That(Dig.Seconds(Blocks.Bedrock, Dig.ToolOf("diamond_pickaxe"), 5)).IsNull();

    [Test]
    public async Task An_item_that_mines_nothing_is_no_tool()
    {
        await Assert.That(Dig.ToolOf("golden apple")).IsNull();
        await Assert.That(Dig.ToolOf("bow")).IsNull();
    }

    /// <summary>The list against the <c>blocks.json</c> of minecraft-data for 1.8, which the repository does not
    /// hold: the test reads the folder <c>PGM_STUDIO_MINECRAFT_DATA</c> names and is skipped where none is named.</summary>
    [Test]
    public async Task Every_hardness_and_drop_tool_is_the_one_minecraft_data_states()
    {
        if (Environment.GetEnvironmentVariable("PGM_STUDIO_MINECRAFT_DATA") is not { Length: > 0 } folder)
            Skip.Test("PGM_STUDIO_MINECRAFT_DATA names no folder");
        using var file = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(Environment.GetEnvironmentVariable("PGM_STUDIO_MINECRAFT_DATA")!, "blocks.json")));

        var differing = new List<string>();
        foreach (var block in file.RootElement.EnumerateArray())
        {
            var id = block.GetProperty("id").GetInt32();
            var digging = Blocks.DiggingOf(id);
            var liquid = Blocks.Is(id, BlockTag.Liquid);
            var hardness = block.TryGetProperty("hardness", out var stated) && stated.ValueKind == JsonValueKind.Number
                && stated.GetDouble() >= 0 && !liquid ? stated.GetDouble() : (double?)null;
            if (digging.Hardness != hardness) differing.Add($"{id} hardness {digging.Hardness} for {hardness}");
            var asks = block.TryGetProperty("harvestTools", out _);
            if (asks != (digging.DropsFrom is not null)) differing.Add($"{id} asks a tool: {digging.DropsFrom} for {asks}");
        }

        await Assert.That(differing).IsEmpty();
    }
}
