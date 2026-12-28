using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Which step of a record a failed judgement names, and what a floating object is told.</summary>
public sealed class IntroducedTests
{
    private static readonly PieceId Lamp = new(PieceKinds.Object, "lamp", 0);
    private static readonly PieceId Lintel = new(PieceKinds.Shape, "arch-lintel", 0);

    private static (VoxelWorld World, WorldProvenance Record) Ground()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(-5, -5, 5, 5, 0, 9);
        for (var x = -5; x <= 5; x++)
            for (var z = -5; z <= 5; z++)
                for (var y = 0; y <= 9; y++) world.SetBlock(x, y, z, Blocks.Stone);
        return (world, record);
    }

    private static void Lay(VoxelWorld world, WorldProvenance record, int x, int y, PieceId owner, string stage)
    {
        record.Stage = stage;
        record.LayRect(x, 0, x, 0, y, y, owner);
        world.SetBlock(x, y, 0, Blocks.Stone);
    }

    private static Judgement Held(Space space) =>
        CriteriaCatalogue.Judge(space, PieceCriteria.PieceHeld).Single(judgement => !judgement.Met);

    [Test]
    public async Task A_complaint_names_the_last_step_that_laid_a_block_it_names_and_its_stage()
    {
        var (world, record) = Ground();
        Lay(world, record, 0, 20, Lintel, BuildStages.Populate);
        Lay(world, record, 3, 9, new PieceId(PieceKinds.Shape, "later", 0), BuildStages.Fluids);

        var finding = Held(new Space(record, world)).Raised();

        await Assert.That((finding.Step, finding.Stage)).IsEqualTo(((int?)2, BuildStages.Populate));
    }

    [Test]
    public async Task A_complaint_naming_no_block_leaves_the_step_empty()
    {
        var finding = new Judgement(PieceCriteria.PieceHeld, Subject.Map, false, [], null).Raised();

        await Assert.That((finding.Step, finding.Stage)).IsEqualTo(((int?)null, (string?)null));
    }

    [Test]
    public async Task A_block_taken_away_names_the_step_that_took_it()
    {
        var (_, record) = Ground();
        record.AddStep(new BuildStep(BuildStages.Caves, BuildOperations.Lay, new PieceId(PieceKinds.Carve, "way", 0))
            { Removed = [new StepPart(null, new Dictionary<Column, CourseSet> { [(0, 0)] = CourseSet.Span(9, 9) })] });

        await Assert.That(new Space(record).LastStepAt((0, 9, 0))!.Stage).IsEqualTo(BuildStages.Caves);
    }

    [Test]
    public async Task A_path_over_older_ground_is_named_by_its_own_step()
    {
        var (_, record) = Ground();
        var path = new PieceId(PieceKinds.Path, "road", 0);
        record.AddStep(new BuildStep(BuildStages.Fluids, BuildOperations.Lay, path)
            { Coloured = [new StepPart(null, new Dictionary<Column, CourseSet> { [(0, 0)] = CourseSet.Span(9, 9) })] });

        var step = Introduced.By(new Space(record), new Subject(path), null, [(0, 9, 0)]);

        await Assert.That(step!.Stage).IsEqualTo(BuildStages.Fluids);
    }

    [Test]
    public async Task The_upper_of_two_floating_lamps_is_offered_no_height()
    {
        var (world, record) = Ground();
        var (low, high) = (new PieceId(PieceKinds.Object, "low", 0), new PieceId(PieceKinds.Object, "high", 0));
        foreach (var (lamp, y) in new[] { (low, 12), (high, 15) })
        {
            record.List(new Piece(lamp, new Placement(new Frame((0, 0)), new Height.Absolute(y))));
            record.LayRect(0, 0, 0, 0, y, y, lamp);
            world.SetBlock(0, y, 0, Blocks.Stone);
        }
        var space = new Space(record, world, Surface: ColumnRect.FromLast(-5, -5, 5, 5).Cells().ToDictionary(cell => cell, _ => 10));

        var judged = CriteriaCatalogue.Judge(space, PieceCriteria.PieceHeld).Where(judgement => !judgement.Met).ToList();

        await Assert.That(judged.Single(judgement => judgement.Subject.Piece == high).Suggestions ?? [])
            .DoesNotContain(edit => edit.Path == "dressing.pieces[high].height");
        await Assert.That(judged.Single(judgement => judgement.Subject.Piece == low).Suggestions!.Select(edit => edit.Path))
            .Contains("dressing.pieces[low].height");
    }

    [Test]
    public async Task A_floating_object_says_the_air_under_it_and_the_height_that_stands_it_ahead_of_any_move()
    {
        var (world, record) = Ground();
        record.List(new Piece(Lamp, new Placement(new Frame((0, 0)), new Height.Absolute(12))));
        record.Stage = BuildStages.Populate;
        record.LayRect(0, 0, 0, 0, 12, 12, Lamp);
        world.SetBlock(0, 12, 0, Blocks.Stone);
        var space = new Space(record, world, Surface: ColumnRect.FromLast(-5, -5, 5, 5).Cells().ToDictionary(cell => cell, _ => 10));

        var judgement = Held(space);

        await Assert.That(judgement.Says).Contains("2 blocks of air under it");
        await Assert.That(judgement.Suggestions![0].Path).IsEqualTo("dressing.pieces[lamp].height");
        await Assert.That(judgement.Suggestions[0].Value.GetRawText()).IsEqualTo("""{"at":10}""");
    }
}
