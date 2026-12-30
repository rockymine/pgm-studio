using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Cores;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>
/// The DTM/DTC structure stamps. Every figure here is world-measured from the corpus, not read off the
/// XML: a hand-authored region is a loose box drawn around the structure and says nothing about its size.
/// </summary>
public sealed class GoalRecipesTests
{
    // A flat world whose surface sits at y=64 (surfaceTop is the topmost air cell, so solid ends at 63).
    private static Dictionary<Column, int> FlatSurface(int y = 64)
    {
        var top = new Dictionary<Column, int>();
        for (var x = -16; x <= 16; x++)
        for (var z = -16; z <= 16; z++)
            top[(x, z)] = y;
        return top;
    }

    private static VoxelWorld World() => new();

    private static readonly PieceId Goal = new(PieceKinds.Destroyable, "goal", 0);

    // A recipe placed at the origin over `surface`, with the world it was laid in and its box read from the record.
    private static (VoxelWorld World, BlockCuboid Box) Placed(Stamp stamp, Height height, Dictionary<Column, int>? surface = null)
    {
        var world = World();
        var record = new WorldProvenance();
        record.Grounded(surface ?? FlatSurface());
        Placer.Place(world, record, stamp, new Placement(new Frame((0, 0)), height), Goal);
        return (world, record.BoxOf(Goal)!.Value);
    }

    private static (VoxelWorld World, BlockCuboid Box) Destroyable(DestroyableStyle style, int material = Blocks.Obsidian,
        int over = ObjectiveDefaults.DestroyableOver, BlockSize? size = null, BlockSize? core = null,
        Dictionary<Column, int>? surface = null) =>
        Placed(DestroyableRecipe.Build(Stated(new DestroyableIntent { Style = DestroyableStyles.Slug(style), Size = size, Core = core }), material), new Height.Area(over), surface);

    private static DestroyableSettings Stated(DestroyableIntent goal, int? floating = null) => new(goal.Extent, goal.BedrockCore, floating);

    private static (VoxelWorld World, BlockCuboid Box) Core(bool openTop = false, Dictionary<Column, int>? surface = null) =>
        Placed(CoreRecipe.Build(Stated(new CoreIntent { OpenTop = openTop })), new Height.Area(ObjectiveDefaults.CoreOver), surface);

    private static CoreSettings Stated(CoreIntent core) => new(core.Size, core.CasingHeight, core.Shell, core.OpenTop);

    // ── the box is shared by the stamp and the region (OB8) ─────────────────────────
    [Test]
    [Arguments(DestroyableStyle.Pillar1, 1, 1, 1)]
    [Arguments(DestroyableStyle.Pillar2, 1, 2, 1)]
    [Arguments(DestroyableStyle.Pillar3, 1, 3, 1)]
    [Arguments(DestroyableStyle.Cube3, 3, 3, 3)]
    [Arguments(DestroyableStyle.Cube4, 4, 4, 4)]
    public async Task The_box_matches_the_style_dimensions(DestroyableStyle style, int w, int h, int d)
    {
        var (_, box) = Destroyable(style);
        await Assert.That(box.Width).IsEqualTo(w);
        await Assert.That(box.Height).IsEqualTo(h);
        await Assert.That(box.Depth).IsEqualTo(d);
    }

    // A cuboid spans blocks [min, max), so its max attribute is one past the last block: a box holding
    // blocks 20..22 emits max=23, and getting this wrong inflates every measurement by a block per axis.
    [Test]
    public async Task A_cuboid_max_is_one_past_the_last_block()
    {
        var box = BlockCuboid.FromLast(20, 43, 146, 22, 45, 148);
        await Assert.That((box.MaxX, box.MaxY, box.MaxZ)).IsEqualTo((23, 46, 149));
        await Assert.That((box.Width, box.Height, box.Depth)).IsEqualTo((3, 3, 3));
    }

    // ── float (DT3) ─────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_destroyable_floats_above_the_surface()
    {
        var (_, box) = Destroyable(DestroyableStyle.Pillar3, surface: FlatSurface(64));
        await Assert.That(box.MinY).IsEqualTo(64 + ObjectiveDefaults.DestroyableOver);
    }

    // The footprint drives the base, not the anchor column, so uneven terrain still gives a level structure.
    [Test]
    public async Task The_base_clears_the_highest_ground_the_footprint_spans()
    {
        var surface = FlatSurface(64);
        surface[(1, 1)] = 70;                       // a bump under one corner of a 3x3
        var (_, box) = Destroyable(DestroyableStyle.Cube3, over: 4, surface: surface);
        await Assert.That(box.MinY).IsEqualTo(74);
    }

