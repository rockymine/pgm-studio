using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class BlockCriteriaTests
{
    private static readonly PieceId Ground = new(PieceKinds.Shape, "ground", 0);

    // One stone column 0..5 at (0, 0), laid by the shapes step.
    private static (VoxelWorld World, WorldProvenance Record) Column()
    {
        var world = new VoxelWorld();
        for (var y = 0; y <= 5; y++) world.SetBlock(0, y, 0, Blocks.Stone);
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 5, Ground);
        return (world, record);
    }

    private static int Faults(VoxelWorld world, WorldProvenance record, Criterion criterion) =>
        CriteriaCatalogue.Judge(new Space(record, world), criterion).Single().Where.Count;

    [Test]
    public async Task Ground_stone_no_stated_theme_painted_is_unpainted_and_painted_stone_is_not()
    {
        var (world, record) = Column();
        await Assert.That(Faults(world, record, BlockCriteria.GroundPainted)).IsEqualTo(1);

        record.Paint([(0, 0)], 5, 5, PieceDefaults.Theme);
        await Assert.That(Faults(world, record, BlockCriteria.GroundPainted)).IsEqualTo(1);

        record.Paint([(0, 0)], 5, 5, "meadow");
        await Assert.That(Faults(world, record, BlockCriteria.GroundPainted)).IsEqualTo(0);
    }

    [Test]
    public async Task Ground_a_path_coloured_is_painted()
    {
        var (world, record) = Column();
        record.Lay(0, 0, 5, 5, new PieceId(PieceKinds.Path, "lane", 0));

        await Assert.That(Faults(world, record, BlockCriteria.GroundPainted)).IsEqualTo(0);
    }

    [Test]
    public async Task Bedrock_in_a_spawn_house_is_at_fault_and_in_a_defense_wall_or_the_floor_is_not()
    {
        var (world, record) = Column();
        world.SetBlock(0, 0, 0, Blocks.Bedrock);
        world.SetBlock(1, 6, 0, Blocks.Bedrock);
        world.SetBlock(2, 6, 0, Blocks.Bedrock);
        record.Lay([(1, 0)], 6, 6, new PieceId(PieceKinds.Spawn, "spawn-1", 0), StampParts.House);
        record.Lay([(2, 0)], 6, 6, new PieceId(PieceKinds.Wall, "0", 0), StampParts.Wall);

        var faults = CriteriaCatalogue.Judge(new Space(record, world), BlockCriteria.BedrockWhereAllowed).Single().Where;
        await Assert.That(faults).IsEquivalentTo(new BlockPlace[] { (1, 6, 0) });
    }

    [Test]
    public async Task Grass_on_grass_is_at_fault_and_grass_on_dirt_is_not()
    {
        var (world, record) = Column();
        world.SetBlock(0, 4, 0, Blocks.Dirt);
        world.SetBlock(0, 5, 0, Blocks.Grass);
        await Assert.That(Faults(world, record, BlockCriteria.SurfaceOneCourse)).IsEqualTo(0);

        world.SetBlock(0, 4, 0, Blocks.Grass);
        await Assert.That(Faults(world, record, BlockCriteria.SurfaceOneCourse)).IsEqualTo(1);
    }

    [Test]
    public async Task Grass_and_podzol_under_dirt_or_a_house_are_at_fault_and_under_snow_and_leaves_are_not()
    {
        var (world, record) = Column();
        world.SetBlock(0, 5, 0, Blocks.Dirt);
        world.SetBlock(0, 4, 0, Blocks.Grass);
        record.Paint([(0, 0)], 4, 4, "meadow");
        var fault = CriteriaCatalogue.Judge(new Space(record, world), BlockCriteria.SurfaceOneCourse).Single();
        await Assert.That(fault.Where).IsEquivalentTo(new BlockPlace[] { (0, 4, 0) });
        await Assert.That(fault.Says).Contains("meadow");

        world.SetBlock(0, 4, 0, Blocks.Dirt, 2);
        await Assert.That(Faults(world, record, BlockCriteria.SurfaceOneCourse)).IsEqualTo(1);

        world.SetBlock(0, 4, 0, Blocks.Dirt);
        world.SetBlock(0, 5, 0, Blocks.Grass);
        world.SetBlock(0, 6, 0, Blocks.Planks);
        record.Lay([(0, 0)], 6, 6, new PieceId(PieceKinds.House, "hut", 0));
        await Assert.That(Faults(world, record, BlockCriteria.SurfaceOneCourse)).IsEqualTo(1);

        foreach (var over in new[] { Blocks.SnowBlock, Blocks.SnowLayer, Blocks.Leaves, Blocks.TallGrass })
        {
            world.SetBlock(0, 6, 0, over);
            await Assert.That(Faults(world, record, BlockCriteria.SurfaceOneCourse)).IsEqualTo(0);
        }
    }

    [Test]
    public async Task Ice_seen_over_snow_is_at_fault_at_the_top_and_below_it_and_hidden_it_is_not()
    {
        var (world, record) = Column();
        world.SetBlock(0, 4, 0, Blocks.Ice);
        world.SetBlock(0, 5, 0, Blocks.SnowBlock);
        await Assert.That(Faults(world, record, BlockCriteria.IceOffSnow)).IsEqualTo(0);

        world.SetBlock(0, 4, 0, Blocks.SnowBlock);
        world.SetBlock(0, 5, 0, Blocks.PackedIce);
        await Assert.That(Faults(world, record, BlockCriteria.IceOffSnow)).IsEqualTo(1);

        world.SetBlock(0, 3, 0, Blocks.SnowBlock);
        world.SetBlock(0, 4, 0, Blocks.Ice);
        world.SetBlock(0, 5, 0, Blocks.SnowBlock);
        await Assert.That(Faults(world, record, BlockCriteria.IceOffSnow)).IsEqualTo(1);

        foreach (var side in new Column(0, 0).Beside()) world.SetBlock(side.X, 4, side.Z, Blocks.Stone);
        await Assert.That(Faults(world, record, BlockCriteria.IceOffSnow)).IsEqualTo(0);
    }

    [Test]
    [Arguments(1, 1)]
    [Arguments(3, 9)]
    [Arguments(5, 0)]
    public async Task A_square_of_ice_in_stone_is_at_fault_until_it_has_more_blocks_than_stone_at_its_sides(int side, int faults)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(0, 0, 9, 9, 0, 5);
        foreach (var cell in ColumnRect.FromSize(0, 0, 10, 10).Cells()) world.SetBlock(cell.X, 5, cell.Z, Blocks.Stone);
        foreach (var cell in ColumnRect.FromSize(2, 2, side, side).Cells()) world.SetBlock(cell.X, 5, cell.Z, Blocks.Ice);

        await Assert.That(Faults(world, record, BlockCriteria.IceTogether)).IsEqualTo(faults);
    }

    [Test]
    public async Task A_few_blocks_of_ice_beside_a_sheet_are_no_fault()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(0, 0, 9, 9, 0, 5);
        foreach (var cell in ColumnRect.FromSize(0, 0, 10, 10).Cells()) world.SetBlock(cell.X, 5, cell.Z, cell.X < 6 ? Blocks.Ice : Blocks.Stone);
        world.SetBlock(8, 5, 8, Blocks.Ice);

        await Assert.That(Faults(world, record, BlockCriteria.IceTogether)).IsEqualTo(0);
    }

    [Test]
    public async Task Floor_bedrock_open_above_and_an_enclosure_top_show_and_the_floor_side_a_roof_underside_and_a_defense_wall_do_not()
    {
        var (world, record) = Column();
        world.SetBlock(0, 0, 0, Blocks.Bedrock);
        world.SetBlock(3, 0, 0, Blocks.Bedrock);
        record.Lay(3, 0, 0, 0, Ground);
        world.SetBlock(1, 6, 0, Blocks.Bedrock);
        world.SetBlock(2, 6, 0, Blocks.Bedrock);
        record.Lay([(1, 0)], 6, 6, new PieceId(PieceKinds.Enclosure, "hall", 0));
        record.Lay([(2, 0)], 6, 6, new PieceId(PieceKinds.Wall, "0", 0), StampParts.Wall);

        world.SetBlock(5, 9, 0, Blocks.Bedrock);
        world.SetBlock(5, 10, 0, Blocks.Stone);
        world.SetBlock(4, 9, 0, Blocks.Stone);
        world.SetBlock(6, 9, 0, Blocks.Stone);
        world.SetBlock(5, 9, 1, Blocks.Stone);
        world.SetBlock(5, 9, -1, Blocks.Stone);
        record.Lay([(5, 0)], 9, 9, new PieceId(PieceKinds.Enclosure, "hall", 0));

        var faults = CriteriaCatalogue.Judge(new Space(record, world), BlockCriteria.BedrockHidden).Single().Where;
        await Assert.That(faults).IsEquivalentTo(new BlockPlace[] { (3, 0, 0), (1, 6, 0) });
    }

    [Test]
    [Arguments(PieceKinds.Destroyable)]
    [Arguments(PieceKinds.ScoreBox)]
    public async Task Bedrock_of_a_monument_or_a_score_box_is_at_fault_where_it_shows_and_not_where_it_is_cased(string kind)
    {
        var (world, record) = Column();
        var cells = new List<Column>();
        for (var x = 0; x < 3; x++)
            for (var z = 0; z < 3; z++)
            {
                cells.Add((x, z));
                for (var y = 10; y <= 12; y++) world.SetBlock(x, y, z, Blocks.Obsidian);
            }
        record.Lay(cells, 10, 12, new PieceId(kind, "a", 0), StampParts.Body);
        world.SetBlock(1, 11, 1, Blocks.Bedrock);
        await Assert.That(Faults(world, record, BlockCriteria.BedrockHidden)).IsEqualTo(0);

        world.SetBlock(1, 12, 1, Blocks.Bedrock);
        await Assert.That(CriteriaCatalogue.Judge(new Space(record, world), BlockCriteria.BedrockHidden).Single().Where).IsEquivalentTo(new BlockPlace[] { (1, 12, 1) });
    }

    [Test]
    [Arguments(Blocks.Glass, 1)]
    [Arguments(Blocks.OakFence, 1)]
    [Arguments(Blocks.SnowLayer, 1)]
    [Arguments(Blocks.Stone, 0)]
    public async Task Bedrock_behind_a_block_an_eye_looks_through_is_seen(int over, int faults)
    {
        var (world, record) = Column();
        world.SetBlock(0, 0, 0, Blocks.Bedrock);
        world.SetBlock(0, 1, 0, over);

        await Assert.That(Faults(world, record, BlockCriteria.BedrockHidden)).IsEqualTo(faults);
    }

    [Test]
    public async Task A_lone_source_by_the_void_is_alone_and_one_beside_ground_faces_the_air()
    {
        var (world, record) = Column();
        world.SetBlock(0, 6, 0, Blocks.StationaryWater);
        record.Lay(0, 0, 6, 6, new PieceId(PieceKinds.Fluid, "pool", 0));
        int Count(Criterion criterion) => Faults(world, record, criterion);
        await Assert.That((Count(BlockCriteria.FluidHeld), Count(BlockCriteria.FluidNotAlone))).IsEqualTo((0, 1));

        world.SetBlock(1, 0, 0, Blocks.Stone);
        await Assert.That(Count(BlockCriteria.FluidHeld)).IsEqualTo(1);

        world.SetBlock(1, 5, 0, Blocks.StationaryWater);
        await Assert.That(Count(BlockCriteria.FluidHeld)).IsEqualTo(0);
    }

    // A torch at (1, 3, 0) with its support to the west (data 1) or below (data 5).
    [Test]
    [Arguments(Blocks.Stone, 0, 0)]
    [Arguments(Blocks.GlassPane, 0, 1)]
    [Arguments(Blocks.PackedIce, 0, 0)]
    [Arguments(Blocks.RedstoneBlock, 0, 0)]
    [Arguments(Blocks.Glowstone, 0, 1)]
    [Arguments(Blocks.Ice, 0, 1)]
    [Arguments(Blocks.SeaLantern, 0, 1)]
    [Arguments(Blocks.Tnt, 0, 1)]
    [Arguments(Blocks.Beacon, 0, 1)]
    [Arguments(Blocks.Glass, 0, 1)]
    [Arguments(Blocks.Leaves, 0, 1)]
    [Arguments(Blocks.OakFence, 0, 1)]
    [Arguments(Blocks.Air, 0, 1)]
    public async Task A_torch_hangs_only_on_a_full_block_that_is_not_glass(int support, int data, int faults)
    {
        var (world, record) = Column();
        world.SetBlock(0, 3, 0, support, data);
        world.SetBlock(1, 3, 0, Blocks.Torch, 1);
        record.Lay([(1, 0)], 3, 3, Ground);

        await Assert.That(Faults(world, record, BlockCriteria.TorchHeld)).IsEqualTo(faults);
    }

    [Test]
    [Arguments(Blocks.Stone, 0, 0)]
    [Arguments(Blocks.PackedIce, 0, 0)]
    [Arguments(Blocks.Glowstone, 0, 1)]
    [Arguments(Blocks.Ice, 0, 1)]
    [Arguments(Blocks.Glass, 0, 0)]
    [Arguments(Blocks.OakFence, 0, 0)]
    [Arguments(Blocks.CobblestoneWall, 0, 0)]
    [Arguments(Blocks.StoneSlab, 8, 0)]
    [Arguments(Blocks.OakStairs, 4, 0)]
    [Arguments(Blocks.StoneSlab, 0, 1)]
    [Arguments(Blocks.GlassPane, 0, 1)]
    [Arguments(Blocks.Leaves, 0, 1)]
    [Arguments(Blocks.Air, 0, 1)]
    public async Task A_torch_stands_on_a_full_top_a_fence_or_a_wall(int support, int data, int faults)
    {
        var (world, record) = Column();
        world.SetBlock(1, 2, 0, support, data);
        world.SetBlock(1, 3, 0, Blocks.RedstoneTorch, 5);
        record.Lay([(1, 0)], 3, 3, Ground);

        await Assert.That(Faults(world, record, BlockCriteria.TorchHeld)).IsEqualTo(faults);
    }
}
