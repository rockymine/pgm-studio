using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A polygon stating <c>points</c> is a mesh: it fills the ground of its outline that nothing laid,
/// moves no laid ground, is laid after every other standing shape and is the same on every image.</summary>
public sealed class SketchMeshTests
{
    private const int Peak = 20;

    /// <summary>The most two neighbouring columns of a mesh may differ by on the board below, in courses.</summary>
    private const int Step = 2;

    private const string Road = """
          { "id": "pad", "type": "rectangle", "operation": "add", "height_mode": "level",
            "min_x": 60, "min_z": -40, "max_x": 64, "max_z": -36, "height": 6, "floor": 0 },
          { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": 1.5, "floor": 0,
            "vertices": [[10, -20], [24, -8], [34, 0], [44, -4], [58, 20]],
            "anchor_heights": [9, 10, 11, 12, 12], "stroke_seed": 11,
            "sides": { "left": { "setback": [4, 6], "rise": [2, 4] }, "right": { "setback": [3, 5], "rise": [1, 3] } } }
    """;

    private static string Land(bool mesh, string bounds, string points) =>
        $$"""{ "id": "land", "type": "polygon", "operation": "add", "floor": 0, "vertices": {{bounds}} {{(mesh ? $", \"points\": {points}" : "")}} }""";

    // A board with no symmetry: a pad, a road with lofted sides and the land round them, a mesh or a plain plate.
    private static string Open(bool mesh, bool first = false, string points = "[[70.5, 30.5, 20]]",
                               string modifiers = "", string scope = "")
    {
        var land = Land(mesh, "[[-30, -60], [100, -60], [100, 60], [-30, 60]]", points);
        if (scope.Length > 0) land = land[..^1] + $", \"relief_scope\": \"{scope}\" }}";
        return $$"""
        {
          "symmetry": { "mode": "none", "centerX": 0, "centerZ": 0 },
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [ {{(first ? $"{land},{Road}" : $"{Road},{land}")}} ], "groups": [] } }],
          "modifiers": [ {{modifiers}} ], "fixes": 0
        }
        """;
    }

    // A pit in open ground, and noise over the whole board, the road in it.
    private const string Pit = """
        { "id": "pit", "op": "crater", "mask": { "areas": [ { "kind": "ellipse", "at": [70.5, 30.5], "rx": 12, "rz": 12 } ], "mirror": false },
          "floor": 3, "slope": 1 }
        """;

    private const string Rough = """
        { "id": "rough", "op": "noise", "mask": { "areas": [ { "kind": "board" } ] },
          "sizes": [ { "cell": 9, "octaves": 2, "rise": 6 } ], "seed": 7 }
        """;

