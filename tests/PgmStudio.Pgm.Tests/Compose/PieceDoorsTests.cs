using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Build.Composition;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Compose;

/// <summary>
/// Which walls a spawn hall opens through (WX6): the sides its piece meets more board on, capped at
/// <see cref="PieceDoors.SpawnMax"/>. A door that opens onto the void is a door nobody walks through, and a
/// hall with one on every wall is a crossroads.
/// </summary>
public sealed class PieceDoorsTests
{
    private static List<Side> Doors(string facing, params BoardPiece[] around) =>
        Doors(ColumnRect.FromSize(0, 0, 20, 20), facing, around);

    private static List<Side> Doors(ColumnRect spawn, string facing, params BoardPiece[] around)
    {
        var board = new ComposedBoard
        {
            Cell = 1, Symmetry = "rot_180", Surface = 9,
            Pieces = [new BoardPiece("sp", PieceRoles.Spawn, spawn), .. around],
        };
        return PieceDoors.ForSpawn(ContactGraph.Build(board), "sp", facing);
    }

    private static BoardPiece Piece(string id, int x, int z, int width, int height) =>
        new(id, PieceRoles.Piece, ColumnRect.FromSize(x, z, width, height));

    [Test]
    public async Task A_corner_piece_earns_a_door_on_each_side_it_abuts()
    {
        // Both walls it meets the board on, widest first: 'east' shares 14 blocks and 'south' 8.
        await Assert.That(Doors("back-right", Piece("east", 20, 0, 10, 14), Piece("south", 0, 20, 8, 10)))
            .IsEquivalentTo(new[] { Side.East, Side.South });
    }

    [Test]
    public async Task A_piece_meeting_the_board_on_one_side_earns_one_door()
    {
        await Assert.That(Doors("front", Piece("east", 20, 0, 10, 20))).IsEquivalentTo(new[] { Side.East });
    }

    [Test]
    public async Task A_piece_open_on_three_sides_is_still_cut_with_two()
    {
        // The two widest win: 'east' at 20 and 'north' at 16, with 'south' at 6 left shut.
        var doors = Doors(ColumnRect.FromSize(0, 20, 20, 20), "front",
            Piece("east", 20, 20, 10, 20), Piece("north", 0, 4, 16, 16), Piece("south", 0, 40, 6, 10));
        await Assert.That(doors.Count).IsEqualTo(PieceDoors.SpawnMax);
        await Assert.That(doors).IsEquivalentTo(new[] { Side.East, Side.North });
    }

    [Test]
    public async Task An_island_piece_still_opens_on_the_wall_its_player_looks_at()
    {
        await Assert.That(Doors("back")).IsEquivalentTo(new[] { Side.South });
    }

    [Test]
    public async Task The_door_the_player_walks_out_of_is_cut_first()
    {
        // Two walls open equally wide, so the tie falls to the facing: Doors[0] is the one the player looks at.
        BoardPiece[] around = [Piece("east", 20, 0, 10, 20), Piece("south", 0, 20, 20, 10)];
        await Assert.That(Doors("right", around)[0]).IsEqualTo(Side.East);
        await Assert.That(Doors("back", around)[0]).IsEqualTo(Side.South);
    }
}
