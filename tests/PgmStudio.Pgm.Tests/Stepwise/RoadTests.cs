using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Pgm.Stepwise;

namespace PgmStudio.Pgm.Tests.Stepwise;

/// <summary>A road laid along a <c>road</c> line place: its width across the line, its thickness, the heights it
/// follows, a branch joined to the road it leaves, and a road through the board's centre.</summary>
public sealed class RoadTests
{
    private static readonly RoadParameters Unbedded = new(Bedded: false);

    // The courses the road step owns, per column, from its entry in the record.
    private static Dictionary<(int X, int Z), List<ColumnSegment>> Columns(StepwiseGround ground, params string[] roads)
    {
        var columns = new Dictionary<(int X, int Z), List<ColumnSegment>>();
        foreach (var road in roads)
            foreach (var run in ground.Record!.Entry(Road.StepName(road))!.Placed)
            {
                if (!columns.TryGetValue(run.Cell, out var runs)) columns[run.Cell] = runs = [];
                runs.Add(run);
            }
        return columns;
    }

    private static double Distance(IReadOnlyList<Vec3> line, int x, int z) =>
        Polyline.Nearest([.. line.Select(point => new[] { point.X, point.Z })], x + 0.5, z + 0.5).Distance;

    [Test]
    public async Task A_straight_road_covers_the_columns_within_half_its_width_two_courses_thick()
    {
        var board = StepwiseBoards.Whole(StepwiseBoards.RoadPlace("road", (-15, 10, 10), (0, 10, 10), (15, 10, 10)));

        var ground = StepwiseGround.Run(board, [Road.Lay("road", Unbedded)]);
        var columns = Columns(ground, "road");

        for (var x = -10; x <= 10; x++)
        {
            var across = columns.Keys.Where(cell => cell.X == x).Select(cell => cell.Z).Order().ToList();
            await Assert.That(across).IsEquivalentTo(Enumerable.Range(8, 5).ToList());
        }
        await Assert.That(columns.Values.All(runs => runs is [{ YFloor: 9, YTop: 11 }])).IsTrue();
    }

    [Test]
    public async Task A_curved_road_keeps_its_width_and_its_thickness_round_the_bend()
    {
        var board = StepwiseBoards.Whole(StepwiseBoards.RoadPlace("road", (-15, -10, 12), (0, 15, 12), (15, -10, 12)));
        var parameters = new RoadParameters(Width: 4, Bedded: false);

        var ground = StepwiseGround.Run(board, [Road.Lay("road", parameters)]);
        var columns = Columns(ground, "road");
        var line = Road.Sampled(Road.Line(board, ground.Record!, "road", null));

        var tooFar = columns.Keys.Count(cell => Distance(line, cell.X, cell.Z) > parameters.Width / 2 + 0.75);
        var missed = 0;
        for (var x = -12; x <= 12; x++)
            for (var z = -15; z <= 20; z++)
                if (Distance(line, x, z) < parameters.Width / 2 - 0.75 && !columns.ContainsKey((x, z))) missed++;
        await Assert.That(tooFar).IsEqualTo(0);
        await Assert.That(missed).IsEqualTo(0);
        await Assert.That(columns.Values.All(runs => runs is [{ YFloor: 11, YTop: 13 }])).IsTrue();
    }

    [Test]
    public async Task A_road_climbs_with_the_heights_its_knots_state()
    {
        var board = StepwiseBoards.Whole(StepwiseBoards.RoadPlace("road", (-15, 10, 6), (0, 10, 12), (15, 10, 18)));

        var ground = StepwiseGround.Run(board, [Road.Lay("road", Unbedded)]);
        var columns = Columns(ground, "road");

        var previous = int.MinValue;
        for (var x = -15; x <= 14; x++)
        {
            var top = columns[(x, 10)].Max(run => run.YTop) - 1;
            var stated = 12 + (x + 0.5 - 0.5) * 6 / 15.0;
            await Assert.That(Math.Abs(top - Math.Floor(stated))).IsLessThanOrEqualTo(1);
            await Assert.That(top).IsGreaterThanOrEqualTo(previous);
            previous = top;
        }
        await Assert.That(columns[(0, 10)].Max(run => run.YTop) - 1).IsEqualTo(12);
    }

    [Test]
    public async Task A_branch_meets_the_road_it_leaves_with_no_gap_and_no_doubled_column()
    {
        var board = StepwiseBoards.Whole(
            StepwiseBoards.RoadPlace("main", (-15, 10, 10), (0, 10, 10), (15, 10, 10)),
            StepwiseBoards.RoadPlace("branch", (4, 16, 14), (8, 22, 10), (12, 27, 10)));

        var ground = StepwiseGround.Run(board,
            [Road.Lay("main", Unbedded), Road.Lay("branch", Unbedded with { Leaves = "main" })]);
        var columns = Columns(ground, "main", "branch");

        var reached = new HashSet<(int X, int Z)>();
        var frontier = new Queue<(int X, int Z)>([columns.Keys.First()]);
        while (frontier.TryDequeue(out var cell))
        {
            if (!columns.ContainsKey(cell) || !reached.Add(cell)) continue;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) frontier.Enqueue((cell.X + dx, cell.Z + dz));
        }
        await Assert.That(reached.Count).IsEqualTo(columns.Count);
        var doubled = columns.Count(column => column.Value.Select(run => (run.YFloor, run.YTop)).Distinct().Count() > 1);
        await Assert.That(doubled).IsEqualTo(0);
        await Assert.That(ground.Record!.Entry(Road.StepName("branch"))!.Read).IsEquivalentTo(new[] { "branch", "main" });
    }

    [Test]
    public async Task A_road_from_the_centre_runs_on_through_it_into_its_image()
    {
        var board = StepwiseBoards.HalfTurn(StepwiseBoards.RoadPlace("road", (-0.5, -0.5, 10), (6, 8, 10), (4, 15, 11), (-5, 21, 12)));

        var ground = StepwiseGround.Run(board, [Floor.Rectangle(4), Road.Lay("road", new RoadParameters())]);
        var line = Road.Line(board, ground.Record!, "road", null);
        var laid = ground.Steps[^1];

        await Assert.That(line.Knots.Count).IsEqualTo(7);
        await Assert.That(line.Knots[0]).IsEqualTo(new Vec3(4.5, 12, -21.5));
        var centre = Road.Course(line.Point(3).Y);
        foreach (var cell in new[] { (0, 0), (0, -1), (-1, 0), (-1, -1) })
            await Assert.That(Enumerable.Range(0, 32).Last(y => ground.BlockAt(laid, cell.Item1, y, cell.Item2).Id != 0)).IsBetween(centre - 1, centre);
        var bedded = ground.Cells().Count(cell => ground.BlockAt(laid, cell.X, 9, cell.Z).Id != 0
            && Enumerable.Range(5, 4).Any(y => ground.BlockAt(laid, cell.X, y, cell.Z).Id == 0));
        await Assert.That(bedded).IsEqualTo(0);
    }
}