    /// <summary>How far a column lies from the nearest column of <paramref name="held"/>, in blocks; 99 where none
    /// lies within 12.</summary>
    private static double Clear((int X, int Z) cell, HashSet<(int X, int Z)> held)
    {
        var nearest = 99.0;
        for (var dx = -12; dx <= 12; dx++)
            for (var dz = -12; dz <= 12; dz++)
                if (held.Contains((cell.X + dx, cell.Z + dz))) nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dz * dz));
        return nearest;
    }

    // The drawn half of a half-turn board, its land reaching the centre line.
    private static string Half(bool grouped, bool mesh = true) => $$"""
    {
      "symmetry": { "mode": "rot_180", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [ {{Road}}, {{Land(mesh, "[[0, -40], [80, -40], [80, 40], [0, 40]]", "[[60.5, -20.5, 14], [0.5, 10.5, 9]]")}} ],
        "groups": [ {{(grouped ? """{ "id": "half", "mirrors": true, "shapeIds": ["pad", "road", "land"] }""" : "")}} ]
      } }],
      "fixes": 0
    }
    """;

    private static Dictionary<(int X, int Z), int> Tops(string layoutJson)
    {
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var column in SketchRasterizer.RasterizeColumns(layoutJson))
            if (!tops.TryGetValue(column.Cell, out var held) || column.YTop > held) tops[column.Cell] = column.YTop;
        return tops;
    }

    private static readonly (int X, int Z)[] Around = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>The columns of the land that are not laid ground and stand more than <see cref="Step"/> from a
    /// neighbour. The plain board's tops say which ground is laid: every column over the land's one course.</summary>
    private static List<string> Walls(Dictionary<(int X, int Z), int> tops, Dictionary<(int X, int Z), int> plain)
    {
        var walls = new List<string>();
        foreach (var (cell, top) in tops.Where(column => plain[column.Key] == 1))
            foreach (var (dx, dz) in Around)
                if (tops.TryGetValue((cell.X + dx, cell.Z + dz), out var beside) && Math.Abs(beside - top) > Step)
                    walls.Add($"{cell} {top} beside {beside}");
        return walls;
    }

    [Test]
    public async Task A_mesh_fills_what_nothing_laid_and_moves_no_laid_ground()
    {
        var (with, plain) = (Tops(Open(mesh: true)), Tops(Open(mesh: false)));

        await Assert.That(with.Keys.ToHashSet().SetEquals(plain.Keys)).IsTrue();
        await Assert.That(with.Where(column => plain[column.Key] > 1).All(column => column.Value == plain[column.Key])).IsTrue();
        await Assert.That(with.All(column => column.Value >= plain[column.Key])).IsTrue();
        await Assert.That(with.Count(column => column.Value > plain[column.Key])).IsGreaterThan(3000);
    }

    [Test]
    public async Task A_mesh_closes_the_wall_a_lofted_side_leaves_where_it_ends_over_the_floor()
    {
        var plain = Tops(Open(mesh: false));

        var open = Walls(plain, plain);
        var closed = Walls(Tops(Open(mesh: true)), plain);

        Console.WriteLine(string.Join("\n", closed.Take(20)));
        await Assert.That(open.Count).IsGreaterThan(100);
        await Assert.That(closed).IsEmpty();
    }

    [Test]
    public async Task The_surface_runs_through_a_stated_point_and_falls_to_the_boards_edge()
    {
        var tops = Tops(Open(mesh: true));

        await Assert.That(Math.Abs(tops[(70, 30)] - Peak)).IsLessThanOrEqualTo(1);
        await Assert.That(tops[(99, 59)]).IsEqualTo(1);
        await Assert.That(tops[(-30, 0)]).IsEqualTo(1);
    }

    [Test]
    public async Task A_stated_point_displaces_only_the_derived_point_it_stands_on()
    {
        var edge = Tops(Open(mesh: true, points: "[[70.5, 30.5, 20], [99.5, 0.5, 12]]"));
        var plain = Tops(Open(mesh: true));

        Console.WriteLine(string.Join(" ", Enumerable.Range(-8, 17).Select(z => $"{z}:{edge[(99, z)]}")));
        await Assert.That(Enumerable.Range(-8, 17).All(z => plain[(99, z)] == 1)).IsTrue();
        await Assert.That(edge[(99, 0)]).IsGreaterThanOrEqualTo(8);
        // The derived points one square either side are kept, so the edge is back at its course 4 blocks away.
        await Assert.That(Enumerable.Range(4, 5).All(away => edge[(99, away)] == 1 && edge[(99, -away)] == 1)).IsTrue();
    }

    [Test]
    public async Task A_stated_point_past_the_outline_states_the_edge_in_place_of_the_derived_points()
    {
        var past = Tops(Open(mesh: true, points: "[[70.5, 30.5, 20], [104.5, -30.5, 12], [104.5, 30.5, 12]]"));
        var plain = Tops(Open(mesh: true));

        Console.WriteLine(string.Join(" ", Enumerable.Range(-6, 13).Select(step => $"{step * 5}:{past[(99, step * 5)]}")));
        await Assert.That(plain[(99, 0)]).IsEqualTo(1);
        // The edge stands between the points stated past it, where the derived ones would hold it to the floor.
        await Assert.That(Enumerable.Range(-6, 13).All(step => past[(99, step * 5)] >= 8)).IsTrue();
    }

    [Test]
    public async Task A_mesh_is_laid_last_whatever_its_place_in_the_document()
    {
        var (last, first) = (Open(mesh: true), Open(mesh: true, first: true));

        var (lastTops, firstTops) = (Tops(last), Tops(first));
        await Assert.That(firstTops.Count).IsEqualTo(lastTops.Count);
        await Assert.That(firstTops.All(column => lastTops[column.Key] == column.Value)).IsTrue();

        var stages = SketchRasterizer.GroundHistory(first).Select(made => made.Name).ToList();
        await Assert.That(stages).IsEquivalentTo(["shapes", "shape:pad", "shape:road", "shape:land"]);
    }

    [Test]
    public async Task The_raised_columns_are_the_meshs_own_stage()
    {
        var board = Open(mesh: true, first: true);
        var plain = Tops(Open(mesh: false));
        var raised = Tops(board).Where(column => column.Value != plain[column.Key]).ToList();

        var land = SketchRasterizer.GroundHistory(board).Single(made => made.Name == "shape:land").Courses;
        await Assert.That(land.Count).IsEqualTo(raised.Count);
        await Assert.That(raised.All(column => land[column.Key] == CourseSet.Span(1, column.Value - 1))).IsTrue();

        // Stopped before the mesh, the ground is the plain board's.
        var before = Tops(SketchSteps.Through(board, "shape:road"));
        await Assert.That(before.All(column => plain[column.Key] == column.Value)).IsTrue();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task An_image_holds_the_columns_the_drawn_half_raised(bool grouped)
    {
        var tops = Tops(Half(grouped));
        var plain = Tops(Half(grouped, mesh: false));

        await Assert.That(tops.Count(column => column.Value > plain[column.Key])).IsGreaterThan(3000);
        foreach (var (cell, top) in tops)
            await Assert.That(tops[new Fold(FoldMode.Rot180).ImageCell(cell.X, cell.Z, 1)]).IsEqualTo(top);
    }

    [Test]
    public async Task The_surface_runs_on_across_the_centre_line()
    {
        var tops = Tops(Half(grouped: true));

        // A point stated on the line stands there, and no column beside the line drops to the floor.
        await Assert.That(tops[(0, 10)]).IsGreaterThanOrEqualTo(8);
        var across = Enumerable.Range(-39, 78).Select(z => Math.Abs(tops[(0, z)] - tops[(-1, z)])).Max();
        await Assert.That(across).IsLessThanOrEqualTo(Step);
    }

    [Test]
    public async Task A_crater_over_a_mesh_is_a_pit_and_moves_no_laid_ground()
    {
        var (bare, pitted) = (Tops(Open(mesh: true)), Tops(Open(mesh: true, modifiers: Pit)));
        var laid = Tops(Open(mesh: false)).Where(column => column.Value > 1).Select(column => column.Key).ToHashSet();

        await Assert.That(pitted[(70, 30)]).IsEqualTo(3);
        await Assert.That(bare[(70, 30)]).IsGreaterThan(15);
        await Assert.That(laid.All(cell => pitted[cell] == bare[cell])).IsTrue();
    }

    [Test]
    public async Task A_modifier_fades_in_over_a_mesh_from_held_ground()
    {
        var (bare, rough) = (Tops(Open(mesh: true)), Tops(Open(mesh: true, modifiers: Rough)));
        var held = Tops(Open(mesh: false)).Where(column => column.Value > 1).Select(column => column.Key).ToHashSet();
        var moved = rough.Where(column => column.Value != bare[column.Key]).Select(column => column.Key).ToList();
        var clear = moved.ToDictionary(cell => cell, cell => Clear(cell, held));

        // The road, its sides and the pad are held, and nothing within 3 blocks of them moves.
        await Assert.That(moved.Count(cell => clear[cell] >= 10)).IsGreaterThan(3000);
        await Assert.That(moved.Where(cell => clear[cell] <= 3).Select(cell => $"{cell}")).IsEmpty();
        await Assert.That(moved.Count(cell => clear[cell] is > 3 and < 10)).IsGreaterThan(200);
    }

    [Test]
    public async Task Ordinary_ground_meets_held_ground_at_a_hard_edge()
    {
        var (bare, rough) = (Tops(Open(mesh: false)), Tops(Open(mesh: false, modifiers: Rough)));
        var held = bare.Where(column => column.Value > 1).Select(column => column.Key).ToHashSet();

        await Assert.That(held.All(cell => rough[cell] == bare[cell])).IsTrue();
        await Assert.That(rough.Count(column => column.Value != bare[column.Key] && Clear(column.Key, held) <= 3)).IsGreaterThan(100);
    }

    [Test]
    public async Task A_mesh_stating_hold_is_not_moved()
    {
        var bare = Tops(Open(mesh: true));
        var held = Tops(Open(mesh: true, modifiers: $"{Pit},{Rough}", scope: "hold"));

        await Assert.That(held.All(column => bare[column.Key] == column.Value)).IsTrue();
    }

    [Test]
    public async Task Points_the_build_cannot_read_are_named()
    {
        var layout = "{\"symmetry\":{\"mode\":\"rot_180\",\"centerX\":0,\"centerZ\":0},"
            + "\"layers\":[{\"base_y\":0,\"layout\":{\"shapes\":["
            + """{"id":"s1","type":"rectangle","min_x":0,"max_x":9,"min_z":0,"max_z":9,"points":[[4,4,6]]},"""
            + """{"id":"s2","type":"polygon","vertices":[[20,0],[29,0],[29,9]],"points":[[24,4]]}"""
            + "],\"groups\":[{\"id\":\"i\",\"name\":\"I\",\"shapeIds\":[\"s1\",\"s2\"]}]}}]}";

        var findings = SketchLayoutCheck.Check(layout);

        await Assert.That(findings.Count(finding => finding.Rule == SketchRules.PerVertexHeightUnread
                                                    && finding.Message.Contains("`points`", StringComparison.Ordinal)
                                                    || finding.Message.Contains("`[x, z, height]`", StringComparison.Ordinal))).IsEqualTo(2);
    }
}
