using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Measures.Tests;

public class HeightDifferenceTests
{
    private static WorldProvenance Field(params (PieceId Piece, int X, int Floor, int Top)[] pieces)
    {
        var record = new WorldProvenance();
        for (var x = 0; x < 4; x++) record.Lay(x, 0, 0, 9);
        foreach (var (piece, x, floor, top) in pieces) record.Lay(x, 0, floor, top, piece);
        return record;
    }

    [Test]
    public async Task A_thing_resting_on_the_ground_in_one_column_has_none()
    {
        var tree = new PieceId("tree", "oak", 0);
        var record = Field((tree, 0, 10, 14), (tree, 1, 13, 14));
        await Assert.That(HeightDifference.OfPieces(record)[tree]).IsEqualTo(0);
    }

    [Test]
    public async Task A_cloud_counts_the_air_under_its_lowest_block()
    {
        var cloud = new PieceId("cloud", "puff", 0);
        var record = Field((cloud, 2, 40, 42));
        await Assert.That(HeightDifference.OfPieces(record)[cloud]).IsEqualTo(30);
        await Assert.That(HeightDifference.Floating(record, 1)[(2, 0)]).IsEqualTo(CourseSet.Span(40, 42));
        await Assert.That(HeightDifference.TopOnGround(record, PieceKinds.Snow)(2, 0)?.Piece.OfTheGround).IsTrue();
    }

    /// <summary>Every column has its own height, so reading the column beside the right one changes the answer.</summary>
    [Test]
    [Arguments(1, 0)]
    [Arguments(-1, 0)]
    [Arguments(0, 1)]
    [Arguments(0, -1)]
    public async Task A_line_along_an_axis_is_read_exactly_the_reach_away_on_both_sides(int dx, int dz)
    {
        const int reach = 3;
        static int Top(int x, int z) => 20 + 7 * x + z * z + 2 * z;
        var record = new WorldProvenance();
        for (var x = -4; x <= 4; x++)
            for (var z = -4; z <= 4; z++)
                record.Lay(x, z, 0, 40 + Top(x, z));
        var line = Enumerable.Range(-1, 3).Select(step => new Column(step * dx, step * dz)).ToList();

        var across = HeightDifference.Across(new Space(record, Surface: new Dictionary<Column, int>()), new PieceId(PieceKinds.Path, "way", 0), line, reach);

        await Assert.That(across[1]).IsEqualTo(Top(-dz * reach, dx * reach) - Top(dz * reach, -dx * reach));
    }

    [Test]
    [Arguments(PieceKinds.Snow, "ground")]
    [Arguments(PieceKinds.Chest, "snow")]
    public async Task The_top_on_the_ground_looks_past_the_kind_its_caller_names(string without, string top)
    {
        var record = Field((new PieceId(PieceKinds.Snow, "alps", 0), 1, 10, 10));
        var found = HeightDifference.TopOnGround(record, without)(1, 0)!.Value.Piece;
        await Assert.That(found.OfTheGround ? "ground" : found.Kind).IsEqualTo(top);
    }

    [Test]
    public async Task A_thing_over_nothing_has_no_height_difference()
    {
        var line = new PieceId("outline", "build", 0);
        var record = new WorldProvenance();
        record.Lay(9, 9, 1, 1, line);
        await Assert.That(HeightDifference.OfPieces(record).ContainsKey(line)).IsFalse();
    }

    [Test]
    public async Task Locally_each_column_counts_its_own_air_and_the_area_takes_the_least()
    {
        var tree = new PieceId("tree", "oak", 0);
        var record = Field((tree, 0, 10, 14), (tree, 1, 13, 14));
        var local = HeightDifference.Local(record, tree);

        await Assert.That((local[(0, 0)], local[(1, 0)])).IsEqualTo((0, 3));
        await Assert.That(HeightDifference.OfPieces(record)[tree]).IsEqualTo(local.Values.Min());
    }

