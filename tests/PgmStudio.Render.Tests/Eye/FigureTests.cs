using fNbt;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Render.Eye;
using PgmStudio.Render.Image;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>Armour stands drawn with a wood texture a test paints red.</summary>
public sealed class FigureTests
{
    private const int Stone = 1, Floor = 10;

    private static BlockTextureSet Textures()
    {
        var red = new byte[64 * 64 * 4];
        for (var at = 0; at < red.Length; at += 4) (red[at], red[at + 3]) = (255, 255);
        return BlockTextureSet.Of(new Dictionary<string, BlockSprite> { ["stone"] = new(1, [120, 120, 120, 255]) },
            SmallModels.Set, new Dictionary<string, PngImage> { ["armorstand/wood"] = new(64, 64, red) });
    }

    private static VoxelWorld World(float rightArm, bool walled = false)
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 32; x++)
            for (var z = 0; z < 32; z++)
                world.SetBlock(x, Floor, z, Stone);
        if (walled)
            for (var x = 8; x < 24; x++)
                for (var y = Floor + 1; y < Floor + 8; y++)
                    world.SetBlock(x, y, 14, Stone);
        world.AddEntity(new NbtCompound
        {
            new NbtString("id", "ArmorStand"),
            new NbtList("Pos", new NbtTag[] { new NbtDouble(16.5), new NbtDouble(Floor + 1), new NbtDouble(16.5) }),
            new NbtList("Rotation", new NbtTag[] { new NbtFloat(180), new NbtFloat(0) }),
            new NbtCompound("Pose") { new NbtList("RightArm", new NbtTag[] { new NbtFloat(0), new NbtFloat(0), new NbtFloat(rightArm) }) },
        });
        return world;
    }

    private static HashSet<int> Red(VoxelWorld world, IEnumerable<NbtCompound>? figures = null)
    {
        var picture = EyeScene.Of(world, Textures(), figures: figures).Draw(new EyeCamera(16.5, Floor + 2, 12.5, Yaw: 0, Pitch: 0, Fov: 60), 160, 120, supersample: 1);
        return [.. Enumerable.Range(0, picture.Width * picture.Height)
            .Where(pixel => picture.Rgb[pixel * 3] > 100 && picture.Rgb[pixel * 3 + 1] < 30 && picture.Rgb[pixel * 3 + 2] < 30)];
    }

    [Test]
    public async Task A_raised_arm_covers_pixels_a_hanging_arm_does_not()
    {
        var (hanging, raised) = (Red(World(0)), Red(World(90)));

        await Assert.That(hanging.Count).IsGreaterThan(50);
        await Assert.That(raised.Except(hanging).Count()).IsGreaterThan(20);
    }

    [Test]
    public async Task A_figure_behind_a_wall_is_not_seen()
    {
        await Assert.That(Red(World(0, walled: true))).IsEmpty();
    }

    [Test]
    public async Task A_figure_is_drawn_where_no_block_stands()
    {
        var figures = World(0).Chunks.Values.SelectMany(chunk => chunk.Entities).ToList();

        await Assert.That(Red(new VoxelWorld(), figures).Count).IsGreaterThan(50);
    }

    [Test]
    public async Task The_skin_of_a_head_a_figure_wears_is_asked_for()
    {
        const string hash = "0123456789abcdef0123456789abcdef";
        var texture = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
            $$$$"""{"textures":{"SKIN":{"url":"http://textures.minecraft.net/texture/{{{{hash}}}}"}}}"""));
        var world = World(0);
        world.Chunks.Values.SelectMany(chunk => chunk.Entities).Single().Add(new NbtList("Equipment", new NbtTag[]
        {
            new NbtCompound
            {
                new NbtString("id", "minecraft:skull"),
                new NbtCompound("tag")
                {
                    new NbtCompound("SkullOwner")
                    {
                        new NbtCompound("Properties")
                        {
                            new NbtList("textures", new NbtTag[] { new NbtCompound { new NbtString("Value", texture) } }),
                        },
                    },
                },
            },
        }));

        await Assert.That(Textures().SkinsLacking(world)).IsEquivalentTo(new[] { hash });
    }
}
