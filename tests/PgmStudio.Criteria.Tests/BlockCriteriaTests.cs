using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class BlockCriteriaTests
{
    private static readonly StampId Ground = new(ThingKinds.Shape, "ground", 0);

    // One stone column 0..5 at (0, 0), laid by the shapes step.
    private static (VoxelWorld World, WorldProvenance Record) Column()
    {
        var world = new VoxelWorld();
        for (var y = 0; y <= 5; y++) world.SetBlock(0, y, 0, Blocks.Stone);
        var record = new WorldProvenance();
        record.Claim(0, 0, 0, 5, Ground);
        record.AddStep(new BuildStep("shapes", BuildStepKinds.Shapes, RecordFixtures.Courses([(0, 0)], 0, 5)));
        return (world, record);
    }

    private static int Faults(VoxelWorld world, WorldProvenance record, string criterion) =>
        BlockCriteria.Judge(world, record).Single(judgement => judgement.Criterion == criterion).Blocks.Count;

    [Test]
    public async Task Ground_stone_no_stated_theme_painted_is_unpainted_and_painted_stone_is_not()
    {
        var (world, record) = Column();
        await Assert.That(Faults(world, record, BlockCriteria.GroundPainted)).IsEqualTo(1);

        record.AddStep(new BuildStep("paint", BuildStepKinds.Paint, RecordFixtures.Courses([(0, 0)], 5, 5)) { Thing = CellPaint.DefaultName });
        await Assert.That(Faults(world, record, BlockCriteria.GroundPainted)).IsEqualTo(1);

        record.AddStep(new BuildStep("paint", BuildStepKinds.Paint, RecordFixtures.Courses([(0, 0)], 5, 5)) { Thing = "meadow" });
        await Assert.That(Faults(world, record, BlockCriteria.GroundPainted)).IsEqualTo(0);
    }

    [Test]
    public async Task Bedrock_in_a_spawn_house_is_at_fault_and_in_a_defense_wall_or_the_floor_is_not()
    {
        var (world, record) = Column();
        world.SetBlock(0, 0, 0, Blocks.Bedrock);
        world.SetBlock(1, 6, 0, Blocks.Bedrock);
        world.SetBlock(2, 6, 0, Blocks.Bedrock);
        record.Claim([(1, 0)], RecordFixtures.Courses([(1, 0)], 6, 6), new StampId(ThingKinds.Spawn, "spawn-1", 0), HouseRecipe.HousePart);
        record.Claim([(2, 0)], RecordFixtures.Courses([(2, 0)], 6, 6), new StampId(ThingKinds.Wall, "0", 0), StructureStamper.WallPart);

        var faults = BlockCriteria.Judge(world, record).Single(judgement => judgement.Criterion == BlockCriteria.BedrockWhereAllowed).Blocks;
        await Assert.That(faults).IsEquivalentTo([(1, 6, 0)]);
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
}