    [Test]
    public async Task A_step_along_a_road_counts_a_floor_another_piece_laid_into_the_ground()
    {
        var road = new PieceId(PieceKinds.Path, "road", 0);
        var crossing = new PieceId(PieceKinds.Path, "crossing", 0);
        var record = Field((road, 0, 9, 9), (crossing, 1, 9, 9));
        var surface = Enumerable.Range(0, 4).ToDictionary(x => new Column(x, 0), _ => 10);
        List<Column> line = [(0, 0), (1, 0), (2, 0)];

        await Assert.That(HeightDifference.Along(new Space(record, Surface: surface), road, line)).IsEquivalentTo(new int?[] { null, 0, 0 });
    }

    [Test]
    public async Task A_step_along_a_road_passes_under_ground_that_hangs_over_it_and_not_into_ground_that_closes_it()
    {
        var road = new PieceId(PieceKinds.Path, "road", 0);
        var beam = new PieceId(PieceKinds.Shape, "beam", 0);
        var record = Field((road, 0, 9, 9), (beam, 1, 12, 12), (beam, 2, 11, 12));
        var surface = new Dictionary<Column, int> { [(0, 0)] = 10, [(1, 0)] = 13, [(2, 0)] = 13 };

        await Assert.That(HeightDifference.Along(new Space(record, Surface: surface), road, [(0, 0), (1, 0), (2, 0)])).IsEquivalentTo(new int?[] { null, 0, 3 });
    }