    // ── the pillar family (DT1) ─────────────────────────────────────────────────────
    [Test]
    public async Task A_pillar_is_a_single_column_of_its_material()
    {
        var (world, box) = Destroyable(DestroyableStyle.Pillar3);

        for (var y = box.MinY; y < box.MaxY; y++)
            await Assert.That(world.GetBlock(0, y, 0).Id).IsEqualTo(Blocks.Obsidian);
        // one block wide in both directions, and nothing under it — a pillar floats alone
        await Assert.That(world.GetBlock(1, box.MinY, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(0, box.MinY, 1).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(0, box.MinY - 1, 0).Id).IsEqualTo(Blocks.Air);
    }

    // ── the bedrock centre (DT2) ────────────────────────────────────────────────────
    [Test]
    public async Task A_cube_takes_a_concentric_bedrock_centre()
    {
        var (world, box) = Destroyable(DestroyableStyle.Cube3, Blocks.EmeraldBlock);

        var (cx, cy, cz) = (box.MinX + 1, box.MinY + 1, box.MinZ + 1);
        await Assert.That(world.GetBlock(cx, cy, cz).Id).IsEqualTo(Blocks.Bedrock);

        // 27 cells, 26 of them the goal's material — the modal non-pillar block count. The bedrock is not
        // in `materials`, so it is neither counted in the goal's health nor breakable.
        var emerald = 0;
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var y = box.MinY; y < box.MaxY; y++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
            if (world.GetBlock(x, y, z).Id == Blocks.EmeraldBlock) emerald++;
        await Assert.That(emerald).IsEqualTo(26);
    }

    /// <summary>The centre follows the style and nothing else: there is no flag to leave unset, which is what
    /// made it a stamp no authoring path ever reached. A pillar has no inside to hollow, so it keeps every
    /// block it was given.</summary>
    [Test]
    public async Task A_pillar_has_no_centre_to_hollow()
    {
        var (world, box) = Destroyable(DestroyableStyle.Pillar3);

        for (var y = box.MinY; y < box.MaxY; y++)
            await Assert.That(world.GetBlock(0, y, 0).Id).IsEqualTo(Blocks.Obsidian);
    }

    [Test]
    public async Task A_four_cube_takes_a_two_by_two_bedrock_centre()
    {
        var (world, box) = Destroyable(DestroyableStyle.Cube4, Blocks.EndStone);

        var bedrock = 0;
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var y = box.MinY; y < box.MaxY; y++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
            if (world.GetBlock(x, y, z).Id == Blocks.Bedrock) bedrock++;
        await Assert.That(bedrock).IsEqualTo(8);      // 2×2×2, and 64 − 8 = 56 blocks of goal
    }

    // ── a stated core ───────────────────────────────────────────────────────────────
    // A bigger monument may have a bigger core: a cube-4 stated 6 by 6 by 6 around a 4 by 4 by 4 core lays the
    // core concentric, one block in from every face.
    [Test]
    public async Task A_cube_with_a_larger_stated_core_stamps_that_bedrock_core()
    {
        var (world, box) = Destroyable(DestroyableStyle.Cube4, Blocks.EndStone, size: new BlockSize(6, 6, 6), core: new BlockSize(4, 4, 4));

        var (bedrock, endStone) = (0, 0);
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var y = box.MinY; y < box.MaxY; y++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
        {
            var id = world.GetBlock(x, y, z).Id;
            if (id == Blocks.Bedrock) bedrock++;
            if (id == Blocks.EndStone) endStone++;
        }
        await Assert.That(bedrock).IsEqualTo(64);
        await Assert.That(endStone).IsEqualTo(216 - 64);
        await Assert.That(world.GetBlock(box.MinX + 1, box.MinY + 1, box.MinZ + 1).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(box.MinX, box.MinY + 1, box.MinZ + 1).Id).IsEqualTo(Blocks.EndStone);
    }

    /// <summary>A core of no size is the way a cube preset says solid.</summary>
    [Test]
    public async Task A_cube_stating_a_core_of_no_size_is_solid()
    {
        var (world, box) = Destroyable(DestroyableStyle.Cube3, Blocks.EmeraldBlock, core: new BlockSize(0, 0, 0));

        await Assert.That(world.GetBlock(box.MinX + 1, box.MinY + 1, box.MinZ + 1).Id).IsEqualTo(Blocks.EmeraldBlock);
    }

    /// <summary>A stated size overrides the preset's: a pillar-3 stated 1 by 5 by 1 stands five tall.</summary>
    [Test]
    public async Task A_stated_size_overrides_the_presets()
    {
        var (_, box) = Destroyable(DestroyableStyle.Pillar3, size: new BlockSize(1, 5, 1));
        await Assert.That(box.Size).IsEqualTo(new BlockSize(1, 5, 1));
    }

    // ── the core (DC1) ──────────────────────────────────────────────────────────────
    [Test]
    public async Task A_core_is_a_shell_of_its_material_around_lava()
    {
        var (world, box) = Core();

        await Assert.That((box.Width, box.Height, box.Depth)).IsEqualTo((5, 5, 5));

        var lava = 0; var casing = 0;
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var y = box.MinY; y < box.MaxY; y++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
        {
            var b = world.GetBlock(x, y, z).Id;
            if (b == Blocks.StationaryLava) lava++;
            else if (b == Blocks.Obsidian) casing++;
        }
        await Assert.That(lava).IsEqualTo(27);            // a 3x3x3 interior, the modal lava volume
        await Assert.That(casing).IsEqualTo(125 - 27);

        // the floor and the cap are both solid — the lava is fully enclosed
        await Assert.That(world.GetBlock(box.MinX + 2, box.MinY, box.MinZ + 2).Id).IsEqualTo(Blocks.Obsidian);
        await Assert.That(world.GetBlock(box.MinX + 2, box.LastY, box.MinZ + 2).Id).IsEqualTo(Blocks.Obsidian);
    }

    [Test]
    public async Task An_open_top_core_exposes_its_lava_at_the_rim()
    {
        var (world, box) = Core(openTop: true);

        await Assert.That(world.GetBlock(box.MinX + 2, box.LastY, box.MinZ + 2).Id).IsEqualTo(Blocks.StationaryLava);
        await Assert.That(world.GetBlock(box.MinX, box.LastY, box.MinZ).Id).IsEqualTo(Blocks.Obsidian);   // rim intact
        await Assert.That(world.GetBlock(box.MinX + 2, box.MinY, box.MinZ + 2).Id).IsEqualTo(Blocks.Obsidian); // floor intact
    }

    [Test]
    public async Task A_core_floats_so_its_lava_can_fall()
    {
        var (_, box) = Core(surface: FlatSurface(64));
        await Assert.That(box.MinY).IsEqualTo(64 + ObjectiveDefaults.CoreOver);
    }

    // ── leak and float are one knob (DC2) ───────────────────────────────────────────
    /// <summary>PGM's leak region is tested against the lava block's <b>centre</b>, so a block resting exactly
    /// at <c>B − leak</c> is half a block too high: the core leaks one course lower than the leak level reads,
    /// and the dig is <c>leak + 1 − float</c> rather than <c>leak − float</c>. PGM's own <c>leakRequired</c>
    /// (<c>lavaBottom − (B − leak) + 1</c>) says the same thing arithmetically.</summary>
    [Test]
    [Arguments(5, 6, 0)]    // the corpus centre: the lava lands below the leak level on its own
    [Arguments(5, 2, 4)]    // a shallow float makes digging part of the capture
    [Arguments(3, 3, 1)]    // leak == float still needs the one course the block centre costs
    [Arguments(2, 7, 0)]    // never negative
    [Arguments(8, 5, 4)]    // basalt-reach's authored pair
    public async Task Dig_depth_is_leak_plus_one_minus_float_never_negative(int leak, int over, int expected)
        => await Assert.That(ObjectiveDefaults.DigDepth(leak, over)).IsEqualTo(expected);

    [Test]
    public async Task A_bedrock_core_touching_a_face_is_stamped_and_one_filling_the_monument_is_not()
    {
        int Laid(BlockSize core, string part) => DestroyableRecipe.Build(Stated(new DestroyableIntent { Style = DestroyableStyles.Slug(DestroyableStyle.Cube4), Core = core }), Blocks.Obsidian)
            .Walk(Goal).Single(entry => entry.Part.Name == part).Part.Blocks.Count;

        await Assert.That((Laid(new(3, 2, 2), StampParts.Core), Laid(new(3, 2, 2), StampParts.Body))).IsEqualTo((12, 52));
        await Assert.That((Laid(new(4, 4, 4), StampParts.Core), Laid(new(4, 4, 4), StampParts.Body))).IsEqualTo((0, 64));
    }

    // ── the plate ───────────────────────────────────────────────────────────────────
    /// <summary>A floating monument's height is measured from its own blocks: the plate buried under it moves nothing,
    /// and higher ground over the plate alone does not lift it.</summary>
    [Test]
    public async Task The_plate_lies_under_the_ground_and_does_not_lift_its_monument()
    {
        var surface = FlatSurface(64);
        surface[(ObjectiveFootprint.PlateSize / 2, 0)] = 70;
        var (record, world) = (new WorldProvenance().Grounded(surface), World());
        Placer.Place(world, record, DestroyableRecipe.Build(Stated(new DestroyableIntent { Style = DestroyableStyles.Slug(DestroyableStyle.Pillar3) }, floating: 4), Blocks.Obsidian),
            new Placement(new Frame((0, 0)), new Height.Area(4)), Goal);

        await Assert.That(record.LaidBox(Goal, StampParts.Body)!.Value.MinY).IsEqualTo(68);
        await Assert.That(record.LaidBox(Goal, StampParts.Plate)).IsEqualTo(ObjectiveFootprint.PlateUnder(default, 64));
    }

    /// <summary>Ground too thin for a plate loses the plate and keeps the monument.</summary>
    [Test]
    public async Task A_plate_that_would_leave_the_world_is_left_out_alone()
    {
        var (record, world) = (new WorldProvenance().Grounded(FlatSurface(ObjectiveFootprint.PlateDepth)), World());
        Placer.Place(world, record, DestroyableRecipe.Build(Stated(new DestroyableIntent { Style = DestroyableStyles.Slug(DestroyableStyle.Pillar3) }, floating: 4), Blocks.Obsidian),
            new Placement(new Frame((0, 0)), new Height.Area(4)), Goal);

        await Assert.That(record.LaidBox(Goal, StampParts.Body)).IsNotNull();
        await Assert.That(record.LaidBox(Goal, StampParts.Plate)).IsNull();
    }
}
