using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Moves suggested for pieces of three columns by three on flat ground of courses 0 to 9 with a surface at 10.</summary>
public sealed class MovesTests
{
    private static readonly ColumnRect Land = ColumnRect.FromLast(-60, -60, 60, 60);
    private static readonly PieceId It = new(PieceKinds.Tree, "it", 0);

    private static Space Ground(params (PieceId Id, int X, int Z, Turn Turn)[] placements)
    {
        var record = new WorldProvenance();
        record.LayRect(Land.MinX, Land.MinZ, Land.MaxX, Land.MaxZ, 0, 9);
        foreach (var (id, x, z, turn) in placements)
        {
            record.List(new Piece(id, new Placement(new Frame((x, z), turn), Height.OnGround, Writes.Yield)));
            record.LayRect(x - 1, z - 1, x + 1, z + 1, 10, 12, id, StampParts.Foot);
        }
        return new Space(record, Surface: Land.Cells().ToDictionary(cell => cell, _ => 10));
    }

    private static Space Road(Space space, int z)
    {
        space.Record.Road(new PieceId(PieceKinds.Path, "lane" + z, 0), [.. Enumerable.Range(-60, 121).Select(x => (x, z))], 9);
        return space;
    }

    private static IReadOnlyList<string> Suggested(Space space, Criterion criterion, PieceId piece) =>
        [.. CriteriaCatalogue.Judge(space, criterion).Single(judgement => judgement.Subject.Piece == piece).Suggestions!.Select(change => change.Says)];

    [Test]
    public async Task The_nearest_move_to_each_side_is_suggested_the_shortest_first_and_at_most_three()
    {
        var oak = new PieceId(PieceKinds.Tree, "oak", 0);
        var says = Suggested(Ground((It, 0, 0, Turn.None), (oak, 3, 0, Turn.None)), TreeCriteria.TreesApart, It);

        await Assert.That(says).IsEquivalentTo(
        [
            "move `dressing.pieces[it]` 1 block west to (-1, 0)",
            "move `dressing.pieces[oak]` 1 block east to (4, 0)",
            "move `dressing.pieces[it]` 3 blocks south to (0, 3)",
        ], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_place_where_the_piece_fails_another_rule_of_placing_is_passed_over()
    {
        await Assert.That(Suggested(Road(Ground((It, 0, 0, Turn.None)), -3), PlacedCriteria.PieceBackFromRoad, It)[0]).IsEqualTo("move `dressing.pieces[it]` 1 block south to (0, 1)");

        var rock = new PieceId(PieceKinds.Object, "rock", 0);
        var says = Suggested(Road(Ground((It, 0, 0, Turn.None), (rock, 0, 4, Turn.None)), -3), PlacedCriteria.PieceBackFromRoad, It);
        await Assert.That(says).DoesNotContain("move `dressing.pieces[it]` 1 block south to (0, 1)");
        await Assert.That(says).IsNotEmpty();
    }

    [Test]
    public async Task A_copy_moves_with_the_piece_as_its_turn_says_and_the_move_must_suit_both()
    {
        var copy = It.At(1);
        var alone = Road(Ground((It, 0, -20, Turn.None), (copy, 0, 20, Turn.HalfTurn)), -23);
        await Assert.That(Suggested(alone, PlacedCriteria.PieceBackFromRoad, It)[0]).IsEqualTo("move `dressing.pieces[it]` 1 block south to (0, -19)");

        var hemmed = Road(Road(Ground((It, 0, -20, Turn.None), (copy, 0, 20, Turn.HalfTurn)), -23), 16);
        await Assert.That(Suggested(hemmed, PlacedCriteria.PieceBackFromRoad, It)).DoesNotContain("move `dressing.pieces[it]` 1 block south to (0, -19)");
    }

    [Test]
    public async Task Judged_twice_a_finding_suggests_the_same_and_leaves_the_build_as_it_was()
    {
        var space = Road(Ground((It, 0, 0, Turn.None)), -3);
        var before = space.Record.Steps.Count;

        await Assert.That(Suggested(space, PlacedCriteria.PieceBackFromRoad, It)).IsEquivalentTo(Suggested(space, PlacedCriteria.PieceBackFromRoad, It), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(space.Record.Steps.Count).IsEqualTo(before);
    }

    [Test]
    public async Task A_piece_with_no_ground_to_go_to_gets_no_suggestion()
    {
        var space = Road(Ground((It, 0, 0, Turn.None)), -3) with { Surface = ColumnRect.FromLast(-1, -1, 1, 1).Cells().ToDictionary(cell => cell, _ => 10) };

        await Assert.That(Suggested(space, PlacedCriteria.PieceBackFromRoad, It)).IsEmpty();
    }
}