    [Test]
    public async Task Ground_that_was_cut_away_is_stood_on_where_it_is_left()
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 5);
        record.Lay(2, 0, 0, 15, new PieceId(PieceKinds.Wall, "wall", 0));
        record.Lay(3, 0, 0, 4);
        record.Lay(3, 0, 5, 15, new PieceId(PieceKinds.House, "barn", 0));
        var surface = Enumerable.Range(0, 4).ToDictionary(x => new Column(x, 0), _ => 10);

        var world = new VoxelWorld();
        record.Lay(4, 0, 0, 3);
        record.Lay(4, 0, 4, 9, new PieceId(PieceKinds.Fluid, "beck", 0));
        surface[(4, 0)] = 10;
        world.SetBlock(4, 4, 0, Blocks.Clay);
        for (var y = 5; y <= 9; y++) world.SetBlock(4, y, 0, Blocks.StationaryWater);
        var space = new Space(record, world, Surface: surface);

        await Assert.That(HeightDifference.Standing(space, (4, 0))).IsEqualTo(5).Because("the bed under the water is stood on");
        await Assert.That(HeightDifference.Standing(space, (0, 0))).IsEqualTo(6);
        await Assert.That(HeightDifference.Standing(new Space(record, world), (0, 0))).IsNull().Because("no surface is given");
        await Assert.That(HeightDifference.Standing(space, (1, 0))).IsNull();
        await Assert.That(HeightDifference.Standing(space, (2, 0))).IsNull().Because("a wall took the whole column");
        await Assert.That(HeightDifference.Standing(space, (3, 0))).IsEqualTo(5).Because("a house is no floor in the ground");
    }

    [Test]
    public async Task Ground_cut_away_is_measured_over_the_top_every_image_of_the_piece_lays()
    {
        var (first, image) = (new PieceId(PieceKinds.Fluid, "river", 0), new PieceId(PieceKinds.Fluid, "river", 1));
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 8);
        record.Clear([(0, 0)], 3, 8, first);
        record.Lay(0, 0, 3, 4, first);
        record.Lay(0, 0, 5, 6, image);

        var cut = HeightDifference.CutAway(new Space(record), first);

        await Assert.That(cut[(0, 0)]).IsEqualTo(2);
    }

    [Test]
    public async Task What_floats_is_answered_without_the_kinds_left_out()
    {
        var record = Field((new PieceId(PieceKinds.Cloud, "puff", 0), 1, 40, 42), (new PieceId(PieceKinds.Destroyable, "a", 0), 2, 20, 22));

        await Assert.That(HeightDifference.Floating(record, 1, PieceKinds.Objectives).Keys).IsEquivalentTo(new Column[] { (1, 0) });
    }

    /// <summary>Four columns of ground drawn up to course 10: a lava basin, a thing sunk into it, ground hung overhead and a cut.</summary>
    private static Space Drawn()
    {
        var record = new WorldProvenance();
        var world = new VoxelWorld();
        for (var x = 0; x < 3; x++) record.Lay(x, 0, 0, 9);
        record.Lay(3, 0, 0, 4);
        record.Lay(0, 0, 8, 9, new PieceId("fluid", "lava", 0));
        record.Lay(1, 0, 7, 9, new PieceId("object", "teeth", 0));
        record.Lay(2, 0, 30, 32, new PieceId("shape", "moon", 0));
        foreach (var (cell, courses) in record.Every.Select(entry => (entry.Cell, entry.Held.Courses)))
            for (var y = courses.Lowest; y <= courses.Highest; y++) world.SetBlock(cell.X, y, cell.Z, Blocks.Stone);
        world.SetBlock(0, 9, 0, Blocks.StationaryLava);
        return new Space(record, world, Surface: Enumerable.Range(0, 4).ToDictionary(x => new Column(x, 0), _ => 10));
    }

    [Test]
    [Arguments(0, 9)]
    [Arguments(1, 10)]
    [Arguments(2, 10)]
    [Arguments(3, 5)]
    public async Task The_ground_left_is_a_fluids_bed_a_sunk_things_course_and_nothing_overhead(int x, int course)
        => await Assert.That(HeightDifference.LeftOf(Drawn(), new Column(x, 0))).IsEqualTo(course);

    [Test]
    public async Task A_line_walks_under_ground_that_hangs_overhead()
    {
        List<Column> line = [new(1, 0), new(2, 0), new(3, 0)];
        await Assert.That(HeightDifference.StandingAlong(Drawn(), line)).IsEquivalentTo(new int?[] { 10, 10, 5 });
    }

    /// <summary>A line over a bank at course 10, a bed at course 4 under water, and a second bank, with one thing laid.</summary>
    private static int?[] Walked(int floor, int top, params int[] under)
    {
        var record = new WorldProvenance();
        var world = new VoxelWorld();
        var laid = new Dictionary<Column, CourseSet>();
        for (var x = 0; x < 4; x++)
        {
            var course = x is 1 or 2 ? 4 : 10;
            record.Lay(x, 0, 0, course - 1);
            var held = CourseSet.Span(0, course - 1);
            if (under.Contains(x))
            {
                record.Lay(x, 0, floor, top, new PieceId("object", "deck", 0));
                held = held.Union(CourseSet.Span(floor, top));
            }
            foreach (var y in held.Courses()) world.SetBlock(x, y, 0, Blocks.Stone);
            laid[new Column(x, 0)] = held;
        }
        var surface = Enumerable.Range(0, 4).ToDictionary(x => new Column(x, 0), x => x is 1 or 2 ? 4 : 10);
        var line = Enumerable.Range(0, 4).Select(x => new Column(x, 0)).ToList();
        return [.. HeightDifference.StandingAlong(new Space(record, world, Surface: surface), line, laid)];
    }

    [Test]
    public async Task A_line_walks_over_a_deck_that_it_can_step_onto()
        => await Assert.That(Walked(10, 10, 1, 2)).IsEquivalentTo(new int?[] { 10, 11, 11, 10 });

    [Test]
    public async Task A_line_passes_under_a_thing_it_cannot_step_onto()
        => await Assert.That(Walked(30, 32, 1, 2)).IsEquivalentTo(new int?[] { 10, 4, 4, 10 });

    [Test]
    public async Task A_line_meets_a_wall_laid_on_the_ground_at_its_top()
        => await Assert.That(Walked(10, 15, 3)).IsEquivalentTo(new int?[] { 10, 4, 4, 16 });
}
