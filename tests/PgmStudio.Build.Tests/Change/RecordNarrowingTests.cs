using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A question over the build record: the steps and blocks it keeps.</summary>
public sealed class RecordNarrowingTests
{
    private static readonly PieceId Adit = new(PieceKinds.Carve, "adit", 0);
    private static readonly PieceId AditCopy = new(PieceKinds.Carve, "adit", 1);

    // Ground 0..4 in two columns; an adit clears 2..6 of one and lays a block at 7 of it; its copy does the other.
    private static WorldProvenance Record()
    {
        var record = new WorldProvenance();
        record.Lay(RecordFixtures.Ground, new Dictionary<Column, CourseSet> { [(0, 0)] = CourseSet.Span(0, 4), [(9, 9)] = CourseSet.Span(0, 4) });
        record.Stage = BuildStages.Caves;
        record.Clear([(0, 0)], 2, 6, Adit);
        record.Clear([(9, 9)], 2, 6, AditCopy);
        record.Lay(0, 0, 7, 7, Adit);
        record.Paint([(0, 0)], 1, 1, "meadow");
        return record;
    }

    private static HashSet<string> Words(params string[] words) => [.. words];

    private static int Removed(IEnumerable<BuildStep> steps) =>
        steps.SelectMany(step => step.Removed).SelectMany(part => part.Columns.Values).Sum(courses => courses.Count);

    [Test]
    public async Task A_removed_block_counts_only_where_one_stood()
    {
        var steps = RecordNarrowing.Narrow(Record(), step => step.Piece.Kind == PieceKinds.Carve, Words(StepBlocks.Removed));

        // 2..6 cleared, of which 2..4 stood, in each of the two columns.
        await Assert.That(Removed(steps)).IsEqualTo(6);
        await Assert.That(steps.Select(step => step.Index)).IsEquivalentTo([1, 2]);
    }

    [Test]
    public async Task Copies_on_both_halves_are_one_piece_and_one_copy_is_one()
    {
        var both = RecordNarrowing.Narrow(Record(), step => step.Piece.Unit == "adit", Words(StepBlocks.Removed));
        var copy = RecordNarrowing.Narrow(Record(), step => step.Piece == AditCopy, Words(StepBlocks.Removed));

        await Assert.That(Removed(both)).IsEqualTo(6);
        await Assert.That(Removed(copy)).IsEqualTo(3);
    }

    [Test]
    public async Task Did_keeps_the_words_asked_and_drops_a_step_left_empty()
    {
        var laid = RecordNarrowing.Narrow(Record(), did: Words(StepBlocks.Laid));
        var painted = RecordNarrowing.Narrow(Record(), did: Words(StepBlocks.Painted));

        await Assert.That(laid.Select(step => step.Index)).IsEquivalentTo([0, 3]);
        await Assert.That(laid.SelectMany(step => step.Removed)).IsEmpty();
        await Assert.That(painted.Select(step => step.Index)).IsEquivalentTo([4]);
    }

    [Test]
    public async Task A_box_keeps_the_blocks_inside_it_its_far_corner_one_past()
    {
        var steps = RecordNarrowing.Narrow(Record(), box: new BlockCuboid(0, 3, 0, 1, 7, 1));

        // Ground courses 3 and 4 of one column, and the adit that stood there; its block at 7 is one past.
        await Assert.That(steps.Select(step => step.Index)).IsEquivalentTo([0, 1]);
        await Assert.That(steps[0].Laid.Single().Columns[(0, 0)]).IsEqualTo(CourseSet.Span(3, 4));
        await Assert.That(Removed(steps)).IsEqualTo(2);
    }

    [Test]
    public async Task A_box_outside_every_block_answers_no_step()
    {
        await Assert.That(RecordNarrowing.Narrow(Record(), box: new BlockCuboid(100, 0, 100, 101, 1, 101))).IsEmpty();
    }

    [Test]
    public async Task After_and_through_take_the_steps_between_them()
    {
        var steps = RecordNarrowing.Narrow(Record(), after: 1, through: 3);

        await Assert.That(steps.Select(step => step.Index)).IsEquivalentTo([1, 2]);
    }

    [Test]
    public async Task A_block_laid_and_removed_between_the_two_steps_is_in_both()
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 0);
        record.Lay(0, 0, 1, 1, Adit);
        record.Clear([(0, 0)], 1, 1, AditCopy);

        var steps = RecordNarrowing.Narrow(record, after: 1);

        await Assert.That(steps.Single(step => step.Piece == Adit).Laid.Single().Columns[(0, 0)].Count).IsEqualTo(1);
        await Assert.That(Removed(steps)).IsEqualTo(1);
    }

    [Test]
    public async Task Every_word_together_answers_the_one_block_they_share()
    {
        var steps = RecordNarrowing.Narrow(Record(), step => step.Piece == Adit, Words(StepBlocks.Removed), new BlockCuboid(0, 4, 0, 1, 5, 1), 1, 4);

        await Assert.That(steps.Single().Removed.Single().Columns[(0, 0)]).IsEqualTo(CourseSet.Span(4, 4));
    }
}
