using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>The build record answers a block: who owns it, which step laid it and which step coloured it last.</summary>
public sealed class WorldProvenanceTests
{
    private static readonly PieceId Wall = new(PieceKinds.Wall, "w", 0);

    [Test]
    public async Task A_painted_block_keeps_its_owner_and_answers_the_step_that_coloured_it_last()
    {
        var record = new WorldProvenance();
        record.Lay(5, 5, 24, 24, Wall, "bedrock");
        record.Paint([(5, 5)], 10, 30, "meadow", "fill");
        record.Paint([(5, 5)], 24, 24, "sand", "surface");

        var block = record.BlockAt(5, 24, 5)!.Value;
        await Assert.That((block.Piece, block.Part, block.Laid.Index)).IsEqualTo((Wall, "bedrock", 0));
        await Assert.That((block.Coloured!.Index, block.LastTouched)).IsEqualTo((2, "paint:sand#0 surface"));
        await Assert.That(block.Name).IsEqualTo("wall:w#0 bedrock, paint:sand#0 surface");
        await Assert.That(record.BlockAt(5, 28, 5)).IsNull().Because("paint owns nothing");
    }

    [Test]
    public async Task A_block_laid_over_paint_has_no_colour()
    {
        var record = new WorldProvenance();
        record.Lay(5, 5, 0, 9);
        record.Paint([(5, 5)], 0, 9, "meadow");
        record.Lay(5, 5, 9, 9, Wall);

        await Assert.That(record.BlockAt(5, 8, 5)?.Coloured?.Piece.Unit).IsEqualTo("meadow");
        await Assert.That(record.BlockAt(5, 9, 5)?.Coloured).IsNull();
    }

