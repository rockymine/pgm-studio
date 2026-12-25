
namespace PgmStudio.Geom.Tests;

/// <summary>The masses of a body joined face to face, and the largest: a block touching it at an edge or a corner only, or a
/// small piece apart, is dropped.</summary>
public sealed class BlockMassTests
{
    [Test]
    public async Task A_block_touching_by_an_edge_or_a_corner_only_is_dropped()
    {
        BlockPlace[] body = [(0, 0, 0), (1, 0, 0), (0, 1, 0), (1, 1, 0), (2, 2, 0), (2, 2, 1)];

        var kept = BlockMass.Largest(body);

        await Assert.That(kept).IsEquivalentTo(new BlockPlace[] { (0, 0, 0), (1, 0, 0), (0, 1, 0), (1, 1, 0) });
    }

    [Test]
    public async Task A_body_in_one_piece_is_kept_whole()
    {
        var body = Enumerable.Range(0, 5).Select(i => new BlockPlace(i, 0, i % 2)).Concat(Enumerable.Range(0, 5).Select(i => new BlockPlace(i, 0, 0))).Distinct().ToList();

        await Assert.That(BlockMass.Largest(body).Count).IsEqualTo(body.Count);
    }

    [Test]
    public async Task The_masses_stand_in_the_order_the_body_names_them_and_grow_from_their_first_block()
    {
        BlockPlace[] body = [(9, 0, 0), (2, 0, 0), (0, 0, 0), (1, 0, 0), (9, 1, 1)];

        var masses = BlockMass.Components(body);

        await Assert.That(masses.Count).IsEqualTo(3);
        await Assert.That(masses[0].SequenceEqual([(9, 0, 0)])).IsTrue();
        await Assert.That(masses[1].SequenceEqual([(2, 0, 0), (1, 0, 0), (0, 0, 0)])).IsTrue();
        await Assert.That(masses[2].SequenceEqual([(9, 1, 1)])).IsTrue();
    }

    [Test]
    public async Task The_walk_starts_at_every_seed_and_goes_breadth_first()
    {
        var taken = new HashSet<BlockPlace> { (0, 0, 0), (10, 0, 0) };
        BlockPlace[] line = [(1, 0, 0), (2, 0, 0), (9, 0, 0), (1, 1, 1)];

        var reached = BlockMass.Reached([(0, 0, 0), (10, 0, 0)], next => line.Contains(next) && taken.Add(next)).ToList();

        await Assert.That(reached.SequenceEqual([(0, 0, 0), (10, 0, 0), (1, 0, 0), (9, 0, 0), (2, 0, 0)])).IsTrue();
    }
}
