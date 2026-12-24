using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Build;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Scan;
using PgmStudio.Intent;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>
/// Reading a built world back as per-column runs, and the two membership sets projected off them. The
/// invariant under every run case: a run covers a span that is solid throughout and one material throughout,
/// and the runs of a column partition exactly the solid blocks in it — so what these assert is where the
/// boundaries fall, not how many there happen to be. The membership cases assert the projection rather than a
/// second walk: what is in a set follows from the runs the same world reports.
/// </summary>
public sealed class WorldColumnsTests
{
    private static IReadOnlyList<ColumnRun> At(VoxelWorld world, int x, int z, BlockCuboid? within = null)
        => WorldColumns.Of(world, within).Where(column => column.X == x && column.Z == z)
                       .Select(column => column.Runs).FirstOrDefault() ?? [];

    [Test]
    public async Task One_material_to_the_surface_is_one_run()
    {
        var world = new VoxelWorld();
        for (var y = 0; y <= 63; y++) world.SetBlock(4, y, 6, 1);

        var runs = At(world, 4, 6);

        await Assert.That(runs.Count).IsEqualTo(1);
        await Assert.That(runs[0]).IsEqualTo(new ColumnRun(63, 0, 1, 0));
    }

    /// <summary>A run belongs to the segment it starts in, and a segment's top is open: a sculpture seated on
    /// the ground starts at the ground's top and is not the ground's, and a run starting outside every segment
    /// belongs to no layer.</summary>
    [Test]
    public async Task A_run_is_the_layer_s_it_starts_in_and_a_segment_s_top_is_not_its_own()
    {
        var world = new VoxelWorld();
        for (var y = 0; y <= 4; y++) world.SetBlock(0, y, 0, 1);      // the ground, [0, 5)
        for (var y = 5; y <= 7; y++) world.SetBlock(0, y, 0, 41);     // seated on it, at the ground's top
        for (var y = 20; y <= 22; y++) world.SetBlock(0, y, 0, 5);    // a deck, [20, 23)
        ColumnSegment[] segments = [new(0, 0, 0, 5, "ground"), new(0, 0, 20, 23, "deck")];

        var runs = LaidColumns.Attributed(world, segments).Single().Runs;

        await Assert.That(runs.Select(entry => (entry.Run.YBottom, entry.Layer)))
            .IsEquivalentTo(new (int, string?)[] { (20, "deck"), (5, null), (0, "ground") });
    }

    [Test]
    public async Task A_material_change_breaks_the_run_where_it_changes()
    {
        var world = new VoxelWorld();
        for (var y = 0; y <= 60; y++) world.SetBlock(0, y, 0, 1);    // stone
        for (var y = 61; y <= 63; y++) world.SetBlock(0, y, 0, 3);   // dirt over it

        var runs = At(world, 0, 0);

        // Top first, and the two spans touch: the dirt's bottom is one above the stone's top.
        await Assert.That(runs.Count).IsEqualTo(2);
        await Assert.That(runs[0]).IsEqualTo(new ColumnRun(63, 61, 3, 0));
        await Assert.That(runs[1]).IsEqualTo(new ColumnRun(60, 0, 1, 0));
    }

    [Test]
    public async Task The_data_nibble_breaks_a_run_the_same_way_the_id_does()
    {
        var world = new VoxelWorld();
        world.SetBlock(2, 10, 2, 35, 14);   // red wool
        world.SetBlock(2, 11, 2, 35, 5);    // green wool, same id

        var runs = At(world, 2, 2);

        await Assert.That(runs.Count).IsEqualTo(2);
        await Assert.That(runs[0]).IsEqualTo(new ColumnRun(11, 11, 35, 5));
        await Assert.That(runs[1]).IsEqualTo(new ColumnRun(10, 10, 35, 14));
    }

