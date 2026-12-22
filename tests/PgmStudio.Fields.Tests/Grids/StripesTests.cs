using PgmStudio.Fields.Grids;

namespace PgmStudio.Fields.Tests.Grids;

/// <summary>Stripes take their lengths in order and repeat in both directions.</summary>
public sealed class StripesTests
{
    private static readonly int[] Lengths = [2, 0, 3];

    [Test]
    public async Task Stripes_repeat_in_order_and_an_empty_length_takes_one_cell()
    {
        var row = Enumerable.Range(-6, 12).Select(position => Stripes.At(Lengths, position));
        await Assert.That(row).IsEquivalentTo(new[] { 0, 0, 1, 2, 2, 2, 0, 0, 1, 2, 2, 2 }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(1)]
    [Arguments(-2)]
    public async Task A_leaning_stripe_moves_by_its_slope_with_every_row(int slope)
    {
        for (var row = -5; row <= 5; row++)
            await Assert.That(Stripes.At(Lengths, Stripes.Leaning(4 - row * slope, row, slope))).IsEqualTo(Stripes.At(Lengths, 4));
    }
}
