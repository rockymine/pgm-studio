using PgmStudio.Fields.Grids;

namespace PgmStudio.Fields.Tests.Grids;

/// <summary>Neighbouring squares differ everywhere, across the origin too.</summary>
public sealed class CheckerTests
{
    [Test]
    [Arguments(1)]
    [Arguments(3)]
    public async Task A_cell_and_the_cell_one_square_further_differ_on_both_axes(int side)
    {
        for (var along = -10; along <= 10; along++)
        for (var across = -10; across <= 10; across++)
        {
            var here = Checker.Parity(along, across, side);
            await Assert.That(Checker.Parity(along + side, across, side)).IsEqualTo(1 - here);
            await Assert.That(Checker.Parity(along, across + side, side)).IsEqualTo(1 - here);
        }
    }

    [Test]
    public async Task A_square_covers_its_whole_side_on_both_sides_of_the_origin()
    {
        var row = Enumerable.Range(-6, 12).Select(along => Checker.Parity(along, 0, 3));
        await Assert.That(row).IsEquivalentTo(new[] { 0, 0, 0, 1, 1, 1, 0, 0, 0, 1, 1, 1 }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
