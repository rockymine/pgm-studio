using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Build.Recipes.RedstoneLines;
using PgmStudio.Build.Recipes.IronCubes;
using PgmStudio.Build.Recipes.Walls;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>
/// Layout-structure stamps (docs/generator/rules-history.md ST1–ST4): an entrance redstone
/// row with end torches, a 4×4×4 iron cube on the surface, and a bedrock approach wall to a fixed top height.
/// Each stamp reads a per-column surface top so it sits on the real terrain.
/// </summary>
public sealed class StructureStamperTests
{
    // A flat surface (first air Y) at the given height across a rectangle of columns.
    private static Dictionary<Column, int> FlatSurface(int minX, int minZ, int maxX, int maxZ, int top)
    {
        var d = new Dictionary<Column, int>();
        for (var x = minX; x <= maxX; x++)
        for (var z = minZ; z <= maxZ; z++)
            d[(x, z)] = top;
        return d;
    }

    [Test]
    public async Task The_goal_plate_is_buried_and_its_chest_stands_on_the_ground()
    {
        // Two different depths, which is why they are two stamps. The plate goes into the terrain, far
        // enough down that a shaft meets rock before daylight; the chest is a supply a defender walks up to,
        // so it stands on the ground beside the monument rather than in the space under it, where whole
        // terrain would cover it. A destroyable takes both.
        var w = new VoxelWorld();
        var surf = FlatSurface(0, 0, 20, 20, top: 21);       // first air Y 21, so the ground's top block is 20
        for (var x = 8; x <= 12; x++)
        for (var z = 8; z <= 12; z++)
        for (var y = 0; y <= 20; y++)
            w.SetBlock(x, y, z, Blocks.Stone);               // ordinary terrain for the plate to be cut into

        PlacePlate(w, ObjectiveFootprint.PlateUnder((10, 10), groundTop: 21));
        PlaceGoalChest(w, surf, new ColumnRect(8, 8, 13, 13));

        await Assert.That(w.GetBlock(8, 21 - 1 - ObjectiveFootprint.PlateDepth, 8).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(10, 21, 10).Id).IsEqualTo(Blocks.Chest);   // standing on the ground
        await Assert.That(w.GetBlock(10, 22, 10).Id).IsEqualTo(Blocks.Air);     // the lid can open
        // and the ground the chest stands on is whole, rather than a hole where the chest sits
        await Assert.That(w.GetBlock(10, 20, 10).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(w.GetBlock(10, 21 - ObjectiveFootprint.PlateDepth, 10).Id).IsEqualTo(Blocks.Stone);
    }

    [Test]
    public async Task Redstone_line_lays_wire_between_torch_ends_on_the_surface()
    {
        var w = new VoxelWorld();
        var surf = FlatSurface(0, 0, 20, 5, top: 9);
        // A row along x from (4,3) to (9,3).
        Placer.Place(w, new WorldProvenance().Grounded(surf), RedstoneLineRecipe.Build(new((-2, 0), (3, 0), null)), new Placement(new Frame((6, 3)), new Height.Local(0)), RecordFixtures.Built);

        await Assert.That(w.GetBlock(4, 9, 3).Id).IsEqualTo(Blocks.RedstoneTorch);   // end
        await Assert.That(w.GetBlock(9, 9, 3).Id).IsEqualTo(Blocks.RedstoneTorch);   // end
        await Assert.That(w.GetBlock(5, 9, 3).Id).IsEqualTo(Blocks.RedstoneWire);    // interior
        await Assert.That(w.GetBlock(8, 9, 3).Id).IsEqualTo(Blocks.RedstoneWire);
        // wire is laid at full signal strength (data = power level)
        await Assert.That(w.GetBlock(5, 9, 3).Data).IsEqualTo(15);
        // sits on top of the surface (y = surface top), not below it
        await Assert.That(w.GetBlock(6, 8, 3).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task Iron_cube_is_a_span_cube_resting_on_the_surface_over_its_own_corner()
    {
        var span = RoomFrames.IronSpan;
        var w = new VoxelWorld();
        var surf = FlatSurface(-4, -4, 8, 8, top: 13);
        var (cx, cz) = new ColumnRect(1, 2, 1 + span, 2 + span).Centre;
        Placer.Place(w, new WorldProvenance().Grounded(surf), IronCubeRecipe.Build(new(span)), new Placement(new Frame((cx, cz)), Height.OnGround), RecordFixtures.Built);

        // The corner is where the resolver seated it, and the cube runs span blocks from there on all three
        // axes with its base on the surface.
        await Assert.That(w.GetBlock(1, 13, 2).Id).IsEqualTo(Blocks.IronBlock);                  // base corner
        await Assert.That(w.GetBlock(span, 13 + span - 1, span + 1).Id).IsEqualTo(Blocks.IronBlock);  // top far
        await Assert.That(w.GetBlock(1, 13 + span, 2).Id).IsEqualTo(Blocks.Air);                 // above it
        await Assert.That(w.GetBlock(0, 13, 2).Id).IsEqualTo(Blocks.Air);                        // outside
        await Assert.That(w.GetBlock(1 + span, 13, 2).Id).IsEqualTo(Blocks.Air);                 // past the far face
    }

    /// <summary>No solved ground at all, which makes <c>WallTop</c> fall back to the plan tier's own
    /// <c>topY</c> verbatim — the height the two tests below are about.</summary>
    private static readonly IReadOnlyDictionary<Column, int> NoSurface =
        new Dictionary<Column, int>();

    /// <summary>Ground rising 9 → 12 along a wall's own run, which is the shape that put the barrier under
    /// the terrain before the height came off the solved surface.</summary>
    private static Dictionary<Column, int> RisingUnderTheWall()
    {
        var surface = new Dictionary<Column, int>();
        for (var x = -30; x < -20; x++)
        for (var z = 39; z < 41; z++)
            surface[(x, z)] = x < -25 ? 9 : 12;
        return surface;
    }

    [Test]
    public async Task Wall_takes_its_height_from_the_solved_ground_rather_than_the_plans_own_number()
    {
        var w = new VoxelWorld();
        // The plan drew the approach at a surface that puts topY at 11. The relief then lifted the seam to
        // 12, and a wall laid to 11 would be buried under the ground it is meant to bar.
        var top = StampWall(w, RisingUnderTheWall(), Box(-30, 39, -20, 41), topY: 11);

        await Assert.That(top).IsEqualTo(12 + RoomFrames.WallCourses - 1);
        await Assert.That(w.GetBlock(-21, 12, 39).Id).IsEqualTo(Blocks.Bedrock);   // over the high ground
        await Assert.That(w.GetBlock(-21, 14, 39).Id).IsEqualTo(Blocks.Bedrock);   // three courses of it
        await Assert.That(w.GetBlock(-21, 15, 39).Id).IsEqualTo(Blocks.Air);       // and nothing over the bedrock
    }

    [Test]
    public async Task Wall_top_is_one_level_over_its_whole_run_and_the_low_end_stands_taller()
    {
        var w = new VoxelWorld();
        var surface = RisingUnderTheWall();
        var top = StampWall(w, surface, Box(-30, 39, -20, 41), topY: 11);

        // Level end to end — it does not step down with the ground, which would read as a curved wall.
        await Assert.That(w.GetBlock(-30, top, 39).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(-21, top, 39).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(-30, top + 1, 39).Id).IsEqualTo(Blocks.Air);
        await Assert.That(w.GetBlock(-21, top + 1, 39).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task Wall_rises_bedrock_from_zero_to_the_top_height_inclusive()
    {
        var w = new VoxelWorld();
        // Footprint 2 thick across z, 10 wide across x; top at y=13.
        StampWall(w, NoSurface, Box(-30, 39, -20, 41), topY: 13);

        await Assert.That(w.GetBlock(-30, 0, 39).Id).IsEqualTo(Blocks.Bedrock);    // reaches the floor
        await Assert.That(w.GetBlock(-25, 13, 40).Id).IsEqualTo(Blocks.Bedrock);   // top bedrock course
        // 2 thick across the seam (z 39,40); z=41 is the exclusive bound.
        await Assert.That(w.GetBlock(-25, 5, 40).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(-25, 5, 41).Id).IsEqualTo(Blocks.Air);
        // full width across x, exclusive at maxX.
        await Assert.That(w.GetBlock(-21, 5, 39).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(-20, 5, 39).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task Wall_is_bedrock_to_its_top_and_nothing_over_it()
    {
        var w = new VoxelWorld();
        StampWall(w, NoSurface, Box(-30, 39, -20, 41), topY: 13);

        for (var x = -30; x < -20; x++)
        for (var z = 39; z < 41; z++)
        {
            await Assert.That(w.GetBlock(x, 13, z).Id).IsEqualTo(Blocks.Bedrock);
            await Assert.That(w.GetBlock(x, 14, z).Id).IsEqualTo(Blocks.Air);
        }
    }

    /// <summary>The columns of a box, max-exclusive — the cells a wall's line fills along a grid line.</summary>
    private static List<Column> Box(int minX, int minZ, int maxX, int maxZ)
    {
        var cells = new List<Column>();
        for (var x = minX; x < maxX; x++)
        for (var z = minZ; z < maxZ; z++)
            cells.Add((x, z));
        return cells;
    }

    [Test]
    public async Task Platform_is_a_5x5_bedrock_plate_three_courses_beneath_the_ground()
    {
        var w = new VoxelWorld();
        PlacePlate(w, ObjectiveFootprint.PlateUnder((0, 0), groundTop: 20));

        // Three courses below the ground's own top block (19 - 3 = 16), full 5×5 footprint.
        for (var x = -2; x <= 2; x++)
        for (var z = -2; z <= 2; z++)
            await Assert.That(w.GetBlock(x, 16, z).Id).IsEqualTo(Blocks.Bedrock);

        // Nothing at the ground's own surface course, and nothing a course further down either — one
        // course is the whole of the plate.
        await Assert.That(w.GetBlock(0, 19, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(w.GetBlock(0, 15, 0).Id).IsEqualTo(Blocks.Air);
        // Outside the 5×5 footprint, nothing is touched even at the plate's own course.
        await Assert.That(w.GetBlock(3, 16, 0).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>The chest stands on the ground at the footprint's centre, beside the monument, with the
    /// course over it carved so the lid can open. The space the plate's depth opens is not where it goes:
    /// three courses down under whole terrain is a supply nobody can see or reach.</summary>
    [Test]
    public async Task The_defence_chest_stands_on_the_ground()
    {
        var w = new VoxelWorld();
        var surf = FlatSurface(-10, -10, 10, 10, top: 20);   // first air Y 20
        PlaceGoalChest(w, surf, new ColumnRect(-2, -2, 3, 3));

        await Assert.That(w.GetBlock(0, 20, 0).Id).IsEqualTo(Blocks.Chest);    // on the ground's own surface
        await Assert.That(w.GetBlock(0, 21, 0).Id).IsEqualTo(Blocks.Air);      // the lid's own air
        await Assert.That(w.GetBlock(1, 20, 0).Id).IsEqualTo(Blocks.Air);      // one chest, not a row
    }

    /// <summary><b>The plate and the chest are two stamps, because only one of them is a destroyable's.</b>
    /// A core is won by digging under it until its lava leaks, so bedrock at a fixed depth is a floor laid
    /// across the objective's own rules (the author's ruling) — but every goal a team defends is worth
    /// supplying, so the chest is stamped under both.</summary>
    [Test]
    public async Task The_plate_lays_no_chest_and_the_chest_lays_no_plate()
    {
        var surf = FlatSurface(-10, -10, 10, 10, top: 20);

        var plateOnly = new VoxelWorld();
        PlacePlate(plateOnly, ObjectiveFootprint.PlateUnder((0, 0), groundTop: 20));
        await Assert.That(plateOnly.GetBlock(0, 16, 0).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(plateOnly.GetBlock(0, 20, 0).Id).IsEqualTo(Blocks.Air)
            .Because("a core takes this stamp's opposite number and no plate");

        var chestOnly = new VoxelWorld();
        PlaceGoalChest(chestOnly, surf, new ColumnRect(-2, -2, 3, 3));
        await Assert.That(chestOnly.GetBlock(0, 20, 0).Id).IsEqualTo(Blocks.Chest);
        await Assert.That(chestOnly.GetBlock(0, 16, 0).Id).IsEqualTo(Blocks.Air)
            .Because("the terrain under a core is the dig its float/leak pair asks for");
    }

    [Test]
    public async Task Platform_noops_when_the_terrain_is_too_shallow_to_bury_a_course_under()
    {
        var w = new VoxelWorld();
        PlacePlate(w, ObjectiveFootprint.PlateUnder((0, 0), groundTop: 3));

        await Assert.That(w.GetBlock(0, 0, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(w.IsEmpty).IsTrue();      // no plate means no chest either
    }

    private static int StampWall(VoxelWorld world, IReadOnlyDictionary<Column, int> surface,
                                 IReadOnlyCollection<Column> cells, int topY)
    {
        var top = WallSite.WallTop(surface, cells, topY);
        Placer.Place(world, new WorldProvenance(), WallRecipe.Build(new([.. cells.Select(cell => new ColumnCourse((Column)cell, 0))], top)),
            new Placement(new Frame((0, 0)), new Height.Absolute(0)), RecordFixtures.Built);
        return top;
    }

    private static void PlacePlate(VoxelWorld world, BlockCuboid plate)
    {
        var (x, z) = plate.Footprint.Centre;
        Placer.Place(world, new WorldProvenance(), new Stamp([DestroyableRecipe.Plate(0)]), new Placement(new Frame((x, z)), new Height.Absolute(plate.MinY)), RecordFixtures.Built);
    }

    private static void PlaceGoalChest(VoxelWorld world, IReadOnlyDictionary<Column, int> surface, ColumnRect footprint)
    {
        var (x, z) = footprint.Centre;
        Placer.Place(world, new WorldProvenance().Grounded(surface), ChestRecipe.Build(new(SeedFolder.Loadout(ChestLoadouts.Defense), null)), new Placement(new Frame((x, z)), Height.OnGround), RecordFixtures.Built);
    }
}