    [Test]
    public async Task A_step_takes_its_place_in_build_order()
    {
        var record = new WorldProvenance();
        record.Lay(5, 5, 0, 9);
        record.Stage = BuildStages.GamePieces;
        record.Lay(5, 5, 10, 12, Wall);

        await Assert.That(record.Steps.Select(step => (step.Index, step.Stage, step.Piece))).IsEquivalentTo(
            new[] { (0, BuildStages.Ground, RecordFixtures.Ground), (1, BuildStages.GamePieces, Wall) }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_cloud_owns_its_blocks_and_the_top_read_can_pass_under_it()
    {
        var record = new WorldProvenance();
        var cloud = new PieceId(PieceKinds.Cloud, "puff", 0);
        record.Lay(5, 5, 0, 9);
        record.Lay(5, 5, 40, 42, cloud);

        await Assert.That(record.BlockAt(5, 41, 5)?.Piece).IsEqualTo(cloud);
        await Assert.That(record.TopAt(5, 5)?.Piece).IsEqualTo(cloud);
        await Assert.That(record.TopAt(5, 5, held => held.Piece != cloud)?.Piece.OfTheGround).IsTrue();
    }

    [Test]
    public async Task A_block_laid_over_belongs_only_to_its_last_writer_and_the_steps_keep_both()
    {
        var record = new WorldProvenance();
        var path = new PieceId(PieceKinds.Object, "deck", 0);
        record.Lay(5, 5, 0, 9);
        record.Lay(5, 5, 9, 9, path);

        await Assert.That(record.StackAt(5, 5)).IsEquivalentTo(new[]
        {
            new ColumnPiece(RecordFixtures.Ground, CourseSet.Span(0, 8)), new ColumnPiece(path, CourseSet.Span(9, 9)),
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(record.BlockAt(5, 9, 5)?.Piece).IsEqualTo(path);
        await Assert.That(record.Steps[0].CoursesAt((5, 5)).Highest).IsEqualTo(9);
    }

    [Test]
    public async Task A_path_owns_no_block_and_holds_those_it_coloured_until_another_piece_takes_them()
    {
        var record = new WorldProvenance();
        var (road, later, house) = (new PieceId(PieceKinds.Path, "road", 0), new PieceId(PieceKinds.Path, "later", 0), new PieceId(PieceKinds.House, "mill", 0));
        record.LayRect(0, 0, 3, 0, 0, 9);
        record.LayRect(0, 0, 3, 0, 9, 9, road, StampParts.Paving);
        record.Paint([(1, 0)], 9, 9, "moss");
        record.Lay(2, 0, 9, 9, later, StampParts.Paving);
        record.Lay(3, 0, 9, 12, house);

        await Assert.That(record.BlockAt(0, 9, 0)?.Piece).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(record.BlockAt(1, 9, 0)?.Coloured?.Piece.Kind).IsEqualTo(PieceKinds.Paint);
        await Assert.That(record.BlocksOf(road).Keys).IsEquivalentTo(new Column[] { (0, 0), (1, 0), (2, 0) });
        await Assert.That(record.BlocksOf(later).Keys).IsEquivalentTo(new Column[] { (2, 0) });
        await Assert.That(record.StackAndPathsAt(0, 0).Select(held => held.Piece)).IsEquivalentTo(new[] { RecordFixtures.Ground, road }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_piece_laid_over_entirely_leaves_the_column()
    {
        var record = new WorldProvenance();
        var second = new PieceId(PieceKinds.Object, "b", 0);
        record.Lay(1, 1, 4, 4, new PieceId(PieceKinds.Object, "a", 0));
        record.Lay(1, 1, 4, 4, second);

        await Assert.That(record.StackAt(1, 1).Select(held => held.Piece)).IsEquivalentTo(new[] { second });
    }

    [Test]
    public async Task An_unowned_place_answers_null()
    {
        var record = new WorldProvenance();
        await Assert.That(record.BlockAt(5, 5, 5)).IsNull();
        await Assert.That(record.TopAt(5, 5)).IsNull();
        await Assert.That(record.StackAt(5, 5)).IsEmpty();
    }

    [Test]
    public async Task The_top_is_whatever_owns_the_highest_course_not_the_newest_step()
    {
        var record = new WorldProvenance();
        var house = new PieceId(PieceKinds.House, "h", 0);
        record.Lay(5, 5, 0, 10, house);
        record.Lay(5, 5, 0, 3, new PieceId(PieceKinds.Flora, "f", 0));

        await Assert.That(record.TopAt(5, 5)?.Piece).IsEqualTo(house);
        await Assert.That(record.StackAt(5, 5).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_step_laying_no_course_in_a_column_owns_nothing_there()
    {
        var record = new WorldProvenance();
        record.Lay(Wall, new Dictionary<Column, CourseSet> { [(5, 5)] = default });

        await Assert.That(record.StackAt(5, 5)).IsEmpty();
        await Assert.That(record.TopAt(5, 5)).IsNull();
    }

    [Test]
    public async Task A_block_a_step_removed_belongs_to_nothing()
    {
        var record = new WorldProvenance();
        record.Lay(5, 5, 0, 9);
        record.AddStep(Removing((5, 5), 4, 6));

        await Assert.That(record.BlockAt(5, 5, 5)).IsNull();
        await Assert.That(record.BlockAt(5, 3, 5)?.Piece).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(record.BlockAt(5, 7, 5)?.Piece).IsEqualTo(RecordFixtures.Ground);
    }

    [Test]
    public async Task The_record_after_a_step_answers_as_it_did_then()
    {
        var record = new WorldProvenance();
        record.Lay(5, 5, 0, 9);
        record.Paint([(5, 5)], 9, 9, "meadow");
        record.AddStep(Removing((5, 5), 4, 6));
        record.List(new Piece(Wall, new Placement(new Frame((5, 5)), Height.OnGround)));
        record.Lay(5, 5, 9, 12, Wall);

        var painted = record.After(record.Steps[1]);
        await Assert.That(painted.Steps.Count).IsEqualTo(2);
        await Assert.That(painted.BlockAt(5, 5, 5)?.Piece).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(painted.BlockAt(5, 9, 5)?.Coloured?.Piece.Unit).IsEqualTo("meadow");
        await Assert.That(painted.Pieces).IsEmpty().Because("the wall was not laid yet");
        await Assert.That(record.After(record.Steps[3]).Pieces.Single().Id).IsEqualTo(Wall);
        await Assert.That(record.BlockAt(5, 5, 5)).IsNull();
    }

    [Test]
    public async Task The_record_with_a_candidate_answers_it_and_the_record_itself_stays()
    {
        var record = new WorldProvenance();
        record.Lay([(5, 5), (6, 5)], 0, 9);
        var candidate = new BuildStep(BuildStages.Populate, BuildOperations.Place, Wall)
            { Laid = [new StepPart(null, RecordFixtures.Courses([(5, 5)], 9, 12))] };

        var placed = new Piece(Wall, new Placement(new Frame((5, 5)), Height.OnGround));
        var with = record.With([(placed, candidate)]);

        await Assert.That(with.Pieces.Single()).IsEqualTo(placed);
        await Assert.That(with.Before).IsEqualTo(record);
        await Assert.That(record.Before).IsEqualTo(record);
        await Assert.That(record.Pieces).IsEmpty();

        await Assert.That(with.BlockAt(5, 9, 5)?.Piece).IsEqualTo(Wall);
        await Assert.That(with.BlockAt(6, 9, 5)?.Piece).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(with.Every.Count()).IsEqualTo(3);
        await Assert.That(with.Steps[^1].Index).IsEqualTo(1);
        await Assert.That(record.BlockAt(5, 9, 5)?.Piece).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(record.Steps.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Keeping_some_blocks_keeps_their_owners_and_their_paint_and_nothing_else()
    {
        var record = new WorldProvenance();
        record.Lay([(5, 5), (6, 5)], 0, 9);
        record.Lay(5, 5, 8, 12, Wall, "top");
        record.Paint([(5, 5), (6, 5)], 9, 9, "meadow");
        record.AddStep(Removing((5, 5), 12, 12));

        var kept = record.Keeping(new Dictionary<Column, CourseSet> { [(5, 5)] = CourseSet.Span(7, 12) });

        await Assert.That(kept.StackAt(5, 5)).IsEquivalentTo(new[]
        {
            new ColumnPiece(RecordFixtures.Ground, CourseSet.Span(7, 7)), new ColumnPiece(Wall, CourseSet.Span(8, 11), "top"),
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(kept.BlockAt(5, 9, 5)?.Coloured?.Piece.Unit).IsEqualTo("meadow");
        await Assert.That(kept.StackAt(6, 5)).IsEmpty();
    }

    private static BuildStep Removing(Column cell, int floor, int top) =>
        new(BuildStages.Caves, BuildOperations.Change, new PieceId(PieceKinds.Carve, "cave", 0))
            { Removed = [new StepPart(null, RecordFixtures.Courses([cell], floor, top))] };
}
