using PgmStudio.Vocabulary;
using PgmStudio.Intent;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Chests;
using fNbt;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;

namespace PgmStudio.Build.Tests;

/// <summary>
/// A chest's stated stacks as the slots they fill, and an enchantment named the way PGM names it.
/// </summary>
public sealed class ChestRecipesTests
{
    [Test]
    public async Task A_stack_stating_a_slot_takes_it_and_the_rest_fill_the_free_slots_in_order()
    {
        var contents = BlockTiles.Stacks(
        [
            new ChestItem { Item = "arrow", Count = 32 },
            new ChestItem { Item = "minecraft:bow", Slot = 0, Enchantments = [new Enchantment("power")] },
            new ChestItem { Item = "golden_apple", Count = 2, Slot = 4 },
            new ChestItem { Item = "stone", Count = 16 },
        ]).ToList();

        await Assert.That(contents.Select(stack => stack.Slot)).IsEquivalentTo([1, 0, 4, 2]);
        await Assert.That(contents[0].Item.Get<NbtString>("id")!.Value).IsEqualTo("minecraft:arrow");
        await Assert.That(contents[0].Item.Get<NbtByte>("Count")!.Value).IsEqualTo((byte)32);
        var enchantment = contents[1].Item.Get<NbtCompound>("tag")!.Get<NbtList>("ench")!.OfType<NbtCompound>().Single();
        await Assert.That(enchantment.Get<NbtShort>("id")!.Value).IsEqualTo((short)48);
        await Assert.That(enchantment.Get<NbtShort>("lvl")!.Value).IsEqualTo((short)1);
    }
}
