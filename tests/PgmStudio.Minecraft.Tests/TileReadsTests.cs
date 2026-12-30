using System.Text;
using fNbt;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>What a tile entity says about how its block looks, in the forms a stored map writes it.</summary>
public sealed class TileReadsTests
{
    private static NbtCompound Sign(string line) => [new NbtString("Text1", line)];

    [Test]
    public async Task A_line_is_read_as_runs_of_one_style()
    {
        var lines = TileReads.SignLines(Sign("{\"text\":\"a\",\"color\":\"red\",\"extra\":[{\"text\":\"b\",\"bold\":true}]}"));

        await Assert.That(lines[0]).IsEquivalentTo(new[] { new SignRun("a", "red"), new SignRun("b", "red", Bold: true) });
        await Assert.That(lines[1]).IsEmpty();
    }

    [Test]
    [Arguments("\"§cx§lyy\"")]
    [Arguments("§cx§lyy")]
    public async Task Format_codes_set_the_style_of_what_follows(string stored)
    {
        var lines = TileReads.SignLines(Sign(stored));

        await Assert.That(lines[0]).IsEquivalentTo(new[] { new SignRun("x", "red"), new SignRun("yy", "red", Bold: true) });
    }

    [Test]
    public async Task A_head_names_its_picture_by_hash()
    {
        const string hash = "0123456789abcdef0123456789abcdef";

        NbtCompound Head(string url) => new NbtCompound
        {
            new NbtCompound("Owner")
            {
                new NbtCompound("Properties")
                {
                    new NbtList("textures", NbtTagType.Compound)
                    {
                        new NbtCompound
                        {
                            new NbtString("Value", Convert.ToBase64String(Encoding.UTF8.GetBytes(
                                $"{{\"textures\":{{\"SKIN\":{{\"url\":\"{url}\"}}}}}}"))),
                        },
                    },
                },
            },
        };

        await Assert.That(TileReads.SkinHash(Head($"http://textures.minecraft.net/texture/{hash}"))).IsEqualTo(hash);
        await Assert.That(TileReads.SkinHash(Head("http://example.org/../x"))).IsNull();
        await Assert.That(TileReads.SkinHash([])).IsNull();
    }

    [Test]
    [Arguments("minecraft:red_flower", 0, "rose")]
    [Arguments("minecraft:sapling", 5, "dark_oak_sapling")]
    [Arguments("minecraft:tallgrass", 2, "fern")]
    [Arguments("minecraft:air", 0, "empty")]
    public async Task A_pot_holds_what_its_item_names(string item, int data, string contents)
    {
        var tile = new NbtCompound { new NbtString("Item", item), new NbtInt("Data", data) };

        await Assert.That(TileReads.PotContents(tile)).IsEqualTo(contents);
    }
}
