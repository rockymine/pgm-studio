using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Eye;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>
/// The eye read over a small made-up world: a stone floor at y 10 and whatever each test stands on it, drawn
/// with sprites the test paints itself. What is held is what the picture is for — the eye sees the block in
/// front of it in that block's own sprite, the flat twin keeps each sprite's mean and loses its texture, a
/// see-through texel lets the ray on, and a camera asked to frame a thing ends up seeing it.
/// </summary>
public sealed class EyeSceneTests
{
    private const int Stone = 1, Cobblestone = 4, Glass = 20, GoldBlock = 41, StoneSlab = 44, StandingBanner = 176, WallBanner = 177, OakFence = 85, OakLog = 17, Floor = 10;

    private static BlockTextureSet Sprites(bool withStone = true)
    {
        var sprites = new Dictionary<string, BlockSprite>
        {
            ["gold_block"] = Uniform(200, 180, 0),
            ["cobblestone"] = Uniform(90, 90, 90),
            ["glass"] = new(2, new byte[16]),
            ["glass_red"] = new(1, [255, 0, 0, 128]),
            ["water_still"] = new(1, [0, 0, 255, 128]),
            ["planks_oak"] = Uniform(150, 120, 70),
            ["log_oak_top"] = Uniform(180, 150, 100),
            ["log_oak"] = new(2, [40, 40, 40, 255, 200, 200, 200, 255, 40, 40, 40, 255, 200, 200, 200, 255]),
            ["wool_colored_white"] = Uniform(255, 255, 255),
            ["stone_slab_top"] = Uniform(120, 120, 120),
            ["stone_slab_side"] = Uniform(120, 120, 120),
        };
        if (withStone) sprites["stone"] = Checker();
        return BlockTextureSet.Of(sprites, SmallModels.Set);
    }

    private static BlockSprite Uniform(byte red, byte green, byte blue) =>
        new(2, [red, green, blue, 255, red, green, blue, 255, red, green, blue, 255, red, green, blue, 255]);

    /// <summary>Black and white texels, alternating: a sprite whose mean is grey and whose texture is all the
    /// variation there is.</summary>
    private static BlockSprite Checker()
    {
        var rgba = new byte[8 * 8 * 4];
        for (var i = 0; i < 64; i++)
        {
            var bright = ((i % 8) + (i / 8)) % 2 == 0 ? (byte)250 : (byte)0;
            rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = bright;
            rgba[i * 4 + 3] = 255;
        }
        return new BlockSprite(8, rgba);
    }

