using PgmStudio.Geom;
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
        record.Lay(Enumerable.Range(0, 10).Select(x => new Column(x, -6)), 12, 12, Level, StampParts.Paving);
        record.Lay(Enumerable.Range(10, 10).Select(x => new Column(x, -6)), 10, 10, Level, StampParts.Paving);
        record.Road(Hillside, [.. Enumerable.Range(0, 20).Select(x => (x, 0))], 10);

        var faults = Failing.Of(new Space(record), PathCriteria.All);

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

        var faults = Failing.Of(new Space(record), PathCriteria.PathOverNothingBuilt);

        await Assert.That(faults.Select(fault => fault.Subject.ToString())).IsEquivalentTo([over.ToString()]);
        await Assert.That(faults[0].Where).IsEquivalentTo(new BlockPlace[] { (10, 10, 12), (11, 10, 12), (12, 10, 12), (13, 10, 12) });
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_stroke_inside_a_house_fails_whichever_was_laid_first_and_one_at_its_edge_passes(bool houseFirst)
    {
        var inside = new PieceId(PieceKinds.Stroke, "inside", 0);
        var edge = new PieceId(PieceKinds.Stroke, "edge", 0);
        var house = new PieceId(PieceKinds.House, "mill", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 29, 29, 0, 9);
        if (houseFirst) record.LayRect(10, 10, 14, 14, 10, 14, house);
        record.Lay([(8, 12), (9, 12), (10, 12), (11, 12), (12, 12)], 9, 9, inside, StampParts.Paving);
        record.Lay([(9, 14), (10, 14), (11, 14), (15, 14)], 9, 9, edge, StampParts.Paving);
        if (!houseFirst) record.LayRect(10, 10, 14, 14, 10, 14, house);

        var faults = Failing.Of(new Space(record), PathCriteria.StrokeOutsideBuildings);

        await Assert.That(faults.Select(fault => (fault.Subject.ToString(), $"{fault.Against}"))).IsEquivalentTo([(inside.ToString(), house.ToString())]);
        await Assert.That(faults[0].Where).IsEquivalentTo(new BlockPlace[] { (11, 9, 12), (12, 9, 12) });
    }

    [Test]
    public async Task A_stroke_inside_a_spawn_room_is_not_inside_a_building()
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 29, 29, 0, 9);
        record.LayRect(10, 10, 14, 14, 10, 14, new PieceId(PieceKinds.Spawn, "red", 0));
        record.Lay([(11, 12), (12, 12)], 9, 9, new PieceId(PieceKinds.Stroke, "inside", 0), StampParts.Paving);

        await Assert.That(Failing.Of(new Space(record), PathCriteria.StrokeOutsideBuildings)).IsEmpty();
    }
}
