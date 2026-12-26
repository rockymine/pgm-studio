using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Tests.Noise;

public sealed class RoughnessTests
{
    private static List<double> Along(Roughness rough, int seed = 3) =>
        [.. Enumerable.Range(0, 4000).Select(at => rough.At(at * 0.7, at % 13, seed))];

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task An_edge_moves_to_both_sides_and_never_past_its_share(bool whole)
    {
        var moves = Along(new Roughness(0.3, 6, Whole: whole));

        await Assert.That(moves.Max()).IsBetween(0.2, 0.3);
        await Assert.That(moves.Min()).IsBetween(-0.3, -0.2);
    }

    [Test]
    public async Task An_inward_edge_only_draws_in()
    {
        var moves = Along(new Roughness(0.3, 6, 2, Inward: true));

        await Assert.That(moves.Min()).IsBetween(0, 0.1);
        await Assert.That(moves.Max()).IsBetween(0.2, 0.3);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task The_cell_is_the_blocks_one_feature_takes(bool whole)
    {
        var (fine, coarse) = (new Roughness(0.3, 4, Whole: whole), new Roughness(0.3, 12, Whole: whole));

        for (var at = 0; at < 200; at++)
            await Assert.That(coarse.At(3 * at, 0, 5)).IsEqualTo(fine.At(at, 0, 5)).Within(1e-12);
    }

    [Test]
    public async Task A_moved_distance_is_the_drawn_one_grown_by_its_share()
    {
        var rough = new Roughness(0.3, 6);

        await Assert.That(rough.Moved(20, 4, 9, 7)).IsEqualTo(20 * (1 + rough.At(4, 9, 7)));
        await Assert.That(new Roughness(0, 6).Moved(20, 4, 9, 7)).IsEqualTo(20.0);
        await Assert.That(Along(rough, seed: 4).SequenceEqual(Along(rough))).IsFalse();
    }
}
