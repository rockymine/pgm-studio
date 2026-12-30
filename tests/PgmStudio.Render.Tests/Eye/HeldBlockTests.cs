using System.Text;
using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Eye;
using PgmStudio.Render.Image;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>Signs, banners and heads drawn from pictures a test paints itself: a wooden sign, a solid letter,
/// white cloth, two banner masks, and two skins.</summary>
public sealed class HeldBlockTests
{
    private const int Stone = 1, Floor = 10;

    private const string Hash = "0123456789abcdef0123456789abcdef";

    private static PngImage Picture(int wide, int high, Func<int, int, (byte, byte, byte, byte)> texel)
    {
        var rgba = new byte[wide * high * 4];
        for (var row = 0; row < high; row++)
            for (var column = 0; column < wide; column++)
                (rgba[(row * wide + column) * 4], rgba[(row * wide + column) * 4 + 1], rgba[(row * wide + column) * 4 + 2],
                    rgba[(row * wide + column) * 4 + 3]) = texel(column, row);
        return new PngImage(wide, high, rgba);
    }

    private static BlockTextureSet Textures() => BlockTextureSet.Of(
        new Dictionary<string, BlockSprite> { ["stone"] = new(1, [120, 120, 120, 255]) }, SmallModels.Set,
        new Dictionary<string, PngImage>
        {
            ["sign"] = Picture(64, 32, (_, _) => (200, 200, 200, 255)),
            ["font/ascii"] = Picture(128, 128, (column, row) =>
                column / 8 == 'W' % 16 && row / 8 == 'W' / 16 ? ((byte)255, (byte)255, (byte)255, (byte)255) : default),
            ["banner_base"] = Picture(64, 64, (_, _) => (255, 255, 255, 255)),
            ["banner/base"] = Picture(64, 64, (_, _) => (255, 0, 0, 255)),
            ["banner/stripe_bottom"] = Picture(64, 64, (_, row) => row > 20 ? ((byte)255, (byte)0, (byte)0, (byte)255) : default),
            ["steve"] = Picture(64, 64, (column, row) => row < 16 && column >= 32
                ? default : ((byte)0, (byte)200, (byte)0, (byte)255)),
        });

    private static VoxelWorld FloorWorld()
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 48; x++)
            for (var z = 0; z < 48; z++)
                world.SetBlock(x, Floor, z, Stone);
        return world;
    }

    private static NbtCompound Tile(string id, int x, int y, int z, params NbtTag[] tags)
    {
        var tile = new NbtCompound { new NbtString("id", id), new NbtInt("x", x), new NbtInt("y", y), new NbtInt("z", z) };
        foreach (var tag in tags) tile.Add(tag);
        return tile;
    }

    private static (int Red, int Green, int Blue) At(EyePicture picture, int column, int row)
    {
        var at = (row * picture.Width + column) * 3;
        return (picture.Rgb[at], picture.Rgb[at + 1], picture.Rgb[at + 2]);
    }

    private static int Count(EyePicture picture, Func<(int Red, int Green, int Blue), bool> like) =>
        Enumerable.Range(0, picture.Width * picture.Height).Count(pixel =>
            like(At(picture, pixel % picture.Width, pixel / picture.Width)));

    private static EyeCamera Near(double up) => new(16.5, Floor + 1 + up, 17.5, Yaw: 0, Pitch: 0, Fov: 60);

    [Test]
    [Arguments("{\"text\":\"W\"}", 1)]
    [Arguments("{\"text\":\"\"}", 0)]
    public async Task A_sign_shows_the_letters_it_states(string line, int shown)
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, Blocks.StandingSign, 8);
        world.AddTileEntity(16, 20, Tile("Sign", 16, Floor + 1, 20, new NbtString("Text2", line)));

        var picture = EyeScene.Of(world, Textures()).Draw(Near(0.8), 128, 128);

        await Assert.That(Count(picture, colour => colour is { Red: < 30, Green: < 30, Blue: < 30 }) > 0 ? 1 : 0)
            .IsEqualTo(shown);
    }

    [Test]
    public async Task A_line_takes_its_colour()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, Blocks.StandingSign, 8);
        world.AddTileEntity(16, 20, Tile("Sign", 16, Floor + 1, 20,
            new NbtString("Text2", "{\"text\":\"W\",\"color\":\"red\"}")));

        var picture = EyeScene.Of(world, Textures()).Draw(Near(0.8), 128, 128);

        await Assert.That(Count(picture, colour => colour.Red > 100 && colour.Red > colour.Green * 2)).IsGreaterThan(0);
    }

    [Test]
    public async Task A_banner_is_cloth_in_its_dye_under_its_patterns()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, Blocks.StandingBanner, 8);
        world.AddTileEntity(16, 20, Tile("Banner", 16, Floor + 1, 20,
            new NbtInt("Base", WoolColors.DyeDamageOf("blue")),
            new NbtList("Patterns", NbtTagType.Compound)
            {
                new NbtCompound { new NbtString("Pattern", "bs"), new NbtInt("Color", WoolColors.DyeDamageOf("red")) },
            }));

        var scene = EyeScene.Of(world, Textures());

        var above = At(scene.Draw(Near(1.5), 64, 64), 32, 32);
        var below = At(scene.Draw(Near(0.4), 64, 64), 32, 32);
        await Assert.That(above.Blue).IsGreaterThan(above.Red);
        await Assert.That(below.Red).IsGreaterThan(below.Blue);
    }

    [Test]
    public async Task A_banner_standing_into_the_cell_above_is_picked_as_the_block_below_it()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, Blocks.StandingBanner, 8);
        var scene = EyeScene.Of(world, Textures());

        var hit = scene.Pick(Near(1.5), 64, 64, 32, 32);

        await Assert.That(hit!.Value.Block).IsEqualTo(new BlockPlace(16, Floor + 1, 20));
        await Assert.That(scene.GroundAt(16, 20)).IsEqualTo(Floor);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_head_wears_its_own_skin_or_the_standard_players(bool fetched)
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, Blocks.MobHead, 1);
        var value = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"{{\"textures\":{{\"SKIN\":{{\"url\":\"http://textures.minecraft.net/texture/{Hash}\"}}}}}}"));
        world.AddTileEntity(16, 20, Tile("Skull", 16, Floor + 1, 20, new NbtByte("SkullType", 3), new NbtByte("Rot", 0),
            new NbtCompound("Owner")
            {
                new NbtCompound("Properties")
                {
                    new NbtList("textures", NbtTagType.Compound) { new NbtCompound { new NbtString("Value", value) } },
                },
            }));
        var textures = Textures();
        if (fetched) textures.Skins[Hash] = Picture(64, 64, (column, row) => row < 16 && column >= 32
            ? default : ((byte)200, (byte)0, (byte)0, (byte)255));

        var picture = EyeScene.Of(world, textures).Draw(Near(0.25), 64, 64);
        var (red, green, _) = At(picture, 32, 32);

        await Assert.That(red > green).IsEqualTo(fetched);
    }
}
