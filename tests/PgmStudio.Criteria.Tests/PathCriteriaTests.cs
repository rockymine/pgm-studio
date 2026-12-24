using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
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

    /// <summary>A road into a stream of 98 columns between two banks, seven of them wide, up to the column the road reaches.</summary>
    [Test]
    [Arguments(29, false, 7)]
    [Arguments(12, false, 3)]
    [Arguments(29, true, 0)]
    public async Task Water_in_the_way_of_a_road_is_named_with_what_the_road_would_take_away_unless_a_bridge_stands_over_it(int reach, bool bridged, int kept)
    {
        var (road, stream) = (new PieceId(PieceKinds.Stroke, "road", 0), new PieceId(PieceKinds.Fluid, "stream", 0));
        var (record, world) = (new WorldProvenance(), new VoxelWorld());
        record.LayRect(0, 0, 29, 29, 0, 9);
        Column[] wet = [.. Columns.Of(ColumnRect.FromLast(10, 7, 16, 20))], banks = [.. Enumerable.Range(7, 14).SelectMany(z => new Column[] { (9, z), (17, z) })];
        record.Lay(wet, 8, 8, stream, StampParts.Bed);
        record.Lay(wet, 9, 9, stream, StampParts.Fluid);
        record.Lay(banks, 9, 9, stream, StampParts.Bank);
        for (var x = 10; x <= 16; x++)
            for (var z = 7; z <= 20; z++) world.SetBlock(x, 9, z, Blocks.StationaryWater);
        if (bridged) record.LayRect(10, 10, 16, 10, 11, 11, new PieceId(PieceKinds.Object, "bridge", 0));
        LaidBlock[] stated = [.. Enumerable.Range(0, reach + 1).Select(x => new LaidBlock(x, 9, 10, Blocks.Gravel, 0))];
        foreach (var block in stated.Where(block => block.X is < 10 or > 16)) world.SetBlock(block.X, 9, block.Z, Blocks.Gravel);
        var space = new Space(record, world, Layout: new StatedLayout([], Pieces: [new StatedPiece(road, stated)]));

        var faults = Failing.Of(space, PathCriteria.RoadStaysDry, PathCriteria.RoadLaidWhole);

        await Assert.That(faults.Count).IsEqualTo(kept == 0 ? 0 : 1);
        if (kept == 0) return;
        await Assert.That(faults[0].Criterion).IsEqualTo(PathCriteria.RoadStaysDry);
        await Assert.That(faults[0].Raised().Message).Contains($"{kept} blocks not laid where {stream} holds the place").And.Contains($"take away {kept} of its 98 columns");
    }

    [Test]
    public async Task A_floor_that_keeps_blocks_of_a_road_is_reported_and_one_taken_later_is_not()
    {
        var (road, room, later) = (new PieceId(PieceKinds.Stroke, "road", 0), new PieceId(PieceKinds.Spawn, "red", 0), new PieceId(PieceKinds.House, "mill", 0));
        var (record, world) = (new WorldProvenance(), new VoxelWorld());
        record.LayRect(0, 0, 29, 29, 0, 9);
        record.LayRect(10, 8, 14, 12, 9, 9, room);
        record.Road(road, [.. Enumerable.Range(15, 15).Select(x => (x, 10))], 9);
        record.LayRect(20, 10, 21, 10, 9, 9, later);
        LaidBlock[] stated = [.. Enumerable.Range(12, 18).Select(x => new LaidBlock(x, 9, 10, Blocks.Gravel, 0))];
        var space = new Space(record, world, Layout: new StatedLayout([], Pieces: [new StatedPiece(road, stated)]));

        var faults = Failing.Of(space, PathCriteria.RoadStaysDry, PathCriteria.RoadLaidWhole);

        await Assert.That(faults.Count).IsEqualTo(1);
        await Assert.That(faults[0].Criterion.Verdict).IsNull();
        await Assert.That(faults[0].Raised().Message).Contains($"3 blocks not laid where {room.For(PieceKinds.House)} holds the place");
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
