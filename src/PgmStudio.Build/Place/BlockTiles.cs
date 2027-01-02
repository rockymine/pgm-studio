using System.Text;
using System.Text.Json;
using fNbt;
using PgmStudio.Geom;
using PgmStudio.Build.Recipes.Signs;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The tile entity of each block that holds something, at the block's own place.</summary>
public static class BlockTiles
{
    /// <summary>The colour word of a team's land, left in a tile until the map states its teams.</summary>
    public const string Team = "team";

    /// <summary>A banner's dye number while its colour is <see cref="Team"/>.</summary>
    public const int TeamDye = -1;

    private const string EmptyLine = "{\"text\":\"\"}";

    /// <summary>Whether a block of this id holds something a tile entity says.</summary>
    public static bool Holds(int id) => id is Blocks.StandingSign or Blocks.WallSign or Blocks.Chest or Blocks.TrappedChest
        or Blocks.StandingBanner or Blocks.WallBanner or Blocks.MobHead;

    /// <summary>The tile entity <paramref name="contents"/> say of a block of <paramref name="id"/>.</summary>
    public static NbtCompound Of(BlockContents contents, int x, int y, int z, int id) => id switch
    {
        Blocks.StandingSign or Blocks.WallSign => Sign(x, y, z, contents.Lines ?? []),
        Blocks.Chest or Blocks.TrappedChest => Chest(x, y, z, Stacks(contents.Items ?? [])),
        Blocks.StandingBanner or Blocks.WallBanner => Banner(x, y, z, contents.Color, contents.Patterns ?? []),
        Blocks.MobHead => Skull(x, y, z, contents.Head!, contents.Turn ?? 0),
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "the block holds nothing"),
    };

    /// <summary>A sign with up to four lines, extras ignored and missing ones blank.</summary>
    public static NbtCompound Sign(int x, int y, int z, IReadOnlyList<SignLine> lines)
    {
        var sign = Tile("Sign", x, y, z);
        for (var i = 0; i < 4; i++)
            sign.Add(new NbtString($"Text{i + 1}", i < lines.Count ? LineJson(lines[i]) : EmptyLine));
        return sign;
    }

    /// <summary>One line as a 1.8 JSON text component.</summary>
    public static string LineJson(SignLine line)
    {
        var obj = new Dictionary<string, object> { ["text"] = line.Text };
        if (line.Color is not null) obj["color"] = line.Color == Team ? Team : line.Color.Replace(' ', '_');
        if (line.Bold) obj["bold"] = true;
        if (line.Italic) obj["italic"] = true;
        return JsonSerializer.Serialize(obj);
    }

    /// <summary>A banner of <paramref name="color"/>, white where it states none, under its patterns.</summary>
    public static NbtCompound Banner(int x, int y, int z, string? color, IReadOnlyList<BannerPattern> patterns)
    {
        var banner = Tile("Banner", x, y, z);
        banner.Add(new NbtInt("Base", DyeOf(color ?? "white")));
        var list = new NbtList("Patterns", NbtTagType.Compound);
        foreach (var pattern in patterns)
            list.Add(new NbtCompound { new NbtString("Pattern", pattern.Pattern), new NbtInt("Color", DyeOf(pattern.Color)) });
        banner.Add(list);
        return banner;
    }

    private static int DyeOf(string color) => color == Team ? TeamDye : WoolColors.DyeDamageOf(color);

    /// <summary>A player's head showing the picture <paramref name="hash"/>, looking <paramref name="turn"/>
    /// degrees clockwise from north.</summary>
    public static NbtCompound Skull(int x, int y, int z, string hash, double turn)
    {
        var skull = Tile("Skull", x, y, z);
        skull.Add(new NbtByte("SkullType", 3));
        skull.Add(new NbtByte("Rot", (byte)((int)Math.Round(turn / 22.5) % 16)));
        skull.Add(Owner("Owner", hash));
        return skull;
    }

    private static NbtCompound Owner(string name, string hash)
    {
        var texture = $"{{\"textures\":{{\"SKIN\":{{\"url\":\"http://textures.minecraft.net/texture/{hash}\"}}}}}}";
        return new NbtCompound(name)
        {
            new NbtString("Id", IdOfPicture(hash)),
            new NbtCompound("Properties")
            {
                new NbtList("textures", NbtTagType.Compound)
                {
                    new NbtCompound { new NbtString("Value", Convert.ToBase64String(Encoding.UTF8.GetBytes(texture))) },
                },
            },
        };
    }

    private static string IdOfPicture(string hash)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(hash));
        return new Guid(bytes.AsSpan(0, 16)).ToString();
    }

    /// <summary>A chest holding the given stacks in their slots.</summary>
    public static NbtCompound Chest(int x, int y, int z, IEnumerable<(int Slot, NbtCompound Item)> items)
    {
        var list = new NbtList("Items", NbtTagType.Compound);
        foreach (var (slot, item) in items)
        {
            item.Add(new NbtByte("Slot", (byte)slot));
            list.Add(item);
        }
        var chest = Tile("Chest", x, y, z);
        chest.Add(list);
        return chest;
    }

    /// <summary>A chest's stated stacks in the slots they name, the rest in the free slots in order.</summary>
    public static IEnumerable<(int Slot, NbtCompound Item)> Stacks(IReadOnlyList<ChestItem> items)
    {
        var taken = items.Where(item => item.Slot is not null).Select(item => item.Slot!.Value).ToHashSet();
        var next = 0;
        foreach (var item in items)
        {
            var slot = item.Slot ?? NextFree();
            yield return (slot, Stack(item));
        }

        int NextFree()
        {
            while (taken.Contains(next)) next++;
            taken.Add(next);
            return next;
        }
    }

    private const string PlayerHead = "skull";

    private const int PlayerSkull = 3;

    /// <summary>A stated stack as the game keeps it, with its enchantments, dye and head.</summary>
    public static NbtCompound Stack(ChestItem item)
    {
        var id = item.Item.Contains(':') ? item.Item : $"minecraft:{item.Item}";
        var enchanted = item.Enchantments.Select(enchantment => (Enchantments.IdOf(enchantment.Name)!.Value, enchantment.Level)).ToArray();
        var damage = item.Head is not null && GameItems.Bare(item.Item) == PlayerHead ? PlayerSkull : item.Damage;
        var stack = enchanted.Length > 0 ? Enchanted(id, item.Count, damage, enchanted) : Item(id, item.Count, damage);
        if (item.Color is null && item.Head is null) return stack;
        var tag = stack.Get<NbtCompound>("tag");
        if (tag is null) stack.Add(tag = new NbtCompound("tag"));
        if (item.Color is { } color)
            tag.Add(new NbtCompound("display") { new NbtInt("color", color == Team ? TeamDye : Rgb(color)) });
        if (item.Head is { } head) tag.Add(Owner("SkullOwner", head));
        return stack;
    }

    private static int Rgb(string hex) => Convert.ToInt32(hex.TrimStart('#'), 16);

    /// <summary>Whether a stack's leather still says <see cref="Team"/> for its dye.</summary>
    public static bool SaysTeamDye(NbtCompound stack) => stack.Get<NbtCompound>("tag")?.Get<NbtCompound>("display")?.Get<NbtInt>("color")?.Value == TeamDye;

    /// <summary>Dyes a stack that says <see cref="Team"/> in the colour of the wool <paramref name="dye"/>.</summary>
    public static void Dye(NbtCompound stack, string dye)
    {
        if (SaysTeamDye(stack)) stack.Get<NbtCompound>("tag")!.Get<NbtCompound>("display")!.Get<NbtInt>("color")!.Value = Rgb(WoolColors.Swatch[dye]);
    }

    /// <summary>A stack for a chest slot, with its <c>tag</c> compound where it has one.</summary>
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

    /// <summary>A stack that carries enchantments, each an id and a level.</summary>
    public static NbtCompound Enchanted(string id, int count, int damage, params (int Id, int Level)[] enchants)
    {
        var ench = new NbtList("ench", NbtTagType.Compound);
        foreach (var (eid, lvl) in enchants)
            ench.Add(new NbtCompound { new NbtShort("id", (short)eid), new NbtShort("lvl", (short)lvl) });
        return Item(id, count, damage, new NbtCompound("tag") { ench });
    }

    /// <summary>The place a tile names.</summary>
    public static BlockPlace PlaceOf(NbtCompound tile) =>
        (tile.Get<NbtInt>("x")!.Value, tile.Get<NbtInt>("y")!.Value, tile.Get<NbtInt>("z")!.Value);

    private const string TeamText = ",\"color\":\"team\"";

    /// <summary>Whether a tile still says <see cref="Team"/> for a colour.</summary>
    public static bool SaysTeam(NbtCompound tile) =>
        tile.Get<NbtInt>("Base")?.Value == TeamDye
        || tile.Get<NbtList>("Patterns")?.Cast<NbtCompound>().Any(pattern => pattern.Get<NbtInt>("Color")?.Value == TeamDye) == true
        || Lines(tile).Any(line => line.Value.Contains(TeamText))
        || Stored(tile).Any(SaysTeamDye);

    /// <summary>Colours what says <see cref="Team"/> by the wool at <paramref name="damage"/>.</summary>
    /// <param name="tile">The tile to colour.</param>
    /// <param name="damage">The wool colour, or -1 for white cloth and uncoloured text.</param>
    public static void Colour(NbtCompound tile, int damage)
    {
        var dye = damage < 0 ? "white" : WoolColors.AtDamage(damage)!;
        foreach (var number in Dyes(tile))
            if (number.Value == TeamDye) number.Value = WoolColors.DyeDamageOf(dye);
        var chat = damage < 0 ? "" : $",\"color\":\"{SignRecipe.ChatColor(dye)}\"";
        foreach (var line in Lines(tile)) line.Value = line.Value.Replace(TeamText, chat);
        foreach (var stack in Stored(tile)) Dye(stack, dye);
    }

    private static IEnumerable<NbtCompound> Stored(NbtCompound tile) => tile.Get<NbtList>("Items")?.Cast<NbtCompound>() ?? [];

    private static IEnumerable<NbtInt> Dyes(NbtCompound tile) =>
        new[] { tile.Get<NbtInt>("Base") }.Concat(tile.Get<NbtList>("Patterns")?.Cast<NbtCompound>().Select(pattern => pattern.Get<NbtInt>("Color")) ?? [])
            .OfType<NbtInt>();

    private static IEnumerable<NbtString> Lines(NbtCompound tile) =>
        Enumerable.Range(1, 4).Select(line => tile.Get<NbtString>($"Text{line}")).OfType<NbtString>();

    private static readonly Dictionary<string, string> Mirrored = new[]
    {
        ("bl", "br"), ("tl", "tr"), ("ls", "rs"), ("drs", "dls"), ("ld", "rud"), ("lud", "rd"), ("vh", "vhr"),
    }.SelectMany(pair => new[] { pair, (pair.Item2, pair.Item1) }).ToDictionary(pair => pair.Item1, pair => pair.Item2);

    /// <summary>Turns what a tile says along with its block: a floor head's rotation, and a mirrored banner's
    /// patterns.</summary>
    public static void Turn(NbtCompound tile, Turn turn)
    {
        if (turn == Geom.Turn.None) return;
        if (tile.Get<NbtByte>("Rot") is { } rotation) rotation.Value = (byte)BlockGeometry.TurnedSkull(rotation.Value, turn);
        if (turn.Reflects() && tile.Get<NbtList>("Patterns") is { } patterns)
            foreach (var pattern in patterns.Cast<NbtCompound>())
                if (pattern.Get<NbtString>("Pattern") is { } code && Mirrored.TryGetValue(code.Value, out var other)) code.Value = other;
    }

    private static NbtCompound Tile(string id, int x, int y, int z) =>
        [new NbtString("id", id), new NbtInt("x", x), new NbtInt("y", y), new NbtInt("z", z)];
}