    [Test]
    public async Task A_span_floating_over_ground_keeps_both_of_its_parts()
    {
        var world = new VoxelWorld();
        for (var y = 0; y <= 40; y++) world.SetBlock(7, y, 7, 1);     // the ground
        for (var y = 60; y <= 62; y++) world.SetBlock(7, y, 7, 1);    // a bridge over it, same material

        var runs = At(world, 7, 7);

        // Same material either side of the air, so only the gap can separate them — the case a top-only
        // read loses entirely.
        await Assert.That(runs.Count).IsEqualTo(2);
        await Assert.That(runs[0]).IsEqualTo(new ColumnRun(62, 60, 1, 0));
        await Assert.That(runs[1]).IsEqualTo(new ColumnRun(40, 0, 1, 0));
    }

    [Test]
    public async Task A_run_survives_the_section_boundary_it_crosses()
    {
        // Sections are 16 blocks tall and allocated one at a time; a column filled across three of them is
        // still one span and must not be reported as three.
        var world = new VoxelWorld();
        for (var y = 20; y <= 60; y++) world.SetBlock(1, y, 1, 1);

        var runs = At(world, 1, 1);

        await Assert.That(runs.Count).IsEqualTo(1);
        await Assert.That(runs[0]).IsEqualTo(new ColumnRun(60, 20, 1, 0));
    }

    [Test]
    public async Task A_column_at_the_height_extremes_is_read_whole()
    {
        var world = new VoxelWorld();
        world.SetBlock(3, 0, 3, 7);                            // bedrock on the floor
        world.SetBlock(3, VoxelWorld.MaxHeight - 1, 3, 1);      // and a block at the ceiling

        var runs = At(world, 3, 3);

        await Assert.That(runs.Count).IsEqualTo(2);
        await Assert.That(runs[0]).IsEqualTo(new ColumnRun(255, 255, 1, 0));
        await Assert.That(runs[1]).IsEqualTo(new ColumnRun(0, 0, 7, 0));
    }

    [Test]
    public async Task An_empty_world_reads_as_no_columns()
    {
        await Assert.That(WorldColumns.Of(new VoxelWorld()).Any()).IsFalse();
    }

    [Test]
    public async Task A_column_holding_only_air_is_not_reported()
    {
        // Touching a chunk allocates it; nothing solid in the column means nothing to say about it.
        var world = new VoxelWorld();
        world.SetBlock(0, 10, 0, 1);

        var columns = WorldColumns.Of(world).ToList();

        await Assert.That(columns.Count).IsEqualTo(1);
        await Assert.That(columns[0].X).IsEqualTo(0);
        await Assert.That(columns[0].Z).IsEqualTo(0);
    }

    [Test]
    public async Task Negative_coordinates_read_back_at_the_positions_they_were_written()
    {
        var world = new VoxelWorld();
        world.SetBlock(-1, 5, -1, 1);
        world.SetBlock(-20, 5, -33, 1);

        var positions = WorldColumns.Of(world).Select(column => (column.X, column.Z)).ToList();

        await Assert.That(positions).Contains((-1, -1));
        await Assert.That(positions).Contains((-20, -33));
    }

