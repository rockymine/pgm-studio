using System.Numerics;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>The catalogue is the whole of Java 1.8, each block once, and every reading of it lands on a stated entry.</summary>
public sealed class BlockCatalogueTests
{
    private const int LastId = 197;

    [Test]
    public async Task Every_id_of_the_version_is_listed_and_none_beyond_it() =>
        await Assert.That(Blocks.All.Select(block => block.Id).Distinct())
            .IsEquivalentTo(Enumerable.Range(0, LastId + 1));

    [Test]
    public async Task A_block_is_listed_once_under_a_name_of_its_own()
    {
        await Assert.That(Blocks.All.DistinctBy(block => (block.Id, block.Data)).Count()).IsEqualTo(Blocks.All.Count);
        await Assert.That(Blocks.All.DistinctBy(block => block.Name).Count()).IsEqualTo(Blocks.All.Count);
        foreach (var block in Blocks.All) await Assert.That(Blocks.Named(block.Name)).IsSameReferenceAs(block);
    }

    [Test]
    public async Task Each_id_has_one_Bukkit_name_and_the_name_leads_back_to_it()
    {
        foreach (var kinds in Blocks.All.GroupBy(block => block.Material))
        {
            await Assert.That(kinds.Select(block => block.Id).Distinct().Count()).IsEqualTo(1).Because(kinds.Key);
            await Assert.That(Blocks.IdOf(kinds.Key)).IsEqualTo(kinds.First().Id);
        }
    }

    [Test]
    public async Task A_listed_data_value_answers_its_own_entry()
    {
        foreach (var block in Blocks.All)
            await Assert.That(Blocks.At(block.Id, block.Data)).IsSameReferenceAs(block).Because(block.Name);
    }

    [Test]
    public async Task Every_data_value_answers_an_entry_of_its_id()
    {
        for (var id = 0; id <= LastId; id++)
            for (var data = -1; data < 16; data++)
                await Assert.That(Blocks.At(id, data)?.Id).IsEqualTo(id).Because($"{id}:{data}");
    }

    [Test]
    public async Task An_id_outside_the_version_is_a_full_block_with_no_entry()
    {
        await Assert.That(Blocks.At(LastId + 1, 0)).IsNull();
        await Assert.That(Blocks.Is(LastId + 1, BlockTag.Full)).IsTrue();
        await Assert.That(Blocks.Is(LastId + 1, BlockTag.Placed)).IsFalse();
    }

    [Test]
    public async Task Every_grouping_holds_a_block()
    {
        foreach (var tag in Enum.GetValues<BlockTag>().Where(tag => BitOperations.IsPow2((int)tag)))
            await Assert.That(Blocks.All.Any(block => block.Tags.HasFlag(tag))).IsTrue().Because($"{tag}");
    }

    [Test]
    public async Task Every_meaning_of_data_is_stated_by_a_block()
    {
        foreach (var meaning in Enum.GetValues<DataMeaning>())
            await Assert.That(Blocks.All.Any(block => block.Meaning == meaning)).IsTrue().Because($"{meaning}");
    }

    [Test]
    public async Task Podzol_surfaces_ground_and_the_dirt_beside_it_does_not()
    {
        await Assert.That(Blocks.Is(Blocks.Dirt, 2, BlockTag.Surfacing)).IsTrue();
        await Assert.That(Blocks.Is(Blocks.Dirt, 0, BlockTag.Surfacing)).IsFalse();
        await Assert.That(Blocks.Is(Blocks.Dirt, BlockTag.Surfacing)).IsFalse();
    }
}
