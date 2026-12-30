using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A line that states <c>rough</c> has an edge that wanders by the place it stands at.</summary>
public sealed class RoughLineTests
{
    private const double HalfWidth = 4, Share = 0.4;

    private static SketchShape Line(StatedRough? rough, string? ends = null, int points = 2) => new()
    {
        Id = "wall", Type = ShapeKinds.Polyline, Radius = HalfWidth, Ends = ends, Rough = rough,
        Vertices = [.. Enumerable.Range(0, points).Select(at => new[] { 60.0 * at / (points - 1), 0 })],
    };

    private static StatedRough Rough(uint? seed = 7, double share = Share, double cell = 8) => new() { Cell = cell, Share = share, Seed = seed };

    private static HashSet<Column> CellsOf(SketchShape line) => [.. SketchRasterizer.ShapeOf(line).Cells()];

    [Test]
    [Arguments(null)]
    [Arguments("round")]
    public async Task A_line_through_61_points_has_the_edge_of_the_line_through_2(string? ends) =>
        await Assert.That(CellsOf(Line(Rough(), ends, 61)).SetEquals(CellsOf(Line(Rough(), ends)))).IsTrue();

    [Test]
    public async Task The_edge_wanders_no_further_than_its_share_and_does_wander()
    {
        var cells = CellsOf(Line(Rough()));
        var least = CellsOf(new() { Type = ShapeKinds.Polyline, Radius = HalfWidth / (1 + Share), Vertices = [[0, 0], [60, 0]] });
        var most = CellsOf(new() { Type = ShapeKinds.Polyline, Radius = HalfWidth / (1 - Share), Vertices = [[0, 0], [60, 0]] });

        await Assert.That(least.Except(cells).Count()).IsEqualTo(0);
        await Assert.That(cells.Except(most).Count()).IsEqualTo(0);
        await Assert.That(cells.GroupBy(cell => cell.X).Select(row => row.Count()).Distinct().Count()).IsGreaterThan(2);
    }

    [Test]
    public async Task No_rough_and_a_share_of_0_are_the_even_line()
    {
        var even = CellsOf(Line(null));
        await Assert.That(even.Count).IsEqualTo(60 * 8);
        await Assert.That(CellsOf(Line(Rough(share: 0))).SetEquals(even)).IsTrue();
        await Assert.That(CellsOf(Line(Rough())).SetEquals(even)).IsFalse();
    }

    [Test]
    public async Task Another_seed_and_another_cell_draw_another_edge()
    {
        var first = CellsOf(Line(Rough()));
        await Assert.That(CellsOf(Line(Rough())).SetEquals(first)).IsTrue();
        await Assert.That(CellsOf(Line(Rough(seed: 8))).SetEquals(first)).IsFalse();
        await Assert.That(CellsOf(Line(Rough(cell: 16))).SetEquals(first)).IsFalse();
        await Assert.That(CellsOf(Line(Rough(seed: null))).SetEquals(CellsOf(Line(Rough(seed: 0))))).IsTrue();
    }

    [Test]
    public async Task A_rough_line_keeps_the_ends_it_states()
    {
        var (square, round, tapered) = (CellsOf(Line(Rough())), CellsOf(Line(Rough(), "round")), CellsOf(Line(Rough(), "tapered")));

        await Assert.That((square.Min(cell => cell.X), square.Max(cell => cell.X))).IsEqualTo((0, 59));
        await Assert.That(round.Min(cell => cell.X)).IsBetween(-7, -2);
        await Assert.That(round.Max(cell => cell.X)).IsBetween(61, 66);
        await Assert.That(round.Where(cell => cell.X is >= 0 and < 60).ToHashSet().SetEquals(square)).IsTrue();
        await Assert.That(tapered.Except(square).Count()).IsEqualTo(0);
        await Assert.That(tapered.Count(cell => cell.X < 3)).IsLessThan(square.Count(cell => cell.X < 3));
    }

