using PgmStudio.Build.Brushes;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests.Dressing;

/// <summary>The channel bed a fluid is cut into and the shore beside it.</summary>
public sealed class FluidBedTests
{
    private static readonly double[][] Straight = [[4, 20], [36, 20]];

    private static StatedOutline Line(double[][] points, double radius, StatedRough? rough = null, string? ends = null) =>
        new() { Type = OutlineKinds.Polyline, Vertices = points, Radius = radius, Rough = rough, Ends = ends };

    private static StatedOutline Circle(double radius, StatedRough? rough = null) =>
        new() { Type = OutlineKinds.Ellipse, CenterX = 50, CenterZ = 50, Radius = radius, Rough = rough };

    [Test]
    public async Task A_channel_bed_is_a_bowl_deepest_on_the_centreline()
    {
        // The whole reason water needs its own carve rather than the path's flat repaint: the fill has to sit
        // in a U, so the deepest cut is on the line the author drew and it rises to a single block at the shore.
        var cells = FluidBed.Cells(Line([[4, 20.5], [36, 20.5]], 4), depth: 4).ToList();
        await Assert.That(cells).IsNotEmpty();

        // Somewhere along the run, the centreline is cut to the full depth and the band's outermost cells to one.
        var onLine = cells.Where(cell => cell.Z == 20).ToList();
        await Assert.That(onLine.Max(cell => cell.Depth)).IsEqualTo(4);
        await Assert.That(cells.Min(cell => cell.Depth)).IsEqualTo(1);

        // At a fixed x the bed only ever shallows towards either bank — a bowl, never a wall.
        foreach (var column in cells.GroupBy(cell => cell.X))
        {
            var ordered = column.OrderBy(cell => cell.Z).ToList();
            var peak = ordered.Select(cell => cell.Depth).ToList().IndexOf(ordered.Max(cell => cell.Depth));
            for (var i = 1; i <= peak; i++) await Assert.That(ordered[i].Depth).IsGreaterThanOrEqualTo(ordered[i - 1].Depth);
            for (var i = peak + 1; i < ordered.Count; i++) await Assert.That(ordered[i].Depth).IsLessThanOrEqualTo(ordered[i - 1].Depth);
        }
    }

    [Test]
    public async Task A_deeper_channel_cuts_a_deeper_centreline()
    {
        int Centre(double depth)
            => FluidBed.Cells(Line(Straight, 3), depth).Where(cell => cell.Z == 20).Max(cell => cell.Depth);

        await Assert.That(Centre(6)).IsGreaterThan(Centre(2));
    }

    private static StatedRough Rough(double share, double cell = 5, uint seed = 5) => new() { Cell = cell, Share = share, Seed = seed };

    [Test]
    public async Task A_rough_channel_narrows_and_widens_by_at_most_its_share()
    {
        const double radius = 6;
        List<double> HalfWidths(StatedRough? rough) => [.. FluidBed.Cells(Line([[4, 20.5], [96, 20.5]], radius, rough), depth: 4)
            .GroupBy(cell => cell.X).Select(column => (column.Max(cell => cell.Z) - column.Min(cell => cell.Z) + 1) / 2.0)];

        var (straight, rough) = (HalfWidths(null), HalfWidths(Rough(0.3)));
        await Assert.That(straight.Distinct().Count()).IsEqualTo(1);
        await Assert.That(rough.Max() - rough.Min()).IsGreaterThanOrEqualTo(1.5);
        await Assert.That(rough.Min()).IsGreaterThanOrEqualTo(radius / 1.3 - 1);
        await Assert.That(rough.Max()).IsLessThanOrEqualTo(radius / 0.7 + 1);
    }

    [Test]
    public async Task A_rough_shore_is_one_block_deep_where_it_ends()
    {
        var cells = FluidBed.Cells(Line([[4, 20.5], [96, 20.5]], 6, Rough(0.25, 8)), depth: 4).ToList();
        var deepest = cells.GroupBy(cell => cell.X).Select(column => (Shore: column.MaxBy(cell => cell.Z).Depth, Line: column.Max(cell => cell.Depth))).ToList();
        await Assert.That(deepest.All(column => column.Shore <= 2 && column.Line == 4)).IsTrue();
    }

    [Test]
    public async Task A_share_of_0_moves_no_block()
    {
        await Assert.That(FluidBed.Cells(Line(Straight, 3, Rough(0)), 3).SequenceEqual(FluidBed.Cells(Line(Straight, 3), 3))).IsTrue();
        await Assert.That(FluidBed.PoolCells(Circle(9, Rough(0)), 3, 3).SequenceEqual(FluidBed.PoolCells(Circle(9), 3, 3))).IsTrue();
        await Assert.That(FluidBed.BasinCells(Circle(9, Rough(0))).SequenceEqual(FluidBed.BasinCells(Circle(9)))).IsTrue();
    }

