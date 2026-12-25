using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Narrow arms: ground a square of columns does not fit onto at its height.</summary>
public sealed class NarrowArmsTests
{
    private static Dictionary<Column, int> Ground(Func<int, int, int> top) =>
        new ColumnRect(0, 0, 24, 24).Cells().ToDictionary(cell => cell, cell => top(cell.X, cell.Z));

    [Test]
    public async Task An_arm_is_named_with_the_height_of_the_ground_without_it()
    {
        var raised = NarrowArms.Raised(Ground((x, z) => z < 8 ? 12 : x is 8 or 9 && z < 16 ? 12 : 10));
        await Assert.That(raised.Keys).IsEquivalentTo(new ColumnRect(8, 8, 10, 16).Cells());
        await Assert.That(raised.Values.All(top => top == 10)).IsTrue();

        var sunk = NarrowArms.Sunk(Ground((x, z) => x == 11 && z is >= 4 and <= 18 ? 9 : 12));
        await Assert.That(sunk.Keys).IsEquivalentTo(new ColumnRect(11, 4, 12, 19).Cells());
        await Assert.That(sunk.Values.All(top => top == 12)).IsTrue();
    }

    [Test]
    public async Task The_width_asked_decides_what_is_narrow()
    {
        var arm = Ground((x, z) => z < 8 || x is >= 8 and <= 11 && z < 16 ? 12 : 10);
        await Assert.That(NarrowArms.Raised(arm)).IsEmpty();
        await Assert.That(NarrowArms.Raised(arm, width: 5)).IsNotEmpty();
    }

    [Test]
    public async Task Ground_two_blocks_wide_at_the_outline_is_no_arm() =>
        await Assert.That(NarrowArms.Raised(Ground((x, _) => x < 2 ? 12 : 10))).IsEmpty();
}
