using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>The item names against the block catalogue.</summary>
public sealed class GameItemsTests
{
    [Test]
    public async Task Every_item_that_is_a_block_is_a_block_of_the_catalogue()
    {
        var catalogued = PgmStudio.Minecraft.Palette.Blocks.All.Select(block => block.Id).ToHashSet();

        await Assert.That(GameItems.BlockIds.Where(id => !catalogued.Contains(id))).IsEmpty();
    }
}
