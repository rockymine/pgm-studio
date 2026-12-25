using PgmStudio.Build.Solve;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Solve;

/// <summary>Steep walls: the tall steps between neighbouring columns.</summary>
public sealed class SteepWallsTests
{
    private static Dictionary<Column, int> Step(int height) =>
        new ColumnRect(0, 0, 6, 3).Cells().ToDictionary(cell => cell, cell => cell.X < 3 ? 10 + height : 10);

    [Test]
    public async Task A_wall_is_named_by_its_head_its_foot_and_its_height()
    {
        var walls = SteepWalls.Of(Step(SteepWalls.Wall)).OrderBy(wall => wall.Head.Z).ToList();
        await Assert.That(walls).IsEquivalentTo(Enumerable.Range(0, 3).Select(z => new SteepWall((2, z), (3, z), SteepWalls.Wall)));
    }

    [Test]
    public async Task A_step_under_the_height_asked_is_no_wall()
    {
        await Assert.That(SteepWalls.Of(Step(SteepWalls.Wall - 1))).IsEmpty();
        await Assert.That(SteepWalls.Of(Step(3), wall: 3).Count()).IsEqualTo(3);
    }
}
