using fNbt;
using PgmStudio.Api.Services;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Eye;
using PgmStudio.Render.Image;

namespace PgmStudio.Api.Tests;

/// <summary>The scene kept of a world stands until a skin one of its heads lacked has arrived.</summary>
public sealed class EyeRendersTests
{
    private const string Own = "0123456789abcdef0123456789abcdef", Other = "fedcba9876543210fedcba9876543210";

    private static BuiltWorld WorldWithAHead()
    {
        var world = new VoxelWorld();
        world.SetBlock(1, 1, 1, Blocks.MobHead, 1);
        var value = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
            $"{{\"textures\":{{\"SKIN\":{{\"url\":\"http://textures.minecraft.net/texture/{Own}\"}}}}}}"));
        world.AddTileEntity(1, 1, new NbtCompound
        {
            new NbtString("id", "Skull"), new NbtInt("x", 1), new NbtInt("y", 1), new NbtInt("z", 1),
            new NbtCompound("Owner")
            {
                new NbtCompound("Properties")
                {
                    new NbtList("textures", NbtTagType.Compound) { new NbtCompound { new NbtString("Value", value) } },
                },
            },
        });
        return new BuiltWorld(world, 0, 1, 0, Standing.Stated(new MapIntent()), new WorldProvenance(), RoomShells.BuiltIn);
    }

    [Test]
    public async Task A_scene_is_made_anew_once_a_skin_it_lacked_arrives()
    {
        var world = WorldWithAHead();
        var textures = BlockTextureSet.Of(new Dictionary<string, BlockSprite>());
        var first = EyeRenders.Scene(world, textures, flat: false);

        textures.Skins[Other] = new PngImage(64, 64, new byte[64 * 64 * 4]);
        var afterAnother = EyeRenders.Scene(world, textures, flat: false);
        textures.Skins[Own] = new PngImage(64, 64, new byte[64 * 64 * 4]);
        var afterItsOwn = EyeRenders.Scene(world, textures, flat: false);

        await Assert.That(ReferenceEquals(afterAnother, first)).IsTrue();
        await Assert.That(ReferenceEquals(afterItsOwn, first)).IsFalse();
        await Assert.That(ReferenceEquals(EyeRenders.Scene(world, textures, flat: false), afterItsOwn)).IsTrue();
    }
}
