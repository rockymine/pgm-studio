using PgmStudio.Api.Services;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Tests;

/// <summary>Which colour and which legend row each block of a record question's steps takes.</summary>
public sealed class RecordPictureTests
{
    private static IReadOnlyList<StepPart> At(int x, int low, int high) =>
        [new StepPart(null, new Dictionary<Column, CourseSet> { [new Column(x, 0)] = CourseSet.Span(low, high) })];

    private static BuildStep Step(string kind, string unit, IReadOnlyList<StepPart>? laid = null, IReadOnlyList<StepPart>? removed = null) =>
        new(BuildStages.Caves, kind, new PieceId(kind, unit, 0)) { Laid = laid ?? [], Removed = removed ?? [] };

    private static IEnumerable<string> Rows(IReadOnlyList<BuildStep> steps, string? tone = null) =>
        RecordPicture.Coloured(steps, tone).Legend.Select(row => $"{row.Label} {row.Blocks}");

    [Test]
    public async Task The_last_step_that_touched_a_block_colours_it_and_the_legend_counts_what_is_drawn()
    {
        IReadOnlyList<BuildStep> steps = [Step(PieceKinds.Shape, "a", laid: At(0, 0, 3)), Step(PieceKinds.Fix, "corners", laid: At(0, 2, 3))];

        var (blocks, legend, _) = RecordPicture.Coloured(steps, null);
        var fix = legend.Single(row => row.Label == "fix").Rgb;

        await Assert.That(blocks.Count).IsEqualTo(4);
        await Assert.That(blocks.Count(block => block.Value == fix)).IsEqualTo(2);
        await Assert.That(Rows(steps)).IsEquivalentTo(["shape 4", "fix 2"]);
        await Assert.That(Rows(steps, RecordPicture.Did)).IsEquivalentTo(["laid 6"]);
        await Assert.That(Rows(steps, RecordPicture.Piece)).IsEquivalentTo(["shape:a 4", "fix:corners 2"]);
        await Assert.That(Rows(steps, RecordPicture.Stage)).IsEquivalentTo([$"{BuildStages.Caves} 6"]);
    }

    [Test]
    public async Task One_kind_of_piece_is_coloured_by_what_it_did()
    {
        IReadOnlyList<BuildStep> steps = [Step(PieceKinds.Carve, "a", removed: At(0, 0, 1)), Step(PieceKinds.Carve, "b", laid: At(1, 0, 0))];

        await Assert.That(Rows(steps)).IsEquivalentTo(["removed 2", "laid 1"]);
    }

    [Test]
    public async Task Copies_share_a_row_unless_the_question_names_one()
    {
        IReadOnlyList<BuildStep> steps =
            [Step(PieceKinds.Carve, "way", removed: At(0, 0, 0)), Step(PieceKinds.Carve, "way", removed: At(5, 0, 1)) with
                { Piece = new PieceId(PieceKinds.Carve, "way", 1) }];

        await Assert.That(Rows(steps, RecordPicture.Piece)).IsEquivalentTo(["carve:way 3"]);
        await Assert.That(RecordPicture.Coloured(steps, RecordPicture.Piece, [PieceWord.Of("carve:way#1")]).Legend
            .Select(row => row.Label)).IsEquivalentTo(["carve:way#1", "carve:way"]);
    }

    [Test]
    public async Task No_two_rows_share_a_colour_and_the_most_blocks_stand_first()
    {
        // fluid and water lane are one family, and so one colour before the rows are told apart
        IReadOnlyList<BuildStep> steps = [Step(PieceKinds.WaterLane, "a", laid: At(0, 0, 0)), Step(PieceKinds.Fluid, "b", laid: At(1, 0, 4))];

        var legend = RecordPicture.Coloured(steps, null).Legend;

        await Assert.That(legend.Select(row => row.Blocks)).IsEquivalentTo([5, 1], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(legend.Select(row => row.Rgb).Distinct().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task Rows_stand_apart_in_colour_where_the_names_alone_would_not()
    {
        IReadOnlyList<BuildStep> steps =
            [Step(PieceKinds.Fluid, "leat", laid: At(0, 0, 2)), Step(PieceKinds.House, "barn", laid: At(1, 0, 1)), Step(PieceKinds.House, "spawn:0", laid: At(2, 0, 0))];

        var colours = RecordPicture.Coloured(steps, RecordPicture.Piece).Legend.Select(row => row.Rgb).ToList();
        var nearest = from one in Enumerable.Range(0, 3)
                      from other in Enumerable.Range(0, one)
                      select Math.Sqrt(new[] { 0, 8, 16 }.Sum(shift => Math.Pow(((colours[one] >> shift) & 0xFF) - ((colours[other] >> shift) & 0xFF), 2)));

        await Assert.That(nearest.Min()).IsGreaterThanOrEqualTo(RecordPicture.Apartness);
    }

    [Test]
    public async Task A_row_of_a_kind_is_named_by_the_word_the_question_takes()
    {
        IReadOnlyList<BuildStep> steps = [Step(PieceKinds.IronCube, "0:0", laid: At(0, 0, 0)), Step(PieceKinds.SpawnPoint, "0", laid: At(1, 0, 0))];

        await Assert.That(RecordPicture.Coloured(steps, null).Legend.Select(row => row.Label))
            .IsEquivalentTo([PieceKinds.IronCube, PieceKinds.SpawnPoint]);
    }

    [Test]
    public async Task A_block_the_answer_lays_and_then_takes_away_is_not_drawn()
    {
        BuildStep lays = Step(PieceKinds.Shape, "a", laid: At(0, 0, 1)), takes = Step(PieceKinds.Carve, "way", removed: At(0, 1, 1));

        var both = RecordPicture.Coloured([lays, takes], null);
        var later = RecordPicture.Coloured([takes], null);

        await Assert.That(both.Blocks.Count).IsEqualTo(1);
        await Assert.That(both.Unseen).IsEqualTo(1);
        await Assert.That(later.Blocks.Count).IsEqualTo(1);
        await Assert.That(later.Unseen).IsEqualTo(0);
    }
}
