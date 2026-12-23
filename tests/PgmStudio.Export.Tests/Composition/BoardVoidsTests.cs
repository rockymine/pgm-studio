using PgmStudio.Export.Authors.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>
/// The compile step that declares a composed board's negative space: every enclosed void becomes a buffer
/// piece, ground another piece lays into is not a void, and a board enclosing nothing comes back as it was.
/// </summary>
public sealed class BoardVoidsTests
{
    // Four pieces in a square frame around a one-cell hole at cell (1,1).
    private static ComposedBoard Ring(params BoardRect[] extra) => new()
    {
        Cell = 5, Symmetry = FoldMode.Rot180, Surface = 9,
        Rects =
        [
            new("n", PieceRoles.Piece, ColumnRect.FromSize(0, 0, 3, 1)), new("s", PieceRoles.Piece, ColumnRect.FromSize(0, 2, 3, 1)),
            new("w", PieceRoles.Piece, ColumnRect.FromSize(0, 1, 1, 1)), new("e", PieceRoles.Piece, ColumnRect.FromSize(2, 1, 1, 1)),
            .. extra,
        ],
        Spawns = [new SpawnMarker("n", [2, 2], SpawnFacings.Front)],
        Wools = [new WoolMarker("s", [2, 2])],
    };

    private static List<BoardRect> Buffers(ComposedBoard board) =>
        [.. board.Rects.Where(p => p.Role == PieceRoles.Buffer)];

    [Test]
    public async Task The_void_a_ring_of_pieces_encircles_becomes_a_buffer()
    {
        var declared = BoardVoids.Declare(Ring());
        await Assert.That(Buffers(declared).Single().Rect).IsEqualTo(ColumnRect.FromSize(1, 1, 1, 1));
        await Assert.That(declared.Rects.Count).IsEqualTo(5);
    }

    [Test]
    public async Task A_board_that_encloses_nothing_is_returned_unchanged()
    {
        var board = new ComposedBoard
        {
            Cell = 5, Symmetry = FoldMode.Rot180, Surface = 9,
            Rects = [new("a", PieceRoles.Piece, ColumnRect.FromSize(0, 0, 2, 4)), new("b", PieceRoles.Piece, ColumnRect.FromSize(0, 4, 2, 4))],
        };
        await Assert.That(BoardVoids.Declare(board)).IsSameReferenceAs(board);
    }

    [Test]
    public async Task Declaring_leaves_the_board_handed_to_it_alone()
    {
        var board = Ring();
        _ = BoardVoids.Declare(board);
        await Assert.That(Buffers(board)).IsEmpty();
    }

    [Test]
    public async Task A_hole_another_rectangle_fills_is_not_a_void()
    {
        var filled = Ring(new BoardRect("mid", PieceRoles.Piece, ColumnRect.FromSize(1, 1, 1, 1)));
        await Assert.That(BoardVoids.Declare(filled)).IsSameReferenceAs(filled);
    }

    [Test]
    public async Task A_declared_board_names_its_markers_in_list_order()
    {
        var declared = BoardVoids.Declare(Ring());
        await Assert.That(declared.Spawns.Single().Id).IsEqualTo("spawn-1");
        await Assert.That(declared.Wools.Single().Id).IsEqualTo("wool-1");
    }
}
