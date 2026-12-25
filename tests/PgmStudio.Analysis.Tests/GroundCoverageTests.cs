using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Tests;

/// <summary>The classes and patches of a coverage, over a strip that is used and a plateau on a neck that is not.</summary>
public sealed class GroundCoverageTests
{
    private static readonly ColumnRect Box = ColumnRect.FromSize(0, 0, 41, 41);

    private static List<Column> Strip() => [.. from x in Enumerable.Range(0, 41) from z in Enumerable.Range(0, 7) select new Column(x, z)];

    private static List<Column> Plateau() => [.. from x in Enumerable.Range(10, 21) from z in Enumerable.Range(20, 21) select new Column(x, z),
        .. from x in Enumerable.Range(18, 5) from z in Enumerable.Range(7, 13) select new Column(x, z)];

    private static GroundCoverage.Result Covered(Columns? dressed = null, IReadOnlyCollection<Column>? route = null)
        => GroundCoverage.Classed(Box, [.. Strip(), .. Plateau()], cell => cell.Z < 7, new Dictionary<Column, int> { [(5, 3)] = 2 }, 2,
            route ?? [], [], dressed);

    [Test]
    public async Task Unused_ground_is_dead_and_named_as_one_patch()
    {
        var read = Covered();

        await Assert.That(read.GroundCells).IsEqualTo(Strip().Count + Plateau().Count);
        await Assert.That(read.DeadCells).IsEqualTo(Plateau().Count);
        await Assert.That(read.DeadPatches.Count).IsEqualTo(1);
        await Assert.That(read.DeadPatches[0].Area).IsEqualTo(Plateau().Count);
        await Assert.That(read.Traffic[Box.IndexOf((5, 3))]).IsEqualTo(2);
    }

    [Test]
    public async Task Dressed_ground_that_is_unused_is_decorated_and_not_dead()
    {
        var read = Covered(dressed: Columns.Of(Plateau()));

        await Assert.That(read.DeadCells).IsEqualTo(0);
        await Assert.That(read.DecoratedCells).IsEqualTo(Plateau().Count);
    }

    [Test]
    public async Task A_route_marks_ground_and_never_a_cell_of_void()
    {
        var read = Covered(route: [(5, 3), (35, 30)]);

        await Assert.That(read.Cells[Box.IndexOf((5, 3))]).IsEqualTo(GroundCoverage.Route);
        await Assert.That(read.Cells[Box.IndexOf((35, 30))]).IsEqualTo(GroundCoverage.Void);
        await Assert.That(read.HaveRoutes).IsTrue();
    }
}
