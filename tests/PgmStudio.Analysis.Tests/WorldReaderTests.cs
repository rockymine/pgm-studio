using fNbt;
using PgmStudio.Analysis.Scan;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Analysis.Tests;

public sealed class WorldReaderTests
{
    [Test]
    [Arguments(0, 5, 4)]
    [Arguments(1, 6, 5)]
    [Arguments(2, 5, 6)]
    [Arguments(3, 4, 5)]
    public async Task An_item_frame_answers_the_block_it_hangs_on(int facing, int x, int z)
    {
        var frame = new NbtCompound
        {
            new NbtString("id", "ItemFrame"),
            new NbtInt("TileX", 5), new NbtInt("TileY", 9), new NbtInt("TileZ", 5), new NbtByte("Facing", (byte)facing),
            new NbtList("Pos", [new NbtDouble(5.5), new NbtDouble(9.5), new NbtDouble(5.5)]),
            new NbtCompound("Item") { new NbtString("id", "minecraft:wool"), new NbtShort("Damage", 14) },
        };
        var level = new NbtCompound("Level") { new NbtList("Entities", [frame]) };

        var read = WorldReader.Read([new AnvilRegion.Chunk(0, 0, level)], new BlockCuboid(0, 0, 0, 16, 16, 16));

        await Assert.That(read.Frames.Single()).IsEqualTo(new ReadFrame(x, 9, z, "red"));
    }
}
