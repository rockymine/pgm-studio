using fNbt;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Render.Eye;
using PgmStudio.Render.Image;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>Armour stands drawn with a wood texture a test paints red.</summary>
public sealed class FigureTests
{
    private const int Stone = 1, Floor = 10;

    private static PngImage Red()
    {
        var red = new byte[64 * 64 * 4];
        for (var at = 0; at < red.Length; at += 4) (red[at], red[at + 3]) = (255, 255);
        return new(64, 64, red);
    }

    private static BlockTextureSet Textures()
    {
        return BlockTextureSet.Of(new Dictionary<string, BlockSprite> { ["stone"] = new(1, [120, 120, 120, 255]) },
            SmallModels.Set, new Dictionary<string, PngImage> { ["armorstand/wood"] = Red() });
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

    private static HashSet<int> RedPixels(VoxelWorld world, IEnumerable<NbtCompound>? figures = null)
    {
        var picture = EyeScene.Of(world, Textures(), figures: figures).Draw(new EyeCamera(16.5, Floor + 2, 12.5, Yaw: 0, Pitch: 0, Fov: 60), 160, 120, supersample: 1);
        return [.. Enumerable.Range(0, picture.Width * picture.Height)
            .Where(pixel => picture.Rgb[pixel * 3] > 100 && picture.Rgb[pixel * 3 + 1] < 30 && picture.Rgb[pixel * 3 + 2] < 30)];
    }

    [Test]
    public async Task A_raised_arm_covers_pixels_a_hanging_arm_does_not()
    {
        var (hanging, raised) = (RedPixels(World(0)), RedPixels(World(90)));

        await Assert.That(hanging.Count).IsGreaterThan(50);
        await Assert.That(raised.Except(hanging).Count()).IsGreaterThan(20);
    }

    [Test]
    public async Task A_figure_behind_a_wall_is_not_seen()
    {
        await Assert.That(RedPixels(World(0, walled: true))).IsEmpty();
    }

    [Test]
    public async Task A_figure_is_drawn_where_no_block_stands()
    {
        var figures = World(0).Chunks.Values.SelectMany(chunk => chunk.Entities).ToList();

        await Assert.That(RedPixels(new VoxelWorld(), figures).Count).IsGreaterThan(50);
    }

    [Test]
    public async Task A_tool_in_a_raised_arm_stands_square_to_it_and_clear_of_the_head()
    {
        var blue = new byte[16 * 16 * 4];
        for (var step = 0; step < 16; step++)
        {
            var at = ((15 - step) * 16 + step) * 4;
            (blue[at + 2], blue[at + 3]) = (255, 255);
        }
        var set = BlockTextureSet.Of(new Dictionary<string, BlockSprite> { ["stone"] = new(1, [120, 120, 120, 255]) },
            SmallModels.Set, new Dictionary<string, PngImage> { ["items/tool"] = new(16, 16, blue), ["armorstand/wood"] = Red() },
            new Dictionary<string, ItemModel>
            {
                ["stick"] = ItemModel.Read("""{"textures":{"layer0":"items/tool"},"display":{"thirdperson":{"rotation":[0,90,-35],"translation":[0,1.25,-3.5],"scale":[0.85,0.85,0.85]}}}"""u8.ToArray())!,
            });
        var world = World(0);
        var figure = world.Chunks.Values.SelectMany(chunk => chunk.Entities).Single();
        figure.Get<NbtCompound>("Pose")!.Get<NbtList>("RightArm")!.Clear();
        figure.Get<NbtCompound>("Pose")!.Get<NbtList>("RightArm")!.AddRange([new NbtFloat(-90), new NbtFloat(0), new NbtFloat(0)]);
        figure.Add(new NbtList("Equipment", new NbtTag[]
        {
            new NbtCompound { new NbtString("id", "minecraft:stick") }, new NbtCompound(), new NbtCompound(), new NbtCompound(), new NbtCompound(),
        }));

        var picture = EyeScene.Of(world, set).Draw(new EyeCamera(12.5, Floor + 2, 16.5, Yaw: -90, Pitch: 0, Fov: 60), 320, 240, supersample: 1);
        var drawn = Enumerable.Range(0, picture.Width * picture.Height)
            .Where(pixel => picture.Rgb[pixel * 3 + 2] > 100 && picture.Rgb[pixel * 3] < 30 && picture.Rgb[pixel * 3 + 1] < 30)
            .Select(pixel => (X: pixel % picture.Width, Y: pixel / picture.Width)).ToList();

        var (wide, high) = (drawn.Max(p => p.X) - drawn.Min(p => p.X), drawn.Max(p => p.Y) - drawn.Min(p => p.Y));
        await Assert.That(drawn.Count).IsGreaterThan(20);
        await Assert.That(high).IsGreaterThan(2 * wide);
        // The figure faces north, the picture's left, and the head stands over the middle column.
        await Assert.That(drawn.Max(p => p.X)).IsLessThan(picture.Width / 2 - 10);
    }

    [Test]
    public async Task Armour_the_pack_has_no_picture_of_is_left_off()
    {
        var world = World(0);
        world.Chunks.Values.SelectMany(chunk => chunk.Entities).Single().Add(new NbtList("Equipment", new NbtTag[]
        {
            new NbtCompound(), new NbtCompound(), new NbtCompound(),
            new NbtCompound { new NbtString("id", "minecraft:netherite_chestplate") }, new NbtCompound(),
        }));

        await Assert.That(RedPixels(world).Count).IsGreaterThan(50);
    }

    [Test]
    public async Task A_held_block_is_as_wide_as_its_model_says()
    {
        var set = BlockTextureSet.Of(new Dictionary<string, BlockSprite> { ["stone"] = new(1, [0, 0, 255, 255]) },
            SmallModels.Set, items: new Dictionary<string, ItemModel>
            {
                ["stone"] = ItemModel.Read("""{"display":{"thirdperson":{"translation":[0,0,-4],"scale":[0.375,0.375,0.375]}}}"""u8.ToArray())!,
            });
        var figure = World(0).Chunks.Values.SelectMany(chunk => chunk.Entities).Single();
        figure.Add(new NbtList("Equipment", new NbtTag[]
        {
            new NbtCompound { new NbtString("id", "minecraft:stone") }, new NbtCompound(), new NbtCompound(), new NbtCompound(), new NbtCompound(),
        }));

        var picture = EyeScene.Of(new VoxelWorld(), set, figures: [figure])
            .Draw(new EyeCamera(16.5, Floor + 2, 12.5, Yaw: 0, Pitch: 0, Fov: 60), 320, 240, supersample: 1);
        var columns = Enumerable.Range(0, picture.Width * picture.Height)
            .Where(pixel => picture.Rgb[pixel * 3 + 2] > 100 && picture.Rgb[pixel * 3] < 30 && picture.Rgb[pixel * 3 + 1] < 30)
            .Select(pixel => pixel % picture.Width).ToList();

        // 0.375 of a block, seen from 3.4 blocks at this width, is 31 pixels; a sliver of one side adds a few.
        await Assert.That(columns.Max() - columns.Min()).IsBetween(27, 37);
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