    [Test]
    [Arguments(null)]
    [Arguments("round")]
    [Arguments("tapered")]
    public async Task The_outline_lies_on_the_edge_of_the_blocks(string? ends)
    {
        var line = SketchRasterizer.ShapeOf(Line(Rough(), ends));
        var (cells, outlined) = (Columns.Of(line.Cells()), Columns.Of(Shape.Inside(line.Outline)));

        await Assert.That(cells.Except(outlined).Count + outlined.Except(cells).Count()).IsLessThan(cells.Count / 20);
    }

    [Test]
    public async Task A_paint_rule_covers_what_a_ground_line_of_the_same_outline_covers()
    {
        var painted = new SketchImages(null).Of(new PaintOutlineJson { Type = OutlineKinds.Polyline, Radius = HalfWidth, Rough = Rough(), Vertices = [[0, 0], [60, 0]] });

        await Assert.That(CellsOf(Line(Rough())).SetEquals(painted[0].Ground)).IsTrue();
    }

    private static List<(string? Field, string? Rule, Severity? Severity)> Said(string shapes, string rest = "") =>
        [.. SketchLayoutCheck.Check("""{"layers":[{"id":"ground","layout":{"shapes":[""" + shapes + "]}}]" + rest + "}")
            .Where(finding => finding.Field?.Contains("rough") == true || finding.Rule == RequestRules.Unreadable)
            .Select(finding => (finding.Field, finding.Rule, finding.Severity))];

    private static string Wall(string fields) => """{"id":"wall","type":"polyline","vertices":[[0,0],[30,0]],"radius":3,""" + fields + "}";

    [Test]
    [Arguments(""" "rough":null """)]
    [Arguments(""" "rough":{"cell":8,"share":0} """)]
    [Arguments(""" "rough":{"cell":2.5,"share":0.25,"seed":3} """)]
    public async Task A_line_takes_a_rough_edge(string fields) => await Assert.That(Said(Wall(fields))).IsEmpty();

    private static IEnumerable<Finding> Loose(string shapes, string rest = "") =>
        SketchLayoutCheck.Check("""{"layers":[{"id":"ground","layout":{"shapes":[""" + shapes + "]}}]" + rest + "}").Where(finding => finding.Rule == SketchRules.RoughEdgeLoose);

    private static (int Loose, int Holes) Pieces(double halfWidth, double cell, double share, uint seed)
    {
        var cells = Columns.Of(SketchRasterizer.ShapeOf(new()
        {
            Type = ShapeKinds.Polyline, Radius = halfWidth, Rough = Rough(seed, share, cell), Vertices = [[0, 0], [40, 12], [80, 0]],
        }).Cells());
        var beside = Columns.Of(cells.Bounds.Grown(1).CellsAlongZ()).Except(cells);
        return (cells.Components(Neighbours.Eight).Count - 1, beside.Components().Count - 1);
    }

    [Test]
    [Arguments(8.0, 8.0, 0.3)]
    [Arguments(5.0, 8.4, 0.5)]
    [Arguments(8.0, 13.4, 0.5)]
    [Arguments(3.0, 3.0, 0.3)]
    public async Task An_edge_within_the_limit_all_but_always_stays_in_one_piece(double halfWidth, double cell, double share)
    {
        await Assert.That(Enumerable.Range(0, 40).Count(seed => Pieces(halfWidth, cell, share, (uint)seed) != (0, 0))).IsLessThanOrEqualTo(1);
        var rough = FormattableString.Invariant($"\"radius\":{halfWidth},\"rough\":{{\"cell\":{cell},\"share\":{share}}}");
        await Assert.That(Loose("{\"id\":\"wall\",\"type\":\"polyline\",\"vertices\":[[0,0],[80,0]]," + rough + "}")).IsEmpty();
    }