    [Test]
    public async Task A_box_restricts_the_footprint_it_reads()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 10, 0, 1);
        world.SetBlock(30, 10, 30, 1);

        var inside = WorldColumns.Of(world, BlockCuboid.FromLast(0, 0, 0, 15, 255, 15))
                                 .Select(column => (column.X, column.Z)).ToList();

        await Assert.That(inside.Count).IsEqualTo(1);
        await Assert.That(inside[0]).IsEqualTo((0, 0));
    }

    [Test]
    public async Task A_box_clips_a_run_to_its_own_height_rather_than_dropping_it()
    {
        var world = new VoxelWorld();
        for (var y = 0; y <= 63; y++) world.SetBlock(5, y, 5, 1);

        var runs = At(world, 5, 5, BlockCuboid.FromLast(0, 20, 0, 15, 40, 15));

        await Assert.That(runs.Count).IsEqualTo(1);
        await Assert.That(runs[0]).IsEqualTo(new ColumnRun(40, 20, 1, 0));
    }

    [Test]
    public async Task The_same_world_reads_back_in_the_same_order_twice()
    {
        var world = new VoxelWorld();
        foreach (var (x, z) in new[] { (40, 40), (-16, 8), (0, 0), (17, -3) }) world.SetBlock(x, 10, z, 1);

        var first = WorldColumns.Of(world).Select(column => (column.X, column.Z)).ToList();
        var second = WorldColumns.Of(world).Select(column => (column.X, column.Z)).ToList();

        await Assert.That(first).IsEquivalentTo(second);
    }

    [Test]
    public async Task Every_solid_block_lands_in_exactly_one_run()
    {
        // The partition invariant, checked against the world itself rather than against a hand-counted
        // expectation: a stack with gaps, repeats and a material change in it.
        var world = new VoxelWorld();
        var solid = new HashSet<int>();
        foreach (var (from, to, id) in new[] { (0, 12, 1), (13, 20, 3), (34, 36, 1), (50, 50, 20) })
            for (var y = from; y <= to; y++) { world.SetBlock(9, y, 9, id); solid.Add(y); }

        var covered = new List<int>();
        foreach (var run in At(world, 9, 9))
            for (var y = run.YBottom; y <= run.YTopCourse; y++)
            {
                covered.Add(y);
                await Assert.That(world.GetBlock(9, y, 9)).IsEqualTo((run.BlockId, run.BlockData));
            }

        await Assert.That(covered.Count).IsEqualTo(solid.Count);          // nothing counted twice
        await Assert.That(covered.ToHashSet()).IsEquivalentTo(solid);     // and nothing missed
    }

    [Test]
    public async Task Surface_holds_exactly_the_columns_the_runs_report()
    {
        // The projection invariant: the membership set cannot know about a column the run read does not
        // yield, and cannot miss one it does.
        var world = new VoxelWorld();
        foreach (var (x, z, y) in new[] { (0, 0, 10), (-5, 12, 0), (33, -7, 200), (16, 16, 64) })
            world.SetBlock(x, y, z, 1);

        var (surface, _) = WorldColumns.Membership(world);

        await Assert.That(surface).IsEquivalentTo(
            WorldColumns.Of(world).Select(column => new Column(column.X, column.Z)).ToHashSet());
    }

    [Test]
    public async Task A_column_that_does_not_reach_the_floor_is_surface_but_not_Y0()
    {
        // The case that separates the two sets: a mass floating over void carries a surface a player stands
        // on and no block on the layer the void filter reads.
        var world = new VoxelWorld();
        for (var y = 40; y <= 44; y++) world.SetBlock(2, y, 3, 1);

        var (surface, y0) = WorldColumns.Membership(world);

        await Assert.That(surface).Contains((2, 3));
        await Assert.That(y0).DoesNotContain((2, 3));
    }

    [Test]
    public async Task A_column_grounded_under_a_gap_is_in_both_sets()
    {
        // Reading the topmost run would answer the bridge and miss the floor; the lowest run is what says
        // whether the column reaches Y=0 at all.
        var world = new VoxelWorld();
        for (var y = 0; y <= 30; y++) world.SetBlock(8, y, 9, 1);      // ground from the floor up
        for (var y = 55; y <= 57; y++) world.SetBlock(8, y, 9, 1);     // and a bridge over it

        var (surface, y0) = WorldColumns.Membership(world);

        await Assert.That(surface).Contains((8, 9));
        await Assert.That(y0).Contains((8, 9));
    }

    [Test]
    public async Task An_empty_world_has_no_columns_in_either_set()
    {
        var (surface, y0) = WorldColumns.Membership(new VoxelWorld());

        await Assert.That(surface.Count).IsEqualTo(0);
        await Assert.That(y0.Count).IsEqualTo(0);
    }

    /// <summary>A passed block is in neither set whatever it is made of, and a run it stands in the middle of is
    /// cut in two round it: a doorway of panes in a wall is the way through the wall.</summary>
    [Test]
    public async Task A_passed_block_is_taken_out_of_the_run_it_stands_in()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 0, 0, Blocks.Bedrock);
        for (var y = 1; y <= 4; y++) world.SetBlock(0, y, 0, Blocks.Stone);
        for (var y = 5; y <= 7; y++) world.SetBlock(0, y, 0, Blocks.StainedGlassPane);
        for (var y = 8; y <= 9; y++) world.SetBlock(0, y, 0, Blocks.Bedrock);
        ColumnSegment[] terrain = [new(0, 0, 1, 5, "ground")];

        var (walled, _, _, _) = LaidColumns.ForWalk(world, new WorldProvenance(), terrain);
        var (ground, props, _, _) = LaidColumns.ForWalk(world, new WorldProvenance(), terrain,
            new HashSet<BlockPlace> { (0, 5, 0), (0, 6, 0) });

        await Assert.That(walled.Any(run => run.YFloor <= 6 && run.YTopCourse >= 6)).IsTrue()
            .Because("unpassed, a pane is a wall");
        await Assert.That(ground.Select(run => (run.YFloor, run.YTopCourse)).OrderBy(run => run.YFloor))
            .IsEquivalentTo(new[] { (0, 0), (1, 4), (7, 7), (8, 9) });
        await Assert.That(props).IsEmpty();
    }

    /// <summary>Lava is not stood in: its run goes with the props, so neither its top nor the bed under it is
    /// a place, where water's run stays ground a player swims.</summary>
    [Test]
    public async Task A_walk_stands_on_water_and_never_in_lava()
    {
        var world = new VoxelWorld();
        foreach (var x in new[] { 0, 1 })
        {
            world.SetBlock(x, 0, 0, Blocks.Bedrock);
            for (var y = 1; y < 6; y++) world.SetBlock(x, y, 0, Blocks.Stone);
            for (var y = 6; y < 8; y++) world.SetBlock(x, y, 0, x == 0 ? Blocks.StationaryWater : Blocks.StationaryLava);
        }
        ColumnSegment[] terrain = [new(0, 0, 1, 6, "ground"), new(1, 0, 1, 6, "ground")];

        var (ground, props, water, _) = LaidColumns.ForWalk(world, new WorldProvenance(), terrain);

        await Assert.That(ground.Any(run => run.X == 0 && run.YTopCourse == 7)).IsTrue();
        await Assert.That(ground.Any(run => run.X == 1 && run.YTopCourse == 7)).IsFalse();
        await Assert.That(props.Any(run => run.X == 1 && run.YFloor == 6 && run.YTopCourse == 7)).IsTrue();
        await Assert.That(water).IsEquivalentTo(new Column[] { (0, 0) }).Because("water is swum, and lava is not water");
    }

    [Test]
    public async Task A_walk_takes_a_trees_blocks_apart_from_the_ground_they_stand_in()
    {
        // Terrain laid [1, 11) over bedrock at (0, 0), a trunk of logs over it to 16 and leaves to 18; a crown
        // cell of leaves over void at (1, 0); a house wall on ground at (2, 0), which a Structure claim keeps
        // whole; and ground with nothing claimed at (3, 0).
        var world = new VoxelWorld();
        foreach (var x in new[] { 0, 2, 3 })
        {
            world.SetBlock(x, 0, 0, Blocks.Bedrock);
            for (var y = 1; y < 11; y++) world.SetBlock(x, y, 0, Blocks.Stone);
        }
        for (var y = 11; y <= 16; y++) world.SetBlock(0, y, 0, Blocks.Log);
        for (var y = 17; y <= 18; y++) world.SetBlock(0, y, 0, Blocks.Leaves);
        for (var y = 16; y <= 18; y++) world.SetBlock(1, y, 0, Blocks.Leaves);
        for (var y = 11; y <= 14; y++) world.SetBlock(2, y, 0, Blocks.Planks);

        var provenance = new WorldProvenance();
        provenance.Lay(2, 0, 11, 14, new PieceId("house", "h1", 0));
        provenance.Lay(0, 0, 11, 18, new PieceId("tree", "oak", 0));
        provenance.Lay(1, 0, 16, 18, new PieceId("tree", "oak", 0));
        ColumnSegment[] terrain =
            [new(0, 0, 1, 11, "ground"), new(2, 0, 1, 11, "ground"), new(3, 0, 1, 11, "ground")];

        var (ground, props, _, _) = LaidColumns.ForWalk(world, provenance, terrain);

        // Every solid block is in exactly one of the two, and the tree's are the props.
        await Assert.That(props.OrderBy(span => span.X).ThenBy(span => span.YFloor))
            .IsEquivalentTo(new[] { (0, 0, 11, 16), (0, 0, 17, 18), (1, 0, 16, 18) });
        await Assert.That(ground.Where(span => span.X == 0).Select(span => (span.YFloor, span.YTopCourse)))
            .IsEquivalentTo(new[] { (0, 0), (1, 10) });
        await Assert.That(ground.Where(span => span.X == 2).Max(span => span.YTopCourse)).IsEqualTo(14);
        await Assert.That(ground.Any(span => span.X == 1)).IsFalse();
    }

    [Test]
    public async Task A_walk_stands_in_what_a_player_walks_through_rather_than_on_it()
    {
        // Stone [1, 6) under each of four columns, then a ladder, an oak door, a tuft of grass and a fence on
        // top. The first three are air to the walk; the fence is a block a player stands on.
        var world = new VoxelWorld();
        var tops = new[] { 65, 64, 31, 85 };
        for (var x = 0; x < tops.Length; x++)
        {
            for (var y = 1; y < 6; y++) world.SetBlock(x, y, 0, Blocks.Stone);
            world.SetBlock(x, 6, 0, tops[x]);
        }
        ColumnSegment[] terrain = [.. Enumerable.Range(0, tops.Length).Select(x => new ColumnSegment(x, 0, 1, 6, "ground"))];

        var (ground, props, _, lifts) = LaidColumns.ForWalk(world, new WorldProvenance(), terrain);

        for (var x = 0; x < 3; x++)
            await Assert.That(ground.Where(run => run.X == x).Max(run => run.YTopCourse)).IsEqualTo(5).Because($"column {x}");
        await Assert.That(ground.Where(run => run.X == 3).Max(run => run.YTopCourse)).IsEqualTo(6);
        await Assert.That(props).IsEmpty();
        await Assert.That(lifts).IsEquivalentTo(new[] { (0, 0, WalkLift.Climbed(6, 6)) }).Because("the ladder is climbed");
    }

    [Test]
    public async Task A_run_of_water_is_swum_up_to_its_surface()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 0, 0, Blocks.Stone);
        for (var y = 1; y <= 8; y++) world.SetBlock(0, y, 0, Blocks.StationaryWater);

        var (_, _, _, lifts) = LaidColumns.ForWalk(world, new WorldProvenance(), [new ColumnSegment(0, 0, 0, 1, "ground")]);

        await Assert.That(lifts).IsEquivalentTo(new[] { (0, 0, new WalkLift(1, 9)) });
    }

    /// <summary>A slab on a sketch layer, a lamp on a layer of its own over it, and a post no layer laid.</summary>
    [Test]
    public async Task The_ground_is_what_a_layer_laid_that_is_no_thing()
    {
        var world = new VoxelWorld();
        for (var y = 0; y < 3; y++) world.SetBlock(0, y, 0, Blocks.Stone);
        world.SetBlock(0, 5, 0, Blocks.Glowstone);
        world.SetBlock(4, 0, 0, Blocks.Stone);
        var built = new BuiltWorld(world, 0, 3, 0, Standing.Stated(new MapIntent()), new WorldProvenance(), RoomShells.BuiltIn,
            Columns: [new ColumnSegment(0, 0, 0, 3, "ground"), new ColumnSegment(0, 0, 5, 6, "lamp")],
            PieceLayers: new HashSet<string> { "lamp" });

        await Assert.That(LaidColumns.Ground(built)!).IsEquivalentTo(new BlockPlace[] { (0, 0, 0), (0, 1, 0), (0, 2, 0) });
        await Assert.That(LaidColumns.Ground(built with { Columns = null })).IsNull();
    }
}
