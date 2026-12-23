using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>A body's largest piece joined face to face: a block touching it at an edge or a corner only, or a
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
}
