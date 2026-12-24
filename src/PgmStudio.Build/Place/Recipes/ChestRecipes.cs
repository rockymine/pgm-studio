using fNbt;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What every built chest is laid from, opening to the north, and the item stacks it holds.</summary>
public static class ChestRecipes
{
    /// <summary>One chest holding <paramref name="items"/>, as the part called <paramref name="part"/>.</summary>
    public static Stamp Chest(IReadOnlyList<ChestItem> items, string part = StampParts.Chest) =>
        new([new StampPart(part, [new LaidBlock(0, 0, 0, Blocks.Chest, BlockGeometry.Fronting(Side.North))], [Chest(0, 0, 0, Contents(items))])]);

    /// <summary>A chest with its items, and the cleared air over it where its lid is asked for.</summary>
    public static Stamp Build(ChestSettings chest) =>
        chest.Lid ? new([.. Chest(chest.Items).Parts, StampPart.Of(StampParts.Lid, [(0, 1, 0)], Blocks.Air)]) : Chest(chest.Items, chest.OnGround ? StampParts.Foot : StampParts.Chest);

    /// <summary>A wool's pad, with a stack of two chests set in at each of its places.</summary>
    public static Stamp WoolSpawn(WoolSpawnSettings wool)
    {
        var stack = new Stamp([new StampInStamp(StampParts.Lower, Chest(wool.Lower), default, 0), new StampInStamp(StampParts.Upper, Chest(wool.Upper), default, 1)]);
        return new Stamp([.. StructureRecipes.Pad(wool.Pad, null).Parts, .. wool.Chests.Select(at => new StampInStamp(StampParts.Chest, stack, at, 1))]);
    }

    /// <summary>A chest's stated stacks in the slots they name, the rest in the free slots in order.</summary>
    public static IEnumerable<(int Slot, NbtCompound Item)> Contents(IReadOnlyList<ChestItem> items)
    {
        var taken = items.Where(item => item.Slot is not null).Select(item => item.Slot!.Value).ToHashSet();
        var next = 0;
        foreach (var item in items)
        {
            var slot = item.Slot ?? NextFree();
            var id = item.Item.Contains(':') ? item.Item : $"minecraft:{item.Item}";
            var enchanted = item.Enchantments.Select(enchantment => (Enchantments.IdOf(enchantment.Name)!.Value, enchantment.Level)).ToArray();
            yield return (slot, enchanted.Length > 0
                ? Enchanted(id, item.Count, item.Damage, enchanted)
                : Item(id, item.Count, item.Damage));
        }

        int NextFree()
        {
            while (taken.Contains(next)) next++;
            taken.Add(next);
            return next;
        }
    }

    /// <summary>An item stack for a chest slot: string <paramref name="id"/> (e.g. <c>minecraft:planks</c>),
    /// stack <paramref name="count"/>, metadata <paramref name="damage"/>, optional <c>tag</c> compound.</summary>
    public static NbtCompound Item(string id, int count, int damage = 0, NbtCompound? tag = null)
    {
        var item = new NbtCompound
        {
            new NbtString("id", id),
            new NbtByte("Count", (byte)count),
            new NbtShort("Damage", (short)damage),
        };
        if (tag is not null) item.Add(tag);
        return item;
    }

    /// <summary>An item stack carrying an <c>ench</c> list — the given <c>(enchantId, level)</c> pairs (e.g.
    /// Efficiency = 32, Power = 48, Infinity = 51). The base game reads levels above the vanilla cap fine.</summary>
    public static NbtCompound Enchanted(string id, int count, int damage, params (int Id, int Level)[] enchants)
    {
        var ench = new NbtList("ench", NbtTagType.Compound);
        foreach (var (eid, lvl) in enchants)
            ench.Add(new NbtCompound { new NbtShort("id", (short)eid), new NbtShort("lvl", (short)lvl) });
        return Item(id, count, damage, new NbtCompound("tag") { ench });
    }

    /// <summary>A <c>Chest</c> tile entity at <paramref name="x"/>/<paramref name="y"/>/<paramref name="z"/>
    /// holding the given <c>(slot, item)</c> stacks.</summary>
    public static NbtCompound Chest(int x, int y, int z, IEnumerable<(int Slot, NbtCompound Item)> items)
    {
        var list = new NbtList("Items", NbtTagType.Compound);
        foreach (var (slot, item) in items)
        {
            item.Add(new NbtByte("Slot", (byte)slot));
            list.Add(item);
        }
        return new NbtCompound
        {
            new NbtString("id", "Chest"),
            new NbtInt("x", x),
            new NbtInt("y", y),
            new NbtInt("z", z),
            list,
        };
    }
}