    private static VoxelWorld FloorWorld()
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 48; x++)
            for (var z = 0; z < 48; z++)
                world.SetBlock(x, Floor, z, Stone);
        return world;
    }

    private static (int Red, int Green, int Blue) Centre(EyePicture picture)
    {
        var at = (picture.Height / 2 * picture.Width + picture.Width / 2) * 3;
        return (picture.Rgb[at], picture.Rgb[at + 1], picture.Rgb[at + 2]);
    }

    /// <summary>The gold block's north face, seen head on, in its own colour dimmed by the shade a face
    /// pointing along z takes.</summary>
    private static EyeCamera FacingTheGold => new(16.5, Floor + 2.62, 12.5, Yaw: 0, Pitch: 8, Fov: 40);

    [Test]
    public async Task The_eye_sees_the_block_in_front_of_it_in_that_blocks_own_sprite()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);

        var picture = EyeScene.Of(world, Sprites()).Draw(FacingTheGold, 64, 36);

        await Assert.That(Centre(picture)).IsEqualTo((160, 144, 0));
        await Assert.That(picture.Seen.Select(seen => seen.Id)).Contains(GoldBlock);
    }

    [Test]
    public async Task The_flat_twin_keeps_each_sprites_mean_and_loses_its_texture()
    {
        var down = new EyeCamera(24.5, Floor + 6, 24.5, Yaw: 0, Pitch: 89, Fov: 40);

        var textured = EyeScene.Of(FloorWorld(), Sprites()).Draw(down, 40, 40, supersample: 1);
        var flat = EyeScene.Of(FloorWorld(), Sprites(), flat: true).Draw(down, 40, 40, supersample: 1);

        var (texturedMean, texturedSpread) = Spread(textured);
        var (flatMean, flatSpread) = Spread(flat);
        await Assert.That(flatSpread).IsLessThan(1.0);
        await Assert.That(texturedSpread).IsGreaterThan(1000.0);
        await Assert.That(Math.Abs(texturedMean - flatMean)).IsLessThan(15.0);
    }

    [Test]
    public async Task A_texel_with_no_alpha_lets_the_ray_on_to_what_is_behind_it()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 16, Glass);

        var picture = EyeScene.Of(world, Sprites()).Draw(FacingTheGold, 64, 36);

        await Assert.That(Centre(picture)).IsEqualTo((160, 144, 0));
    }

    [Test]
    public async Task A_half_opaque_texel_tints_what_is_behind_it_and_is_the_block_seen()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 16, Blocks.StainedGlass, 14);

        var scene = EyeScene.Of(world, Sprites());
        var (red, green, blue) = Centre(scene.Draw(FacingTheGold, 64, 36));

        await Assert.That((red, green, blue)).IsEqualTo((208, 72, 0));
        await Assert.That(scene.Pick(FacingTheGold, 64, 36, 32, 18)!.Value.Block).IsEqualTo(new BlockPlace(16, Floor + 1, 16));
    }

    [Test]
    public async Task The_side_two_equal_see_through_blocks_share_is_not_there()
    {
        var one = FloorWorld();
        one.SetBlock(16, Floor + 1, 20, GoldBlock);
        one.SetBlock(16, Floor + 1, 16, Blocks.StainedGlass, 14);
        var two = FloorWorld();
        two.SetBlock(16, Floor + 1, 20, GoldBlock);
        two.SetBlock(16, Floor + 1, 16, Blocks.StainedGlass, 14);
        two.SetBlock(16, Floor + 1, 17, Blocks.StainedGlass, 14);

        await Assert.That(Centre(EyeScene.Of(two, Sprites()).Draw(FacingTheGold, 64, 36)))
            .IsEqualTo(Centre(EyeScene.Of(one, Sprites()).Draw(FacingTheGold, 64, 36)));
    }

    [Test]
    public async Task A_source_of_water_stops_short_of_its_cells_top_and_water_under_water_does_not()
    {
        var level = new EyeCamera(16.5, Floor + 1.93, 12.5, Yaw: 0, Pitch: 0, Fov: 40);
        var open = FloorWorld();
        open.SetBlock(16, Floor + 1, 20, GoldBlock);
        open.SetBlock(16, Floor + 1, 16, Blocks.StationaryWater);
        var covered = FloorWorld();
        covered.SetBlock(16, Floor + 1, 20, GoldBlock);
        covered.SetBlock(16, Floor + 1, 16, Blocks.StationaryWater);
        covered.SetBlock(16, Floor + 2, 16, Blocks.StationaryWater);

        await Assert.That(Centre(EyeScene.Of(open, Sprites()).Draw(level, 64, 36))).IsEqualTo((160, 144, 0));
        await Assert.That(Centre(EyeScene.Of(covered, Sprites()).Draw(level, 64, 36)).Blue).IsGreaterThan(50);

        var falling = FloorWorld();
        falling.SetBlock(16, Floor + 1, 20, GoldBlock);
        falling.SetBlock(16, Floor + 1, 16, Blocks.Water, 8);
        await Assert.That(Centre(EyeScene.Of(falling, Sprites()).Draw(level, 64, 36))).IsEqualTo((160, 144, 0));
    }

    [Test]
    public async Task Water_standing_higher_than_the_water_before_it_shows_above_it()
    {
        var level = new EyeCamera(16.5, Floor + 1.7, 12.5, Yaw: 0, Pitch: 0, Fov: 40);
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 15, Blocks.Water, 4);
        world.SetBlock(16, Floor + 1, 16, Blocks.StationaryWater);

        await Assert.That(Centre(EyeScene.Of(world, Sprites()).Draw(level, 64, 36)).Blue).IsGreaterThan(50);
    }

    [Test]
    public async Task A_barrier_is_unseen_and_still_stood_on()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 16, Blocks.Barrier);

        var scene = EyeScene.Of(world, Sprites());

        await Assert.That(Centre(scene.Draw(FacingTheGold, 64, 36))).IsEqualTo((160, 144, 0));
        await Assert.That(scene.GroundAt(16, 16)).IsEqualTo(Floor + 1);
    }

    [Test]
    [Arguments(StandingBanner, 8)]
    [Arguments(WallBanner, 2)]
    public async Task A_banner_is_drawn_in_its_own_dye_and_is_no_ground(int id, int data)
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, id, data);
        world.AddTileEntity(16, 20, new NbtCompound
        {
            new NbtString("id", "Banner"), new NbtInt("x", 16), new NbtInt("y", Floor + 1), new NbtInt("z", 20),
            new NbtInt("Base", WoolColors.DyeDamageOf("blue")),
        });

        var scene = EyeScene.Of(world, Sprites());
        var (red, green, blue) = Centre(scene.Draw(FacingTheGold, 64, 36));

        await Assert.That(blue).IsGreaterThan(Math.Max(red, green));
        await Assert.That(scene.GroundAt(16, 20)).IsEqualTo(Floor);
    }

    [Test]
    public async Task A_bottom_slab_fills_only_its_lower_half_so_the_eye_sees_over_it()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 18, StoneSlab);

        var picture = EyeScene.Of(world, Sprites()).Draw(FacingTheGold, 64, 36);

        await Assert.That(Centre(picture)).IsEqualTo((160, 144, 0));
        await Assert.That(picture.Seen.Select(seen => seen.Id)).Contains(StoneSlab);
    }

    [Test]
    public async Task A_top_slab_fills_its_upper_half_and_hides_what_is_behind_it()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 18, StoneSlab, 8);

        var picture = EyeScene.Of(world, Sprites()).Draw(FacingTheGold, 64, 36);

        await Assert.That(Centre(picture)).IsEqualTo((96, 96, 96));
    }

    [Test]
    public async Task A_fence_between_two_blocks_reaches_out_to_both_with_its_rails()
    {
        var beside = FacingTheGold with { X = 16.2, Pitch = 7.5 };
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 18, OakFence);
        var alone = EyeScene.Of(world, Sprites()).Draw(beside, 64, 36);
        world.SetBlock(15, Floor + 1, 18, Stone);
        world.SetBlock(17, Floor + 1, 18, Stone);

        var joined = EyeScene.Of(world, Sprites()).Draw(beside, 64, 36);

        await Assert.That(Centre(alone)).IsEqualTo((160, 144, 0));
        await Assert.That(Centre(joined)).IsEqualTo((120, 96, 56));
    }

    /// <summary>An eye level with a block standing four blocks south of it, looking straight at its north
    /// face.</summary>
    private static EyeCamera LevelWithTheLog => new(16.5, Floor + 1.5, 14.5, Yaw: 0, Pitch: 0, Fov: 40);

    private static (int Red, int Green, int Blue) Pixel(EyePicture picture, int row, int column)
    {
        var at = (row * picture.Width + column) * 3;
        return (picture.Rgb[at], picture.Rgb[at + 1], picture.Rgb[at + 2]);
    }

    [Test]
    public async Task A_log_lying_toward_the_eye_shows_its_sawn_end_and_one_standing_shows_bark()
    {
        var lying = FloorWorld();
        lying.SetBlock(16, Floor + 1, 18, OakLog, 8);
        var standing = FloorWorld();
        standing.SetBlock(16, Floor + 1, 18, OakLog);

        var end = EyeScene.Of(lying, Sprites()).Draw(LevelWithTheLog, 64, 36, supersample: 1);
        var bark = EyeScene.Of(standing, Sprites()).Draw(LevelWithTheLog, 64, 36, supersample: 1);

        await Assert.That(Centre(end)).IsEqualTo((144, 120, 80));
        await Assert.That(Centre(bark)).IsNotEqualTo((144, 120, 80));
    }

    /// <summary>The bark sprite here is dark on its left half and light on its right, so which way it varies
    /// across a face says which way the grain was turned: across a standing log's face, up a lying one's.</summary>
    [Test]
    public async Task The_bark_of_a_log_lying_across_the_eye_runs_along_the_log()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 18, OakLog, 4);

        var picture = EyeScene.Of(world, Sprites()).Draw(LevelWithTheLog, 64, 36, supersample: 1);

        await Assert.That(Pixel(picture, 18, 26)).IsEqualTo(Pixel(picture, 18, 38));
        await Assert.That(Pixel(picture, 12, 32)).IsNotEqualTo(Pixel(picture, 24, 32));
    }

    [Test]
    public async Task A_camera_asked_to_frame_a_piece_stands_on_ground_and_sees_it()
    {
        var world = FloorWorld();
        for (var x = 23; x <= 25; x++)
            for (var y = Floor + 1; y <= Floor + 3; y++)
                for (var z = 23; z <= 25; z++)
                    world.SetBlock(x, y, z, Cobblestone);
        var scene = EyeScene.Of(world, Sprites());

        var camera = scene.Frame(24, 24);

        await Assert.That(camera).IsNotNull();
        await Assert.That(camera!.Value.Y).IsEqualTo(Floor + 2.62);
        var boulder = scene.Draw(camera.Value, 80, 45).Seen.FirstOrDefault(seen => seen.Id == Cobblestone);
        await Assert.That(boulder.Share).IsGreaterThan(0.02);
    }

    /// <summary>A gold block in a pit of cobblestone <paramref name="deep"/> blocks deep, ringed three blocks
    /// out.</summary>
    private static VoxelWorld Pit(int deep)
    {
        var world = FloorWorld();
        world.SetBlock(24, Floor + 1, 24, GoldBlock);
        for (var x = 21; x <= 27; x++)
            for (var z = 21; z <= 27; z++)
                if (Math.Max(Math.Abs(x - 24), Math.Abs(z - 24)) == 3)
                    for (var y = Floor + 1; y <= Floor + deep; y++)
                        world.SetBlock(x, y, z, Cobblestone);
        return world;
    }

    [Test]
    public async Task A_piece_no_ground_can_see_is_framed_from_the_air_over_it()
    {
        var scene = EyeScene.Of(Pit(deep: 8), Sprites());

        var camera = scene.Frame(24, 24);

        await Assert.That(camera).IsNotNull();
        await Assert.That(camera!.Value.Y).IsGreaterThan(Floor + 8);
        var gold = scene.Draw(camera.Value, 80, 45).Seen.FirstOrDefault(seen => seen.Id == GoldBlock);
        await Assert.That(gold.Share).IsGreaterThan(0.0);
    }

    [Test]
    public async Task A_piece_walled_in_higher_than_the_eye_rises_cannot_be_framed()
    {
        await Assert.That(EyeScene.Of(Pit(deep: 80), Sprites()).Frame(24, 24)).IsNull();
    }

    [Test]
    public async Task A_box_is_framed_whole_from_the_side_asked_for()
    {
        var box = new BlockCuboid(22, Floor + 1, 22, 26, Floor + 5, 26);
        var world = FloorWorld();
        foreach (var (x, y, z) in box.Blocks()) world.SetBlock(x, y, z, GoldBlock);
        var scene = EyeScene.Of(world, Sprites());

        var fromNorth = scene.Around(box, yaw: 0, pitch: null, fov: 50, pixelsWide: 160, pixelsHigh: 90);

        await Assert.That(fromNorth.Z).IsLessThan(box.MinZ);
        await Assert.That(fromNorth.X).IsEqualTo(box.CentreX).Within(1e-9);
        var picture = scene.Draw(fromNorth, 160, 90, supersample: 1);
        var gold = picture.Seen.First(seen => seen.Id == GoldBlock);
        await Assert.That(gold.Share).IsBetween(0.05, 0.6);
    }

    [Test]
    [Arguments(2, 40, 2, 380, 380)]
    [Arguments(40, 2, 40, 380, 380)]
    [Arguments(2, 40, 2, 640, 360)]
    [Arguments(40, 2, 40, 640, 360)]
    public async Task A_tall_and_a_flat_box_lie_whole_in_the_frame(int width, int height, int depth, int wide, int high)
    {
        var box = new BlockCuboid(0, 0, 0, width, height, depth);

        var camera = EyeScene.Holding(box, yaw: 45, pitch: 25, fov: 50, wide, high);

        var lens = EyeScene.Lens.Of(camera, wide, high);
        var eye = new Vec3(camera.X, camera.Y, camera.Z);
        var share = 0.0;
        foreach (var x in new[] { 0, width })
            foreach (var y in new[] { 0, height })
                foreach (var z in new[] { 0, depth })
                {
                    var seen = new Vec3(x, y, z) - eye;
                    var ahead = seen.Dot(lens.Forward);
                    var across = Math.Abs(seen.Dot(lens.Right)) / (ahead * lens.Half);
                    var up = Math.Abs(seen.Dot(lens.Up)) / (ahead * lens.Half * high / wide);
                    share = Math.Max(share, Math.Max(across, up));
                }

        await Assert.That(share).IsBetween(0.85, 1.0);
    }

    [Test]
    public async Task A_box_behind_a_wall_is_looked_at_from_a_side_the_wall_leaves_open()
    {
        var box = new BlockCuboid(23, Floor + 1, 23, 26, Floor + 3, 26);
        var world = FloorWorld();
        foreach (var (x, y, z) in box.Blocks()) world.SetBlock(x, y, z, GoldBlock);
        for (var at = 21; at <= 27; at++)
            for (var y = Floor + 1; y <= Floor + 14; y++)
            {
                world.SetBlock(27, y, at, Cobblestone);
                world.SetBlock(at, y, 27, Cobblestone);
            }

        var camera = EyeScene.Of(world, Sprites()).Around(box, yaw: null, pitch: null, fov: 50, pixelsWide: 160, pixelsHigh: 90);

        await Assert.That(camera.X < box.CentreX && camera.Z < box.CentreZ).IsTrue();
    }

    [Test]
    public async Task An_eye_facing_a_piece_from_over_the_void_hovers_level_with_its_middle()
    {
        var world = FloorWorld();
        for (var x = 23; x <= 25; x++)
            for (var y = Floor + 1; y <= Floor + 3; y++)
                for (var z = 23; z <= 25; z++)
                    world.SetBlock(x, y, z, Cobblestone);
        var scene = EyeScene.Of(world, Sprites());

        var hovering = scene.Facing(-12, 24, 24, 24);
        var raised = scene.Facing(-12, 24, 24, 24, eyeY: Floor + 20);

        await Assert.That(Math.Abs(hovering.Pitch)).IsLessThan(0.001);
        await Assert.That(raised.Y).IsEqualTo(Floor + 20.0);
        var boulder = scene.Draw(hovering, 80, 45).Seen.FirstOrDefault(seen => seen.Id == Cobblestone);
        await Assert.That(boulder.Share).IsGreaterThan(0.0);
    }

    [Test]
    public async Task A_block_with_no_sprite_is_drawn_in_its_palette_colour_and_counted()
    {
        var down = new EyeCamera(24.5, Floor + 6, 24.5, Yaw: 0, Pitch: 89, Fov: 40);

        var picture = EyeScene.Of(FloorWorld(), Sprites(withStone: false)).Draw(down, 20, 20, supersample: 1);

        await Assert.That(picture.Untextured).IsEqualTo(1.0);
        await Assert.That(picture.Sky).IsEqualTo(0.0);
    }

    [Test]
    public async Task A_stretch_whose_pixels_agree_is_drawn_from_each_pixels_first_ray_alone()
    {
        var calm = new byte[8 * 8 * 4];
        for (var i = 0; i < 64; i++)
        {
            var shade = ((i % 8) + (i / 8)) % 2 == 0 ? (byte)100 : (byte)104;
            calm[i * 4] = calm[i * 4 + 1] = calm[i * 4 + 2] = shade;
            calm[i * 4 + 3] = 255;
        }
        var sprites = BlockTextureSet.Of(new Dictionary<string, BlockSprite> { ["stone"] = new(8, calm) }, SmallModels.Set);

        var picture = EyeScene.Of(FloorWorld(), sprites).Draw(StraightDown, 40, 40);

        await Assert.That(picture.Rgb.All(channel => channel is 100 or 104)).IsTrue();
    }

    [Test]
    public async Task An_edge_is_the_mean_of_every_ray_through_its_pixel()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        var sprites = BlockTextureSet.Of(new Dictionary<string, BlockSprite>
        {
            ["stone"] = Uniform(40, 40, 160),
            ["gold_block"] = Uniform(200, 180, 0),
        }, SmallModels.Set);
        var scene = EyeScene.Of(world, sprites);

        var single = Colours(scene.Draw(FacingTheGold, 64, 36, supersample: 1));
        var averaged = Colours(scene.Draw(FacingTheGold, 64, 36));

        await Assert.That(averaged.Except(single)).IsNotEmpty();
    }

    private static HashSet<(byte, byte, byte)> Colours(EyePicture picture) =>
        [.. Enumerable.Range(0, picture.Width * picture.Height)
                      .Select(pixel => (picture.Rgb[pixel * 3], picture.Rgb[pixel * 3 + 1], picture.Rgb[pixel * 3 + 2]))];

    [Test]
    public async Task A_pick_names_the_block_its_pixel_hits_and_the_ground_under_it()
    {
        const int Leaves = 18;
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, Leaves);

        var hit = EyeScene.Of(world, Sprites()).Pick(FacingTheGold, 64, 36, 32, 18);

        await Assert.That(hit).IsNotNull();
        await Assert.That(hit!.Value.Block).IsEqualTo((16, Floor + 1, 20));
        await Assert.That(hit.Value.Ground).IsEqualTo((16, Floor, 20));
    }

    [Test]
    public async Task A_pick_of_sky_answers_nothing()
    {
        var up = new EyeCamera(24.5, Floor + 2, 24.5, Yaw: 0, Pitch: -80, Fov: 40);

        await Assert.That(EyeScene.Of(FloorWorld(), Sprites()).Pick(up, 32, 18, 16, 9)).IsNull();
    }

    [Test]
    public async Task An_area_projects_onto_the_ground_its_rays_reach_and_no_further()
    {
        var world = FloorWorld();
        for (var x = 0; x < 48; x++)
            for (var y = Floor + 1; y <= Floor + 12; y++)
                world.SetBlock(x, y, 20, Cobblestone);
        var scene = EyeScene.Of(world, Sprites());
        var looking = new EyeCamera(24.5, Floor + 4, 8.5, Yaw: 0, Pitch: 5, Fov: 70);
        var every = Enumerable.Range(0, 36).SelectMany(row => Enumerable.Range(0, 64).Select(column => (column, row))).ToList();

        var area = scene.Project(looking, 64, 36, every);

        await Assert.That(area.Columns.Count).IsGreaterThan(0);
        await Assert.That(area.Columns.Keys.All(column => column.Z <= 20)).IsTrue();
        var (pickX, pickY) = every[every.Count / 2 + 7];
        var picked = scene.Pick(looking, 64, 36, pickX, pickY)!.Value.Block;
        await Assert.That(area.Columns[(picked.X, picked.Z)]).IsGreaterThanOrEqualTo(picked.Y);
    }

    private static List<(int X, int Y)> EveryPixel(int wide, int high) =>
        [.. Enumerable.Range(0, high).SelectMany(row => Enumerable.Range(0, wide).Select(column => (column, row)))];

    [Test]
    public async Task An_area_over_the_void_beside_the_ground_it_saw_is_kept_at_that_grounds_level()
    {
        var scene = EyeScene.Of(FloorWorld(), Sprites());
        var overTheEdge = new EyeCamera(24.5, Floor + 2.62, 44.5, Yaw: 0, Pitch: 30, Fov: 70);

        var area = scene.Project(overTheEdge, 64, 36, EveryPixel(64, 36));

        await Assert.That(area.Columns.Count).IsGreaterThan(0);
        await Assert.That(area.OverVoid.Count).IsGreaterThan(0);
        await Assert.That(area.OverVoid.Keys.All(cell => cell.Z >= 48)).IsTrue();
        await Assert.That(area.OverVoid.Values.All(level => level == Floor)).IsTrue();
        await Assert.That(area.OverVoid.Keys.Any(area.Columns.ContainsKey)).IsFalse();
    }

    [Test]
    public async Task An_area_that_sees_no_ground_is_kept_at_the_boards_level()
    {
        var scene = EyeScene.Of(FloorWorld(), Sprites());
        var awayFromTheBoard = new EyeCamera(24.5, Floor + 20, 60.5, Yaw: 0, Pitch: 45, Fov: 70);

        var area = scene.Project(awayFromTheBoard, 64, 36, EveryPixel(64, 36));

        await Assert.That(area.Columns.Count).IsEqualTo(0);
        await Assert.That(area.Sky).IsEqualTo(64 * 36);
        await Assert.That(area.OverVoid.Count).IsGreaterThan(0);
        await Assert.That(area.OverVoid.All(cell => cell.Key.Z > 60 && cell.Value == Floor)).IsTrue();
    }

    [Test]
    public async Task An_area_looking_up_is_sky_alone()
    {
        var up = new EyeCamera(24.5, Floor + 2, 24.5, Yaw: 0, Pitch: -80, Fov: 40);

        var area = EyeScene.Of(FloorWorld(), Sprites()).Project(up, 32, 18, EveryPixel(32, 18));

        await Assert.That(area.Sky).IsEqualTo(32 * 18);
        await Assert.That(area.OverVoid.Count).IsEqualTo(0);
    }

    private const int Torch = 50, RedstoneWire = 55, Ladder = 65, Carpet = 171, Chest = 54;

    /// <summary>The sprites of what stands on the ground, each one colour, beside the floor's own.</summary>
    private static BlockTextureSet FittingSprites()
    {
        var sprites = new Dictionary<string, BlockSprite>
        {
            ["stone"] = Checker(),
            ["gold_block"] = Uniform(200, 180, 0),
            ["planks_oak"] = Uniform(150, 120, 70),
            ["torch_on"] = Uniform(250, 200, 50),
            ["redstone_dust_cross"] = Uniform(255, 255, 255),
            ["ladder"] = Uniform(100, 60, 20),
            ["wool_colored_red"] = Uniform(160, 40, 40),
            ["chest_normal_top"] = Uniform(30, 60, 90),
            ["chest_normal_side"] = Uniform(60, 90, 30),
            ["chest_normal_front"] = Uniform(90, 30, 60),
        };
        return BlockTextureSet.Of(sprites, SmallModels.Set);
    }

    private static EyeCamera StraightDown => new(24.5, Floor + 6, 24.5, Yaw: 0, Pitch: 89, Fov: 40);

    [Test]
    public async Task A_torch_in_front_of_the_eye_is_drawn_in_its_model_and_unshaded()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 18, Torch, 5);

        var picture = EyeScene.Of(world, FittingSprites()).Draw(FacingTheGold, 64, 36);

        await Assert.That(Centre(picture)).IsEqualTo((250, 200, 50));
        await Assert.That(picture.Seen.Select(seen => seen.Id)).Contains(Torch);
    }

    [Test]
    public async Task Redstone_wire_lies_on_the_floor_in_the_red_its_power_tints_it()
    {
        var powered = FloorWorld();
        powered.SetBlock(24, Floor + 1, 24, RedstoneWire, 15);
        var dead = FloorWorld();
        dead.SetBlock(24, Floor + 1, 24, RedstoneWire, 0);

        var bright = EyeScene.Of(powered, FittingSprites()).Draw(StraightDown, 40, 40);
        var dull = EyeScene.Of(dead, FittingSprites()).Draw(StraightDown, 40, 40);

        await Assert.That(Centre(bright)).IsEqualTo((255, 50, 0));
        await Assert.That(Centre(dull)).IsEqualTo((76, 0, 0));
    }

    [Test]
    public async Task A_carpet_is_drawn_in_its_wool_and_the_eye_still_stands_on_the_floor_under_it()
    {
        var world = FloorWorld();
        world.SetBlock(24, Floor + 1, 24, Carpet, 14);
        var scene = EyeScene.Of(world, FittingSprites());

        var picture = scene.Draw(StraightDown, 40, 40);

        await Assert.That(Centre(picture)).IsEqualTo((160, 40, 40));
        await Assert.That(scene.GroundAt(24, 24)).IsEqualTo(Floor);
    }

    [Test]
    public async Task A_ladder_hangs_on_the_face_of_the_block_behind_it()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 19, Ladder, 2);

        var picture = EyeScene.Of(world, FittingSprites()).Draw(FacingTheGold, 64, 36);

        await Assert.That(Centre(picture)).IsEqualTo((80, 48, 16));
        await Assert.That(picture.Seen.Select(seen => seen.Id)).Contains(Ladder);
    }

    [Test]
    public async Task A_chest_shows_its_front_on_the_side_it_looks_toward_and_its_side_elsewhere()
    {
        var facing = FloorWorld();
        facing.SetBlock(16, Floor + 1, 18, Chest, 2);
        var turned = FloorWorld();
        turned.SetBlock(16, Floor + 1, 18, Chest, 3);

        var front = EyeScene.Of(facing, FittingSprites()).Draw(LevelWithTheLog, 64, 36, supersample: 1);
        var side = EyeScene.Of(turned, FittingSprites()).Draw(LevelWithTheLog, 64, 36, supersample: 1);

        await Assert.That(Centre(front)).IsEqualTo((72, 24, 48));
        await Assert.That(Centre(side)).IsEqualTo((48, 72, 24));
    }

    /// <summary>A chest stands fourteen sixteenths tall, so an eye just over its top sees past it to the block
    /// behind.</summary>
    [Test]
    public async Task A_chest_is_shorter_than_its_cell_and_the_eye_sees_over_it()
    {
        var world = FloorWorld();
        world.SetBlock(16, Floor + 1, 18, Chest, 2);
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        var overTheLid = LevelWithTheLog with { Y = Floor + 1.95 };

        var picture = EyeScene.Of(world, FittingSprites()).Draw(overTheLid, 64, 36, supersample: 1);

        await Assert.That(Centre(picture)).IsEqualTo((160, 144, 0));
    }

    [Test]
    public async Task A_sign_is_drawn_but_is_neither_ground_nor_in_the_way()
    {
        var world = FloorWorld();
        world.SetBlock(24, Floor + 1, 24, 63, 0);
        world.SetBlock(16, Floor + 1, 20, GoldBlock);
        world.SetBlock(16, Floor + 1, 18, 68, 2);
        var scene = EyeScene.Of(world, FittingSprites());

        var picture = scene.Draw(FacingTheGold, 64, 36);

        await Assert.That(scene.GroundAt(24, 24)).IsEqualTo(Floor);
        await Assert.That(scene.EyeAt(24, 24)).IsEqualTo(Floor + 1 + 1.62);
        await Assert.That(picture.Seen.Select(seen => seen.Id)).Contains(68);
    }

    private static (double Mean, double Variance) Spread(EyePicture picture)
    {
        var values = Enumerable.Range(0, picture.Width * picture.Height).Select(pixel => (double)picture.Rgb[pixel * 3]).ToList();
        var mean = values.Average();
        return (mean, values.Average(value => (value - mean) * (value - mean)));
    }

    private static (VoxelWorld World, IReadOnlyDictionary<Column, CourseSet> Floating) UnderACloud()
    {
        var world = FloorWorld();
        var floating = new Dictionary<Column, CourseSet>();
        for (var x = 14; x <= 40; x++)
            for (var z = 14; z <= 40; z++)
            {
                for (var y = 40; y <= 43; y++) world.SetBlock(x, y, z, Glass);
                floating[(x, z)] = CourseSet.Span(40, 43);
            }
        world.SetBlock(60, 40, 24, Glass);
        floating[(60, 24)] = CourseSet.Span(40, 40);
        return (world, floating);
    }

    [Test]
    public async Task An_eye_stands_on_the_ground_under_a_cloud_and_aims_at_what_stands_there()
    {
        var (world, floating) = UnderACloud();
        var scene = EyeScene.Of(world, Sprites(), floating: floating);

        await Assert.That(scene.GroundAt(20, 20)).IsEqualTo(Floor);
        await Assert.That(scene.Facing(20, 20, 26, 20).Y).IsLessThan(Floor + 3.0);
        await Assert.That(scene.Facing(20, 20, 26, 20).Pitch).IsGreaterThan(0.0);
        await Assert.That(EyeScene.Of(world, Sprites()).GroundAt(20, 20)).IsEqualTo(43);
    }

    [Test]
    public async Task A_cloud_over_nothing_is_aimed_at_and_not_stood_on()
    {
        var (world, floating) = UnderACloud();
        var scene = EyeScene.Of(world, Sprites(), floating: floating);

        await Assert.That(scene.GroundAt(60, 24)).IsNull();
        await Assert.That(scene.Facing(44, 24, 60, 24).Pitch).IsLessThan(-40.0);
    }
}
