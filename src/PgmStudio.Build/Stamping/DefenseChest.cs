using PgmStudio.Build.Dressing;
using PgmStudio.World;
using PgmStudio.Geom;
using fNbt;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Stamping;

/// <summary>The defence chest: a full 27-slot supply of building material and the tools to place it, with air over it.</summary>
public static class DefenseChest
{
    // A chest slot is loaded to a half-stack, the map's chosen ration; 27 half-stacks (plus the two pickaxes,
    // one to a slot) is exactly a full single chest.
    private const int PerSlot = 32;
    private const int EnchEfficiency = 32;   // 1.8 Efficiency enchantment id

    private const int DarkOakPlanks = 5;     // minecraft:planks damage — dark oak
    private const int SprucePlanks = 1;      // minecraft:planks damage — spruce

    /// <summary>A chest with the default loadout at its frame's origin, fronting <paramref name="facing"/>, and air over it.</summary>
    public static Stamp Chest(Side facing) =>
        new([
            new StampPart(ChestPart, [new(0, 0, 0, Blocks.Chest, BlockGeometry.Fronting(facing))], [ChestBuilder.Chest(0, 0, 0, Contents())]),
            new StampPart(LidPart, [new(0, 1, 0, Blocks.Air, 0)]),
        ]);

    /// <summary>The part name of a chest.</summary>
    public const string ChestPart = "chest";

    /// <summary>The part name of the air over a chest.</summary>
    public const string LidPart = "lid";

    /// <summary>The 27-slot loadout, assigned to slots in order: dark-oak and spruce planks and crafting tables
    /// to build with, end stone and a redstone block to reinforce, and two Efficiency II iron pickaxes.</summary>
    public static IEnumerable<(int Slot, NbtCompound Item)> Contents()
    {
        var items = new List<NbtCompound>();
        items.AddRange(ChestBuilder.Stacks(384, PerSlot, count => ChestBuilder.Item("minecraft:planks", count, DarkOakPlanks)));
        items.AddRange(ChestBuilder.Stacks(224, PerSlot, count => ChestBuilder.Item("minecraft:planks", count, SprucePlanks)));
        items.AddRange(ChestBuilder.Stacks(128, PerSlot, count => ChestBuilder.Item("minecraft:crafting_table", count)));
        items.AddRange(ChestBuilder.Stacks(32, PerSlot, count => ChestBuilder.Item("minecraft:end_stone", count)));
        items.AddRange(ChestBuilder.Stacks(32, PerSlot, count => ChestBuilder.Item("minecraft:redstone_block", count)));
        items.Add(ChestBuilder.Enchanted("minecraft:iron_pickaxe", 1, 0, (EnchEfficiency, 2)));
        items.Add(ChestBuilder.Enchanted("minecraft:iron_pickaxe", 1, 0, (EnchEfficiency, 2)));
        return items.Select((item, slot) => (slot, item));
    }
}
