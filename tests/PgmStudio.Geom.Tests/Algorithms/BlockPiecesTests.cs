using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>The pieces of a body joined face to face, and the largest: a block touching it at an edge or a corner only, or a
/// small piece apart, is dropped.</summary>
public sealed class BlockPiecesTests
{
    [Test]
    public async Task A_block_touching_by_an_edge_or_a_corner_only_is_dropped()
    {
        BlockPlace[] body = [(0, 0, 0), (1, 0, 0), (0, 1, 0), (1, 1, 0), (2, 2, 0), (2, 2, 1)];

        var kept = BlockPieces.Largest(body);

        await Assert.That(kept).IsEquivalentTo(new BlockPlace[] { (0, 0, 0), (1, 0, 0), (0, 1, 0), (1, 1, 0) });
    }

    [Test]
    public async Task A_body_in_one_piece_is_kept_whole()
    {
        var body = Enumerable.Range(0, 5).Select(i => new BlockPlace(i, 0, i % 2)).Concat(Enumerable.Range(0, 5).Select(i => new BlockPlace(i, 0, 0))).Distinct().ToList();

        await Assert.That(BlockPieces.Largest(body).Count).IsEqualTo(body.Count);
    }

    [Test]
    public async Task The_pieces_stand_in_the_order_the_body_names_them_and_grow_from_their_first_block()
    {
        BlockPlace[] body = [(9, 0, 0), (2, 0, 0), (0, 0, 0), (1, 0, 0), (9, 1, 1)];

        var pieces = BlockPieces.Of(body);

        await Assert.That(pieces.Count).IsEqualTo(3);
        await Assert.That(pieces[0].SequenceEqual([(9, 0, 0)])).IsTrue();
        await Assert.That(pieces[1].SequenceEqual([(2, 0, 0), (1, 0, 0), (0, 0, 0)])).IsTrue();
        await Assert.That(pieces[2].SequenceEqual([(9, 1, 1)])).IsTrue();
    }
}