    [Test]
    [Arguments(0.2)]
    [Arguments(0.5)]
    public async Task A_rough_pond_moves_its_shore_by_at_most_its_share_of_the_way_from_the_middle(double share)
    {
        const double radius = 20;
        var wet = FluidBed.BasinCells(Circle(radius, Rough(share, 8))).ToHashSet();
        double FromMiddle(Column at) => double.Hypot(at.Centre[0] - 50, at.Centre[1] - 50);
        var shore = wet.Where(at => at.Beside().Any(beside => !wet.Contains(beside))).Select(FromMiddle).ToList();

        await Assert.That(shore.Max()).IsLessThanOrEqualTo(radius / (1 - share) + 1);
        await Assert.That(shore.Min()).IsGreaterThanOrEqualTo(radius / (1 + share) - 2);
        await Assert.That(shore.Max()).IsGreaterThan(radius + 1);
        await Assert.That(shore.Min()).IsLessThan(radius - 1);
    }

    [Test]
    public async Task A_pool_and_a_basin_of_one_outline_have_one_shore()
    {
        var bay = new StatedOutline { Type = OutlineKinds.Polygon, Vertices = [[0, 0], [40, 0], [40, 12], [18, 12], [18, 34], [0, 34]], Rough = Rough(0.15) };
        var pool = FluidBed.PoolCells(bay, 4, 3).ToList();
        await Assert.That(pool.Select(cell => new Column(cell.X, cell.Z)).ToHashSet().SetEquals(FluidBed.BasinCells(bay))).IsTrue();
        await Assert.That(pool.Min(cell => cell.Depth)).IsEqualTo(1);
        await Assert.That(pool.Max(cell => cell.Depth)).IsEqualTo(3);
    }

    [Test]
    public async Task Another_seed_draws_another_shore()
    {
        HashSet<Column> Shore(uint seed) => [.. FluidBed.BasinCells(Circle(20, Rough(0.1, seed: seed)))];
        await Assert.That(Shore(5).SetEquals(Shore(5))).IsTrue();
        await Assert.That(Shore(5).SetEquals(Shore(6))).IsFalse();
    }

    [Test]
    public async Task A_long_pond_is_as_rough_at_its_ends_as_at_its_sides()
    {
        StatedOutline Long(StatedRough? rough) => new() { Type = OutlineKinds.Rectangle, MinX = 0, MinZ = 0, MaxX = 120, MaxZ = 20, Rough = rough };
        var (straight, rough) = (FluidBed.BasinCells(Long(null)).ToHashSet(), FluidBed.BasinCells(Long(Rough(0.2, 8))).ToHashSet());
        var beyond = rough.Except(straight).ToList();

        await Assert.That(beyond.Any(at => at.Z < 0 || at.Z >= 20)).IsTrue();
        await Assert.That(beyond.All(at => at.X >= -3 && at.X < 123 && at.Z >= -3 && at.Z < 23)).IsTrue()
            .Because("the shore moves by its share of the 10 blocks to the middle, whichever end it lies on");
    }

    [Test]
    public async Task A_tapered_channel_narrows_at_its_ends_and_stays_shallow_at_its_shore()
    {
        var columns = FluidBed.Cells(Line([[4, 20.5], [96, 20.5]], 6, ends: "tapered"), depth: 5).GroupBy(cell => cell.X).ToDictionary(cells => cells.Key, cells => cells.ToList());

        await Assert.That(columns[5].Count * 2).IsLessThan(columns[50].Count);
        await Assert.That(columns.Values.All(cells => cells.MaxBy(cell => cell.Z).Depth <= 3 && cells.Max(cell => cell.Depth) == 5)).IsTrue();
    }

    [Test]
    public async Task A_round_ended_channel_carves_round_its_ends()
    {
        var square = FluidBed.Cells(Line([[4, 20.5], [36, 20.5]], 3), depth: 2).ToList();
        var round = FluidBed.Cells(Line([[4, 20.5], [36, 20.5]], 3, ends: "round"), depth: 2).ToList();

        await Assert.That(square.Min(cell => cell.X)).IsEqualTo(4);
        await Assert.That(round.Min(cell => cell.X)).IsEqualTo(1);
        await Assert.That(round.Max(cell => cell.X)).IsEqualTo(38);
    }
}
