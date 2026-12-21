using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A polyline stating <c>sides</c> has ground lofted out from its edge: raised where it stood lower and
/// cut where it stood higher, never over its own band nor over ground an earlier standing shape laid, graded to
/// that ground's rim, and the same on every image.</summary>
public sealed class SketchSidesTests
{
    private const int Plate = 5;
    private const int Pad = 6;

    // The drawn half of a half-turn board: a plate, a low pad standing level beside where the road runs, and a road
    // climbing from course 8 to course 11 that states both its sides.
    private static string Board(bool grouped, bool sides = true, bool fixes = true) => $$"""
    {
      "setup": { "mirror_mode": "rot_180", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "plate", "type": "rectangle", "operation": "add",
            "min_x": 4, "min_z": -30, "max_x": 64, "max_z": 30, "height": {{Plate}}, "floor": 0 },
          { "id": "pad", "type": "rectangle", "operation": "add", "height_mode": "level",
            "min_x": 26, "min_z": -14, "max_x": 30, "max_z": -10, "height": {{Pad}}, "floor": 0 },
          { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": 1.5, "floor": 0,
            "vertices": [[10, -20], [24, -8], [34, 0], [44, -4], [58, 20]],
            "anchor_heights": [9, 10, 11, 12, 12], "stroke_seed": 11
            {{(sides ? """, "sides": { "left": { "setback": [4, 6], "rise": [2, 4] }, "right": { "setback": [3, 5], "rise": [1, 3] } }""" : "")}} }
        ],
        "groups": [ {{(grouped ? """{ "id": "half", "mirrors": true, "shapeIds": ["plate", "pad", "road"] }""" : "")}} ]
      } }]{{(fixes ? "" : """, "fixes": 0""")}}
    }
    """;

