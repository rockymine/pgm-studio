using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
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

    private static (VoxelWorld World, BlockCuboid Box) Destroyable(string recipe,
        int over = ObjectiveDefaults.DestroyableOver, Dictionary<Column, int>? surface = null) =>
        Placed(DestroyableRecipe.Build(Stated(recipe)), new Height.Area(over), surface);

    private static DestroyableSettings Stated(string recipe, int? floating = null) => new(GoalLibrary.Find(recipe)!, floating);

    private static (VoxelWorld World, BlockCuboid Box) Core(bool openTop = false, Dictionary<Column, int>? surface = null) =>
        Placed(CoreRecipe.Build(Stated(new CoreIntent { OpenTop = openTop })), new Height.Area(ObjectiveDefaults.CoreOver), surface);

    private static CoreSettings Stated(CoreIntent core) => new(core.Size, core.CasingHeight, core.Shell, core.OpenTop);

    // ── the box is shared by the stamp and the region (OB8) ─────────────────────────
    [Test]
    [Arguments("pillar-1", 1, 1, 1)]
    [Arguments("pillar-2", 1, 2, 1)]
    [Arguments("pillar-3", 1, 3, 1)]
    [Arguments("cube-3", 3, 3, 3)]
    [Arguments("cube-4", 4, 4, 4)]
    public async Task The_box_matches_the_recipes_dimensions(string recipe, int w, int h, int d)
    {
        var (_, box) = Destroyable(recipe);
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
        var (_, box) = Destroyable("pillar-3", surface: FlatSurface(64));
        await Assert.That(box.MinY).IsEqualTo(64 + ObjectiveDefaults.DestroyableOver);
    }

    // The footprint drives the base, not the anchor column, so uneven terrain still gives a level structure.
    [Test]
    public async Task The_base_clears_the_highest_ground_the_footprint_spans()
    {
        var surface = FlatSurface(64);
        surface[(1, 1)] = 70;                       // a bump under one corner of a 3x3
        var (_, box) = Destroyable("cube-3", over: 4, surface: surface);
        await Assert.That(box.MinY).IsEqualTo(74);
    }

    // ── the pillar family (DT1) ─────────────────────────────────────────────────────
    [Test]
    public async Task A_pillar_is_a_single_column_of_its_material()
    {
        var (world, box) = Destroyable("pillar-3");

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
        var (world, box) = Destroyable("cube-3");

        var (cx, cy, cz) = (box.MinX + 1, box.MinY + 1, box.MinZ + 1);
        await Assert.That(world.GetBlock(cx, cy, cz).Id).IsEqualTo(Blocks.Bedrock);

        // 27 cells, 26 of them the goal's material — the modal non-pillar block count. The bedrock is not
        // in `materials`, so it is neither counted in the goal's health nor breakable.
        var counted = 0;
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var y = box.MinY; y < box.MaxY; y++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
            if (world.GetBlock(x, y, z).Id == Blocks.EndStone) counted++;
        await Assert.That(counted).IsEqualTo(26);
    }

    /// <summary>The centre follows the style and nothing else: there is no flag to leave unset, which is what
    /// made it a stamp no authoring path ever reached. A pillar has no inside to hollow, so it keeps every
    /// block it was given.</summary>
    [Test]
    public async Task A_pillar_has_no_centre_to_hollow()
    {
        var (world, box) = Destroyable("pillar-3");

        for (var y = box.MinY; y < box.MaxY; y++)
            await Assert.That(world.GetBlock(0, y, 0).Id).IsEqualTo(Blocks.Obsidian);
    }

    [Test]
    public async Task A_four_cube_takes_a_two_by_two_bedrock_centre()
    {
        var (world, box) = Destroyable("cube-4");

        var bedrock = 0;
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var y = box.MinY; y < box.MaxY; y++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
            if (world.GetBlock(x, y, z).Id == Blocks.Bedrock) bedrock++;
        await Assert.That(bedrock).IsEqualTo(8);      // 2×2×2, and 64 − 8 = 56 blocks of goal
    }

    // ── a recipe that is no box ─────────────────────────────────────────────────────
    [Test]
    public async Task A_recipe_that_is_no_box_is_laid_block_for_block()
    {
        StatedPart[] parts =
        [
            new("body", [[0, 0, 0, Blocks.Obsidian, 0], [1, 0, 0, Blocks.Obsidian, 0], [1, 1, 1, Blocks.Obsidian, 0]]),
            new("rim", [[-2, 0, 0, Blocks.Bedrock, 0]]),
        ];
        var (world, box) = Placed(DestroyableRecipe.Build(new DestroyableSettings(parts)), new Height.Area(4));

        await Assert.That(box.Size).IsEqualTo(new BlockSize(4, 2, 2));
        var laid = box.Blocks().Where(at => world.GetBlock(at.X, at.Y, at.Z).Id != Blocks.Air)
            .Select(at => (at.X, at.Y - box.MinY, at.Z, world.GetBlock(at.X, at.Y, at.Z).Id)).ToList();
        await Assert.That(laid).IsEquivalentTo(new[]
        {
            (0, 0, 0, Blocks.Obsidian), (1, 0, 0, Blocks.Obsidian), (1, 1, 1, Blocks.Obsidian), (-2, 0, 0, Blocks.Bedrock),
        });
    }

    /// <summary>The checks read a monument by its body and its core, whatever the recipe calls its parts.</summary>
    [Test]
    public async Task Bedrock_is_the_core_and_every_other_block_the_body()
    {
        StatedPart[] parts = [new("rim", [[0, 0, 0, Blocks.Obsidian, 0], [0, 1, 0, Blocks.Bedrock, 0]]), new("plate", [[0, 2, 0, Blocks.Obsidian, 0]])];
        var laid = DestroyableRecipe.Build(new DestroyableSettings(parts)).Walk(Goal).ToDictionary(entry => entry.Part.Name, entry => entry.Part.Blocks.Count);

        await Assert.That((laid[StampParts.Body], laid[StampParts.Core])).IsEqualTo((2, 1));
    }

    // ── the copy in the layout ──────────────────────────────────────────────────────

    private const string Gold = """{"dressing":{"recipes":{"mine":{"kind":"blocks","parts":[{"name":"body","blocks":[[0,0,0,41,0]]}]}}}}""";

    private static MapIntent Monuments(params (string Recipe, string? Materials)[] goals) => new()
    {
        Destroyables = [.. goals.Select((goal, at) => new DestroyableIntent { Id = $"m{at}", Recipe = goal.Recipe, Materials = goal.Materials })],
    };

    [Test]
    public async Task A_stated_recipe_is_never_changed()
    {
        var (layout, intent) = GoalRecipes.Copied(Gold, Monuments(("mine", "obsidian")));

        await Assert.That(layout).IsNull();
        await Assert.That(intent.Destroyables![0].Recipe).IsEqualTo("mine");
        var (kept, _) = GoalRecipes.Copied(Gold.Replace("mine", "pillar-1"), Monuments(("pillar-1", "gold block")));
        await Assert.That(kept).IsNull();
    }

    [Test]
    public async Task A_library_form_in_another_material_is_a_copy_under_its_own_name()
    {
        var (layout, intent) = GoalRecipes.Copied("{}", Monuments(("cube-3", null), ("cube-3", "gold block")));
        var recipes = GoalRecipes.Of(layout);

        await Assert.That(intent.Destroyables!.Select(goal => goal.Recipe!)).IsEquivalentTo(new[] { "cube-3", "cube-3-gold-block" });
        await Assert.That(new GoalRecipe(recipes["cube-3"]).Count(121)).IsEqualTo(26);
        await Assert.That(new GoalRecipe(recipes["cube-3-gold-block"]).Count(41)).IsEqualTo(26);

        var (again, renamed) = GoalRecipes.Copied(layout!, Monuments(("cube-3-gold-block", "emerald block")));
        await Assert.That(renamed.Destroyables![0].Recipe).IsEqualTo("cube-3-emerald-block");
        await Assert.That(new GoalRecipe(GoalRecipes.Of(again)["cube-3-gold-block"]).Count(41)).IsEqualTo(26);
    }

    [Test]
    public async Task A_recipe_of_the_layout_is_resolved_for_the_piece_it_takes()
    {
        const string wide = """{"dressing":{"recipes":{"wide":{"kind":"blocks","parts":[{"name":"body","blocks":[[-1,0,0,49,0],[0,0,0,49,0],[1,0,0,49,0]]}]}}}}""";

        var resolved = GoalRecipes.Resolved(Monuments(("wide", null)), wide);

        await Assert.That(resolved.Destroyables![0].Shape!.Bounds.Width).IsEqualTo(3);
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

    // ── the plate ───────────────────────────────────────────────────────────────────
    /// <summary>A floating monument's height is measured from its own blocks: the plate buried under it moves nothing,
    /// and higher ground over the plate alone does not lift it.</summary>
    [Test]
    public async Task The_plate_lies_under_the_ground_and_does_not_lift_its_monument()
    {
        var surface = FlatSurface(64);
        surface[(ObjectiveFootprint.PlateSize / 2, 0)] = 70;
        var (record, world) = (new WorldProvenance().Grounded(surface), World());
        Placer.Place(world, record, DestroyableRecipe.Build(Stated("pillar-3", floating: 4)),
            new Placement(new Frame((0, 0)), new Height.Area(4)), Goal);

        await Assert.That(record.LaidBox(Goal, StampParts.Body)!.Value.MinY).IsEqualTo(68);
        await Assert.That(record.LaidBox(Goal, StampParts.Plate)).IsEqualTo(ObjectiveFootprint.PlateUnder(default, 64));
    }

    /// <summary>Ground too thin for a plate loses the plate and keeps the monument.</summary>
    [Test]
    public async Task A_plate_that_would_leave_the_world_is_left_out_alone()
    {
        var (record, world) = (new WorldProvenance().Grounded(FlatSurface(ObjectiveFootprint.PlateDepth)), World());
        Placer.Place(world, record, DestroyableRecipe.Build(Stated("pillar-3", floating: 4)),
            new Placement(new Frame((0, 0)), new Height.Area(4)), Goal);

        await Assert.That(record.LaidBox(Goal, StampParts.Body)).IsNotNull();
        await Assert.That(record.LaidBox(Goal, StampParts.Plate)).IsNull();
    }
}
