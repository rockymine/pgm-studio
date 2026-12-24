using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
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

        var surface = new Dictionary<Column, int>();
        for (var z = -6; z <= 6; z++)
            for (var x = 0; x <= 19; x++) surface[(x, z)] = z == -6 && x <= 9 ? 12 : 10 + Math.Max(0, z) * 2;
        var faults = Failing.Of(new Space(record, Surface: surface), PathCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString())).Distinct()).IsEquivalentTo(
            [(PathCriteria.PathLevelAcross, Hillside.ToString()), (PathCriteria.PathWalkedAlong, Level.ToString())]);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_step_from_the_last_painted_block_is_named_unless_a_wall_fills_the_place_past_it(bool walled)
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 0, 0, 9);
        record.LayRect(5, 0, 5, 0, 0, 7);
        record.Stroke(Level, [(0, 0), (5, 0)]);
        record.Lay(Enumerable.Range(0, 5).Select(x => new Column(x, 0)), 9, 9, Level, StampParts.Paving);
        var world = new VoxelWorld();
        if (walled) for (var y = 8; y < 14; y++) world.SetBlock(5, y, 0, 1);
        var surface = Enumerable.Range(0, 6).ToDictionary(x => new Column(x, 0), x => x < 5 ? 10 : 8);

        var faults = Failing.Of(new Space(record, world, Surface: surface), PathCriteria.PathWalkedAlong);

        await Assert.That(faults.Count).IsEqualTo(walled ? 0 : 1);
    }

    [Test]
    public async Task A_step_up_from_the_last_painted_block_is_named_and_one_past_the_paint_is_not()
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 0, 0, 9);
        record.LayRect(5, 0, 7, 0, 0, 12);
        record.LayRect(8, 0, 9, 0, 0, 15);
        record.Stroke(Level, [(0, 0), (9, 0)]);
        record.Lay(Enumerable.Range(0, 5).Select(x => new Column(x, 0)), 9, 9, Level, StampParts.Paving);
        var surface = Enumerable.Range(0, 10).ToDictionary(x => new Column(x, 0), x => x < 5 ? 10 : x < 8 ? 13 : 16);

        var faults = Failing.Of(new Space(record, Surface: surface), PathCriteria.PathWalkedAlong);

        await Assert.That(faults.Select(fault => fault.Subject.ToString())).IsEquivalentTo([Level.ToString()]);
        await Assert.That(faults[0].Where).IsEquivalentTo(new BlockPlace[] { (4, 9, 0) });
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
    [Arguments(PieceKinds.Spawn)]
    [Arguments(PieceKinds.WoolRoom)]
    public async Task A_stroke_inside_a_spawn_or_a_wool_room_is_inside_a_house(string use)
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 29, 29, 0, 9);
        record.LayRect(10, 10, 14, 14, 10, 14, new PieceId(use, "red", 0));
        record.Lay([(11, 12), (12, 12)], 9, 9, new PieceId(PieceKinds.Stroke, "inside", 0), StampParts.Paving);

        var fault = Failing.Of(new Space(record), PathCriteria.StrokeOutsideBuildings).Single();

        await Assert.That($"{fault.Against}").IsEqualTo($"house:{use}:red#0");
    }
}