    private static Dictionary<(int X, int Z), int> Tops(string layoutJson)
    {
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var column in SketchRasterizer.RasterizeColumns(layoutJson))
            if (!tops.TryGetValue(column.Cell, out var held) || column.YTop > held) tops[column.Cell] = column.YTop;
        return tops;
    }

    private static bool OnPad((int X, int Z) cell) => cell is { X: >= 26 and < 30, Z: >= -14 and < -10 };

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task The_sides_raise_ground_beside_the_road_and_leave_the_road_and_laid_ground_alone(bool grouped)
    {
        // What the sides raise, before the fixes, whose last evens a road's band.
        var (with, without) = (Tops(Board(grouped, fixes: false)), Tops(Board(grouped, sides: false, fixes: false)));

        await Assert.That(with.Keys.ToHashSet().SetEquals(without.Keys)).IsTrue();
        var raised = with.Where(column => column.Value != without[column.Key]).ToList();
        await Assert.That(raised.Count).IsGreaterThan(200);
        await Assert.That(raised.All(column => column.Value > without[column.Key])).IsTrue();
        // The plate is the only ground a side may raise: the road's band and the pad stand over it.
        await Assert.That(raised.All(column => without[column.Key] == Plate)).IsTrue();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task An_image_holds_the_columns_the_drawn_half_raised(bool grouped)
    {
        var tops = Tops(Board(grouped));

        foreach (var (cell, top) in tops)
            await Assert.That(tops[Symmetry.ApplyCell(cell.X, cell.Z, "rot_180", 0, 0)]).IsEqualTo(top);
    }

    [Test]
    public async Task Raised_ground_beside_laid_ground_is_graded_to_its_rim()
    {
        var tops = Tops(Board(grouped: true));
        var plain = Tops(Board(grouped: true, sides: false));

        var beside = tops.Keys.Where(cell => cell.X > 0 && !OnPad(cell) && tops[cell] != plain[cell]
            && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(step => OnPad((cell.X + step.Item1, cell.Z + step.Item2)))).ToList();

        Console.WriteLine(string.Join(" ", beside.Select(cell => $"{cell}:{tops[cell]}")));
        await Assert.That(beside.Count).IsGreaterThan(0);
        await Assert.That(beside.All(cell => Math.Abs(tops[cell] - Pad) <= 1)).IsTrue();
    }

    // A straight line along x whose left side, towards -z, has a flat hugging it out to z -10 and land out to
    // z -landTo, every column of it at course 8; the band stands at course 10.
    private static List<SideLoft.Frame> Hugged(int landTo)
    {
        var centerline = Enumerable.Range(0, 81).Select(step => new[] { step * 0.5, 0.0 }).ToList();
        int? Top(int x, int z) => x is >= -5 and <= 45 && z >= -landTo && z <= 1 ? (z >= -2 ? 10 : 8) : null;
        return SideLoft.Frames(centerline, 1.5, left: true, new SketchSide { Setback = [4, 6], Rise = [2, 2] },
            new Rng(5), Top, laid: (_, z) => z is >= -10 and <= -3, own: (_, z) => z is >= -2 and <= 1);
    }

    [Test]
    public async Task A_frame_aims_across_laid_ground_hugging_the_line_to_the_end_of_the_land()
    {
        var reached = Hugged(landTo: 14);
        var beyond = Hugged(landTo: 20);

        Console.WriteLine(string.Join(" ", reached.Select(frame => $"({frame.Far.X},{frame.Far.Z},{frame.Far.Y})")));
        await Assert.That(reached).IsNotEmpty();
        // Each lands past the land's end, at the line's course and the side's rise.
        await Assert.That(reached.All(frame => frame.Far.Z < -14 && frame.Far.Y == 12 && !frame.OnRim)).IsTrue();
        // Land reaching further than a frame may aim leaves the side with none.
        await Assert.That(beyond).IsEmpty();
    }

    [Test]
    public async Task The_raised_columns_are_the_roads_own_stage()
    {
        var board = Board(grouped: true);
        var history = SketchRasterizer.GroundHistory(board);
        var road = history.Single(made => made.Stage == "shape road").Courses;
        var plain = Tops(Board(grouped: true, sides: false));
        var raised = Tops(board).Where(column => column.Value != plain[column.Key]).Select(column => column.Key).ToList();

        await Assert.That(raised.All(road.ContainsKey)).IsTrue();
        // Stopped before the road settles, the ground holds none of them.
        var before = Tops(SketchSteps.Through(board, "shape pad"));
        await Assert.That(raised.All(cell => before[cell] == Plate)).IsTrue();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Neighbouring_frames_neither_crowd_nor_cross_nor_climb_past_the_sides_limit(bool dramatic)
    {
        var line = Centerline.Of([[0.5, 0.5], [20.5, 14.5], [30.5, 40.5], [10.5, 60.5]]);
        var side = new SketchSide { Setback = [4, 9], Rise = [-6, 14], Dramatic = dramatic };
        var limit = dramatic ? SideLoft.DramaticClimb : SideLoft.Climb;

        var frames = SideLoft.Frames(line, 1.5, left: true, side, new Rng(3), (_, _) => 10, (_, _) => false, (_, _) => false);

        await Assert.That(frames.Count).IsGreaterThan(8);
        for (var at = 1; at < frames.Count; at++)
        {
            var (before, frame) = (frames[at - 1], frames[at]);
            double Apart(Vec3 one, Vec3 other) => Math.Sqrt((one.X - other.X) * (one.X - other.X) + (one.Z - other.Z) * (one.Z - other.Z));
            await Assert.That(Apart(frame.Edge, before.Edge)).IsGreaterThanOrEqualTo(SideLoft.EdgeApart);
            await Assert.That(Apart(frame.Far, before.Far)).IsGreaterThanOrEqualTo(SideLoft.FarApart / 2);
            await Assert.That(Math.Abs(frame.Far.Y - before.Far.Y)).IsLessThanOrEqualTo(limit * Apart(frame.Far, before.Far) + 1e-9);
        }
    }

    private const double BendRadius = 2, BendLeast = 4;

    private static readonly double[][] Bends =
    [
        [10.5, -28.5], [24.5, -26.5], [38.5, -20.5], [50.5, -12.5], [58.5, -10.5], [62.5, -8.5], [63.5, -3.5],
        [63.5, 8.5], [65.5, 15.5], [72.5, 18.5], [78.5, 20.5], [81.5, 26.5], [82.5, 34.5], [96.5, 36.5], [120.5, 30.5],
    ];

    // A road through a tight bend and an S-bend on a plate, both sides stated.
    private static string BendingRoad(bool sides, int seed) => $$"""
    {
      "setup": { "mirror_mode": "none", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "plate", "type": "rectangle", "operation": "add",
            "min_x": 4, "min_z": -45, "max_x": 132, "max_z": 50, "height": {{Plate}}, "floor": 0 },
          { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": {{BendRadius}}, "floor": 0,
            "vertices": [{{string.Join(", ", Bends.Select(point => FormattableString.Invariant($"[{point[0]}, {point[1]}]")))}}],
            "anchor_heights": [7, 7, 8, 8, 9, 9, 10, 11, 12, 13, 14, 14, 15, 15, 15], "stroke_seed": {{seed}}
            {{(sides ? $$""", "sides": { "left": { "setback": [{{BendLeast}}, 6], "rise": [2, 4] }, "right": { "setback": [{{BendLeast}}, 6], "rise": [2, 4] } }""" : "")}} }
        ],
        "groups": []
      } }]
    }
    """;

    /// <summary>The plate columns beside the bending road, within a block of the least setback from its edge, that stand as
    /// they would without sides, each with how far along the road it lies and the road's length.</summary>
    private static (List<((int X, int Z) Cell, double Arc)> Unraised, double Length) UnraisedBesideTheBends(int seed)
    {
        var (with, plain) = (Tops(BendingRoad(sides: true, seed)), Tops(BendingRoad(sides: false, seed)));
        var line = Centerline.Of(Bends);
        var arcs = new double[line.Count];
        for (var at = 1; at < line.Count; at++)
            arcs[at] = arcs[at - 1] + Math.Sqrt(Math.Pow(line[at][0] - line[at - 1][0], 2) + Math.Pow(line[at][1] - line[at - 1][1], 2));

        var unraised = new List<((int X, int Z) Cell, double Arc)>();
        foreach (var (cell, top) in with)
        {
            if (plain[cell] != Plate || top != Plate) continue;
            var (nearest, least) = (0, double.MaxValue);
            for (var at = 0; at < line.Count; at++)
            {
                var distance = Math.Sqrt(Math.Pow(line[at][0] - cell.X - 0.5, 2) + Math.Pow(line[at][1] - cell.Z - 0.5, 2));
                if (distance < least) (nearest, least) = (at, distance);
            }
            // The far points' line runs straight between two frames a least setback out, so it is held to a block less.
            if (least > BendRadius + BendLeast - 1) continue;
            // A column past an end of the line lies beyond the road, not beside it.
            var (end, inner) = nearest == 0 ? (0, 1) : (line.Count - 1, line.Count - 2);
            if ((nearest == 0 || nearest == line.Count - 1)
                && (cell.X + 0.5 - line[end][0]) * (line[end][0] - line[inner][0])
                 + (cell.Z + 0.5 - line[end][1]) * (line[end][1] - line[inner][1]) >= 0) continue;
            unraised.Add((cell, arcs[nearest]));
        }
        return (unraised, arcs[^1]);
    }

    private const double EndStretch = 4;

    [Test]
    [MatrixDataSource]
    public async Task No_column_beside_a_bending_road_is_left_unraised([Matrix(1, 2, 3, 5, 8, 11, 13, 21)] int seed)
    {
        var (unraised, length) = UnraisedBesideTheBends(seed);

        await Assert.That(unraised.Where(column => column.Arc > EndStretch && column.Arc < length - EndStretch)
            .Select(column => column.Cell).ToList()).IsEmpty();
    }

    [Test]
    [MatrixDataSource]
    public async Task The_sides_reach_both_ends_of_the_road([Matrix(1, 2, 3, 5, 8, 11, 13, 21)] int seed)
    {
        var (unraised, length) = UnraisedBesideTheBends(seed);

        await Assert.That(unraised.Where(column => column.Arc <= EndStretch || column.Arc >= length - EndStretch)
            .Select(column => column.Cell).ToList()).IsEmpty();
    }

    [Test]
    public async Task A_side_whose_rise_spans_nought_falls_at_some_stations_and_climbs_at_others()
    {
        const int thick = 12;
        const string board = """
        {
          "setup": { "mirror_mode": "none", "center": { "cx": 0, "cz": 0 } },
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [
              { "id": "plate", "type": "rectangle", "operation": "add",
                "min_x": 0, "min_z": 0, "max_x": 90, "max_z": 40, "height": 12, "floor": 0 },
              { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": 1.5, "floor": 0,
                "height": 12, "vertices": [[6.5, 20.5], [30.5, 16.5], [56.5, 24.5], [84.5, 20.5]], "stroke_seed": 5,
                "sides": { "left": { "setback": [4, 6], "rise": [-3, 4] }, "right": { "setback": [4, 6], "rise": [-3, 4] } } }
            ],
            "groups": []
          } }],
          "fixes": 0
        }
        """;

        // The side's own rise, before the fixes round its corners a block further.
        var moved = Tops(board).Where(column => column.Value != thick).ToList();

        await Assert.That(moved.Count(column => column.Value < thick)).IsGreaterThan(60);
        await Assert.That(moved.Count(column => column.Value > thick)).IsGreaterThan(60);
        await Assert.That(moved.All(column => column.Value >= thick - 3 && column.Value <= thick + 4)).IsTrue();
    }

    [Test]
    public async Task A_shelved_side_has_three_points_across_at_most_and_is_uneven_along_the_line()
    {
        var line = Centerline.Of([[0.5, 0.5], [20.5, 14.5], [30.5, 40.5], [10.5, 60.5]]);
        var side = new SketchSide { Setback = [3, 6], Rise = [9, 13], Dramatic = true, Shelf = true };

        var frames = SideLoft.Frames(line, 0, left: false, side, new Rng(7), (_, _) => 4, (_, _) => false, (_, _) => false);

        await Assert.That(frames.All(frame => frame.Points.Length is 2 or 3)).IsTrue();
        await Assert.That(frames.Count(frame => frame.Shelf is not null)).IsGreaterThan(1);
        await Assert.That(frames.Count(frame => frame.Shelf is null)).IsGreaterThan(1);
        await Assert.That(frames.Select(frame => frame.Far.Y).Distinct().Count()).IsGreaterThan(2);
        foreach (var frame in frames.Where(frame => frame.Shelf is not null))
        {
            var shelf = frame.Shelf!.Value;
            double Out(Vec3 point) => Math.Sqrt((point.X - frame.Edge.X) * (point.X - frame.Edge.X) + (point.Z - frame.Edge.Z) * (point.Z - frame.Edge.Z));
            await Assert.That(shelf.Y).IsBetween(frame.Edge.Y, frame.Far.Y);
            await Assert.That(Out(shelf)).IsLessThan(Out(frame.Far));
        }
    }

    [Test]
    public async Task A_line_without_a_band_lofts_its_side_from_the_ground_under_it()
    {
        const string cliff = """
        {
          "setup": { "mirror_mode": "none", "center": { "cx": 32, "cz": 32 } },
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [
              { "id": "plate", "type": "rectangle", "operation": "add",
                "min_x": 0, "min_z": 0, "max_x": 64, "max_z": 64, "height": 5, "floor": 0 },
              { "id": "cliff", "type": "polyline", "operation": "add", "radius": 0, "floor": 0, "stroke_seed": 7,
                "vertices": [[31, 2], [33, 16], [30, 30], [32, 46], [30, 62]],
                "sides": { "right": { "setback": [3, 6], "rise": [9, 13], "dramatic": true, "shelf": true } } }
            ],
            "groups": []
          } }]
        }
        """;

        var tops = Tops(cliff);
        var raised = tops.Where(column => column.Value != Plate).ToList();

        await Assert.That(SketchRasterizer.GroundHistory(cliff).Select(made => made.Stage).ToList())
            .IsEquivalentTo([.. new[] { "shapes", "shape cliff" }, .. GroundFixes.Stages]);
        await Assert.That(raised.Count).IsGreaterThan(150);
        // Walked from north to south the right side is the west: nothing east of the line is raised, and the
        // face climbs to between 9 and 13 over the ground under the line.
        await Assert.That(raised.All(column => column.Key.X <= 33 && column.Value > Plate)).IsTrue();
        await Assert.That(raised.Max(column => column.Value)).IsBetween(Plate + 9, Plate + 13);
    }

    [Test]
    public async Task Sides_the_build_cannot_read_are_named()
    {
        var layout = "{\"setup\":{\"mirror_mode\":\"rot_180\",\"center\":{\"cx\":0,\"cz\":0}},"
            + "\"layers\":[{\"base_y\":0,\"layout\":{\"shapes\":["
            + """{"id":"s1","type":"rectangle","min_x":0,"max_x":9,"min_z":0,"max_z":9,"sides":{"left":{"setback":[2,4],"rise":[1,2]}}}"""
            + "],\"groups\":[{\"id\":\"i\",\"name\":\"I\",\"shapeIds\":[\"s1\"]}]}}]}";

        var findings = SketchLayoutCheck.Check(layout);

        await Assert.That(findings.Any(finding => finding.Rule == SketchRules.PerVertexHeightUnread
                                                  && finding.Message.Contains("`sides`", StringComparison.Ordinal))).IsTrue();
    }
}
