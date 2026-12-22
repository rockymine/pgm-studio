using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class PathCriteriaTests
{
    private static readonly PieceId Level = new(PieceKinds.Stroke, "level", 0);
    private static readonly PieceId Hillside = new(PieceKinds.Stroke, "hillside", 0);

    [Test]
    public async Task A_path_along_a_hillside_tilts_and_one_stepping_down_a_ledge_is_not_walked()
    {
        var record = new WorldProvenance();
        for (var z = -6; z <= 6; z++) record.LayRect(0, z, 19, z, 0, 9 + Math.Max(0, z) * 2);
        record.LayRect(0, -6, 9, -6, 10, 11);
        record.Stroke(Level, [(0, -6), (19, -6)]);
        record.Lay(Enumerable.Range(0, 10).Select(x => (x, -6)), 12, 12, Level, StampParts.Paving);
        record.Lay(Enumerable.Range(10, 10).Select(x => (x, -6)), 10, 10, Level, StampParts.Paving);
        record.Road(Hillside, [.. Enumerable.Range(0, 20).Select(x => (x, 0))], 10);

        var faults = CriteriaCatalogue.Judge(new Space(record), PathCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString())).Distinct()).IsEquivalentTo(
            [(PathCriteria.PathLevelAcross, Hillside.ToString()), (PathCriteria.PathWalkedAlong, Level.ToString())]);
    }

    [Test]
    public async Task A_path_beside_a_house_passes_and_one_laid_over_its_blocks_fails()
    {
        var beside = new PieceId(PieceKinds.Stroke, "beside", 0);
        var over = new PieceId(PieceKinds.Stroke, "over", 0);
        var house = new PieceId(PieceKinds.House, "mill", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 29, 29, 0, 9);
        record.LayRect(10, 10, 19, 19, 10, 14, house);
        record.Road(beside, [.. Enumerable.Range(0, 10).Select(x => (x, 9))], 10);
        record.Road(over, [.. Enumerable.Range(8, 6).Select(x => (x, 12))], 10);

        var faults = CriteriaCatalogue.Judge(new Space(record), PathCriteria.PathOverNothingBuilt);

        await Assert.That(faults.Select(fault => fault.Subject.ToString())).IsEquivalentTo([over.ToString()]);
        await Assert.That(faults[0].Where).IsEquivalentTo([(10, 10, 12), (11, 10, 12), (12, 10, 12), (13, 10, 12)]);
    }
}
