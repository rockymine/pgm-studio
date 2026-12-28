using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>A piece of one column by three courses on land whose ground lies at 10 west of x 5 and at 7 from there on.</summary>
public sealed class MovedPieceTests
{
    private static readonly PieceId It = new(PieceKinds.Tree, "it", 0);

    private static Space Land(int course, params (PieceId Id, int X, Turn Turn)[] pieces)
    {
        var record = new WorldProvenance();
        record.LayRect(-20, -5, 4, 5, 0, 9);
        record.LayRect(5, -5, 20, 5, 0, 6);
        foreach (var (id, x, turn) in pieces)
        {
            record.List(new Piece(id, new Placement(new Frame((x, 0), turn), new Height.Absolute(course))));
            record.Lay(x, 0, course, course + 2, id, StampParts.Foot);
        }
        return new Space(record, Surface: ColumnRect.FromLast(-20, -5, 20, 5).Cells().ToDictionary(cell => cell, cell => cell.X < 5 ? 10 : 7));
    }

    private static int Lowest(Space space, PieceId id, Column at) => space.Record.BlocksOf(id).TryGetValue(at, out var courses) ? courses.Lowest : -1;

    [Test]
    [Arguments(10, 7)]
    [Arguments(14, 14)]
    public async Task A_piece_on_the_ground_follows_it_and_one_over_it_keeps_its_course(int course, int moved)
    {
        var space = Land(course, (It, 0, Turn.None));

        await Assert.That(Lowest(MovedPiece.Of(space, It)!.At(new Column(6, 0))!, It, new Column(6, 0))).IsEqualTo(moved);
        await Assert.That(Lowest(space, It, new Column(0, 0))).IsEqualTo(course);
    }

    [Test]
    public async Task A_copy_turned_half_round_moves_the_other_way()
    {
        var there = MovedPiece.Of(Land(10, (It, 0, Turn.None), (It.At(1), -8, Turn.HalfTurn)), It.At(1))!.At(new Column(2, 1))!;

        await Assert.That(Lowest(there, It, new Column(2, 1))).IsEqualTo(10);
        await Assert.That(Lowest(there, It.At(1), new Column(-10, -1))).IsEqualTo(10);
    }

    [Test]
    public async Task Over_the_edge_of_the_ground_or_into_another_piece_there_is_no_place()
    {
        var space = Land(10, (It, 0, Turn.None), (new PieceId(PieceKinds.Boulder, "rock", 0), 1, Turn.None));
        var piece = MovedPiece.Of(space, It)!;

        await Assert.That(piece.At(new Column(0, 6))).IsNull();
        await Assert.That(piece.At(new Column(1, 0))).IsNull();
        await Assert.That(piece.At(new Column(2, 0))).IsNotNull();
    }

    [Test]
    [Arguments(PieceKinds.House)]
    [Arguments(PieceKinds.Shape)]
    public async Task A_piece_its_document_puts_at_no_point_is_not_moved(string kind) =>
        await Assert.That(MovedPiece.Of(Land(10, (new PieceId(kind, "it", 0), 0, Turn.None)), new PieceId(kind, "it", 0))).IsNull();
}
