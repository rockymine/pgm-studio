using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Steep talls: the tall steps between neighbouring columns.</summary>
public sealed class TallDifferencesTests
{
    private static Dictionary<Column, int> Step(int height) =>
        new ColumnRect(0, 0, 6, 3).Cells().ToDictionary(cell => cell, cell => cell.X < 3 ? 10 + height : 10);

    [Test]
    public async Task A_wall_is_named_by_its_head_its_foot_and_its_height()
    {
        var talls = TallDifferences.Of(Step(TallDifferences.Least)).OrderBy(wall => wall.Head.Z).ToList();
        await Assert.That(talls).IsEquivalentTo(Enumerable.Range(0, 3).Select(z => new TallDifference((2, z), (3, z), TallDifferences.Least)));
    }

    [Test]
    public async Task A_step_under_the_height_asked_is_no_wall()
    {
        await Assert.That(TallDifferences.Of(Step(TallDifferences.Least - 1))).IsEmpty();
        await Assert.That(TallDifferences.Of(Step(3), least: 3).Count()).IsEqualTo(3);
    }
}