    [Test]
    public async Task An_edge_past_the_limit_comes_loose_and_the_complaint_names_the_cell_it_needs()
    {
        await Assert.That(Enumerable.Range(0, 40).Count(seed => Pieces(8, 5, 0.5, (uint)seed) != (0, 0))).IsGreaterThan(10);

        const string rough = """ "type":"polyline","vertices":[[0,0],[80,0]],"radius":8,"rough":{"cell":5,"share":0.5} """;
        var ground = Loose("{\"id\":\"wall\"," + rough + "}").Single();
        await Assert.That(ground.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(ground.Message).IsEqualTo("shape 'wall' has a cell of 5 blocks, less than 13.4 blocks: blocks come loose from its edge");
        var paint = Loose("", ",\"paint\":[{\"id\":\"road\",\"material\":{\"kind\":\"solid\",\"id\":1},\"outline\":{" + rough + "}}]").Single();
        await Assert.That(paint.Field).IsEqualTo("paint[0].outline.rough.cell");
    }

    [Test]
    [Arguments(""" "rough":{} """, 2)]
    [Arguments(""" "rough":{"cell":8} """, 1)]
    [Arguments(""" "rough":{"share":0.3} """, 1)]
    [Arguments(""" "rough":{"cell":1,"share":0.1} """, 1)]
    [Arguments(""" "rough":{"cell":8,"share":0.6} """, 1)]
    [Arguments(""" "rough":{"cell":8,"share":-0.1} """, 1)]
    [Arguments(""" "rough":{"cell":8,"share":0.3},"sides":{"left":{"setback":[4,6],"rise":[2,4]}} """, 1)]
    [Arguments(""" "rough":{"cell":8,"share":0.3},"role":"wool_room" """, 1)]
    [Arguments(""" "rough":{"cell":8,"share":0.3},"operation":"enclose" """, 1)]
    public async Task A_rough_edge_that_cannot_be_drawn_is_refused(string fields, int times) =>
        await Assert.That(Said(Wall(fields)).Select(said => said.Severity)).IsEquivalentTo(Enumerable.Repeat((Severity?)Severity.Refusal, times));

    [Test]
    [Arguments("""{"id":"a","type":"rectangle","min_x":0,"min_z":0,"max_x":9,"max_z":9,"rough":{"cell":8,"share":0.3}}""", "")]
    [Arguments("""{"id":"a","type":"ellipse","center_x":0,"center_z":0,"radius":9,"rough":{"cell":8,"share":0.3}}""", "")]
    [Arguments("""{"id":"a","type":"polygon","vertices":[[0,0],[9,0],[9,9]],"rough":{"cell":8,"share":0.3}}""", "")]
    [Arguments("", ""","paint":[{"id":"p","material":{"kind":"solid","id":1},"outline":{"type":"polygon","vertices":[[0,0],[9,0],[9,9]],"rough":{"cell":8,"share":0.3}}}]""")]
    [Arguments("", ""","modifiers":[{"id":"m","op":"mound","mask":{"areas":[{"type":"ellipse","center_x":0,"center_z":0,"radius":9,"rough":{"cell":8,"share":0.3}}]}}]""")]
    public async Task An_outline_that_takes_no_rough_edge_refuses_one(string shapes, string rest) =>
        await Assert.That(Said(shapes, rest).Select(said => said.Severity)).Contains((Severity?)Severity.Refusal);

    [Test]
    [Arguments(""" "outline":{"type":"polyline","vertices":[[0,0],[30,0]],"radius":4,"rough":{"cell":4,"share":CELL}} """)]
    [Arguments(""" "shape":"pool","outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":40,"max_z":9,"rough":{"cell":4,"share":CELL}} """)]
    public async Task A_fluid_whose_shore_comes_loose_is_a_complaint_and_still_builds(string fluid)
    {
        IReadOnlyList<Finding> Heard(string share) => PieceOutlineFields.Complaints("{\"dressing\":{\"pieces\":[{\"kind\":\"fluid\",\"id\":\"beck\"," + fluid.Replace("CELL", share) + "}]}}");

        await Assert.That(Heard("0.4").Single().Rule).IsEqualTo(SketchRules.RoughEdgeLoose);
        await Assert.That(Heard("0.2")).IsEmpty();
    }
}
