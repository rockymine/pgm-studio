using System.Reflection;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests;

/// <summary>Every kind of shape answers its outline, its columns and whether a point is inside it.</summary>
public sealed class ShapeTests
{
    [Test]
    public async Task A_rectangle_covers_the_blocks_between_its_corners()
    {
        var rectangle = Shape.Rectangle(2, 3, 6, 5);

        await Assert.That(rectangle.Kind).IsEqualTo(ShapeKind.Area);
        await Assert.That(rectangle.Cells().ToHashSet().SetEquals(
            Enumerable.Range(2, 4).SelectMany(x => new[] { 3, 4 }.Select(z => new Column(x, z))))).IsTrue();
        await Assert.That(rectangle.Holds(5.5, 4.5)).IsTrue();
        await Assert.That(rectangle.Holds(6.5, 4.5)).IsFalse();
    }

    [Test]
    public async Task A_circle_is_an_ellipse_whose_radii_agree()
    {
        var circle = Shape.Circle(10, 10, 6);
        var ellipse = Shape.Ellipse(10, 10, 6, 6);

        await Assert.That(circle.Outline.Count).IsEqualTo(Shape.EllipsePoints);
        await Assert.That(circle.Outline.Zip(ellipse.Outline).All(pair => pair.First.SequenceEqual(pair.Second))).IsTrue();
        await Assert.That(circle.Outline.All(point => point[0] == Math.Round(point[0]) && point[1] == Math.Round(point[1]))).IsTrue()
            .Because("ring points stand on whole blocks");
    }

    [Test]
    public async Task A_quarter_turn_swaps_an_ellipses_radii()
    {
        var wide = Shape.Ellipse(0, 0, 8, 3).Cells().ToHashSet();
        var turned = Shape.Ellipse(0, 0, 8, 3, 90).Cells().ToHashSet();

        await Assert.That(wide.Max(cell => cell.X) - wide.Min(cell => cell.X)).IsGreaterThan(wide.Max(cell => cell.Z) - wide.Min(cell => cell.Z));
        await Assert.That(turned.Max(cell => cell.Z) - turned.Min(cell => cell.Z)).IsGreaterThan(turned.Max(cell => cell.X) - turned.Min(cell => cell.X));
        await Assert.That(turned.Count).IsEqualTo(wide.Count);
    }

    [Test]
    public async Task A_polygon_of_fewer_than_three_corners_covers_nothing()
    {
        var two = Shape.Polygon([[0, 0], [4, 4]]);

        await Assert.That(two.Outline).IsEmpty();
        await Assert.That(two.Cells()).IsEmpty();
    }

    [Test]
    public async Task A_shape_is_data_and_holds_no_function()
    {
        var functions = typeof(Shape).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(field => typeof(Delegate).IsAssignableFrom(field.FieldType)).Select(field => field.Name);

        await Assert.That(functions).IsEmpty();
    }

    [Test]
    public async Task A_curved_edge_is_sampled_and_a_straight_one_is_kept()
    {
        double[][] square = [[0, 0], [8, 0], [8, 8], [0, 8]];
        var curved = Shape.Polygon(square, at => at == 0 ? (null, new double[] { 4, -4 }) : (null, null));

        await Assert.That(curved.Outline.Count).IsEqualTo(Shape.BezierSamples + 3);
        await Assert.That(curved.Cells().Count()).IsGreaterThan(Shape.Polygon(square).Cells().Count())
            .Because("the curve bows the first edge outward");
    }

    [Test]
    public async Task A_line_covers_its_band()
    {
        var line = Shape.Line([[0, 0.5], [10, 0.5]], 2);

        await Assert.That(line.Kind).IsEqualTo(ShapeKind.Line);
        await Assert.That(line.Holds(5, 2)).IsTrue();
        await Assert.That(line.Holds(5, 3)).IsFalse();
    }

    [Test]
    public async Task A_line_on_a_grid_line_two_blocks_wide_fills_the_box_two_blocks_thick()
    {
        var cells = Shape.Line([[11, 0], [11, 20]], 1).Cells().ToHashSet();
        var box = Enumerable.Range(10, 2).SelectMany(x => Enumerable.Range(0, 20).Select(z => new Column(x, z))).ToHashSet();

        await Assert.That(cells.SetEquals(box)).IsTrue();
    }

    [Test]
    public async Task A_diagonal_line_is_as_wide_across_as_a_straight_one_and_cut_square_at_its_ends()
    {
        var cells = Shape.Line([[0, 0], [20, 20]], 1).Cells().ToList();

        foreach (var (x, z) in cells)
        {
            var across = Math.Abs(x + 0.5 - (z + 0.5)) / Math.Sqrt(2);
            await Assert.That(across).IsLessThanOrEqualTo(1);
            await Assert.That(x + z + 1).IsGreaterThanOrEqualTo(0).And.IsLessThanOrEqualTo(40);
        }
        await Assert.That(cells).Contains((10, 10));
        await Assert.That(cells).Contains((10, 9));
        await Assert.That(cells).Contains((9, 10));
    }

    [Test]
    public async Task A_bent_line_fills_the_outside_of_its_bend()
    {
        var cells = Shape.Line([[0, 0], [10, 0], [10, 10]], 1).Cells().ToList();
        var legs = Shape.Line([[0, 0], [10, 0]], 1).Cells().Concat(Shape.Line([[10, 0], [10, 10]], 1).Cells()).ToHashSet();

        await Assert.That(cells).Contains((10, -1)).Because("the outer corner of the bend");
        await Assert.That(cells.Count).IsEqualTo(cells.Distinct().Count());
        await Assert.That(legs.IsSubsetOf(cells)).IsTrue();
        await Assert.That(cells.Count - legs.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_one_block_line_through_column_centres_holds_both_end_columns_in_order()
    {
        var cells = Shape.Line([new Column(2, 5), new Column(7, 5)], 0.5).Cells().ToList();

        await Assert.That(cells).IsEquivalentTo(new List<Column> { (2, 5), (3, 5), (4, 5), (5, 5), (6, 5), (7, 5) },
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_line_that_ends_where_it_starts_has_no_ends()
    {
        double[][] ring = [[0, 0], [10, 0], [10, 10], [0, 10], [0, 0]];
        var cells = Shape.Line(ring, 1).Cells().ToHashSet();

        await Assert.That(cells).Contains((-1, -1)).Because("the corner where the ring closes is round, as every other corner is");
        await Assert.That(cells).Contains((10, -1));
    }

    [Test]
    public async Task A_line_of_no_length_covers_nothing()
    {
        await Assert.That(Shape.Line([[4, 4], [4, 4]], 1).Cells().Any()).IsFalse();
    }

    [Test]
    public async Task A_line_holds_a_point_exactly_where_its_cells_are()
    {
        var line = Shape.Line([[0, 0], [7, 3], [12, 9]], 1.5, widths: LineWidths.Of([(1.4, 0.6), (0.7, 1.3), (1, 1)]));
        var cells = line.Cells().ToHashSet();

        for (var x = -4; x < 16; x++)
            for (var z = -4; z < 14; z++)
                await Assert.That(line.Holds(x + 0.5, z + 0.5)).IsEqualTo(cells.Contains((x, z)));
    }

    [Test]
    public async Task A_solid_covers_the_columns_its_body_meets_and_its_outline_is_its_plan_box()
    {
        var body = new Solid(SolidForm.Sphere, 10, 10, 6, 6, 6);
        var sphere = Shape.Of(body);

        await Assert.That(sphere.Cells().ToHashSet().SetEquals(body.Columns().Select(run => new Column(run.X, run.Z)))).IsTrue();
        await Assert.That(sphere.Cells().Count()).IsEqualTo(body.Columns().Select(run => (run.X, run.Z)).Distinct().Count());
        await Assert.That(sphere.Outline.Count).IsEqualTo(4);
        await Assert.That(Shape.Of(new Solid(SolidForm.Box, 0, 0, 0, 4, 4)).Outline).IsEmpty();
    }

    [Test]
    public async Task A_point_covers_the_block_it_stands_in()
    {
        var point = Shape.Point(3.7, -1.2);

        await Assert.That(point.Cells()).IsEquivalentTo(new Column[] { (3, -2) });
        await Assert.That(point.Holds(3.1, -1.9)).IsTrue();
        await Assert.That(point.Outline).IsEmpty();
    }

    [Test]
    public async Task An_ellipse_keeps_its_axes_and_a_polygon_has_none()
    {
        var ellipse = Shape.Ellipse(3, 4, 5, 2, 30);

        await Assert.That(ellipse.Axes).IsEqualTo(new EllipseAxes(3, 4, 5, 2, 30));
        await Assert.That(Shape.Polygon([[0, 0], [4, 0], [4, 4]]).Axes).IsNull();
    }

    [Test]
    public async Task A_round_ended_line_reaches_its_half_width_past_each_end()
    {
        var square = Shape.Line([[0.5, 0.5], [10.5, 0.5]], 2).Cells().ToHashSet();
        var round = Shape.Line([[0.5, 0.5], [10.5, 0.5]], 2, ends: LineEnds.Round).Cells().ToHashSet();

        await Assert.That(square.Contains((-1, 0))).IsFalse();
        await Assert.That(round.IsSupersetOf(square)).IsTrue();
        await Assert.That(round.Contains((-2, 0))).IsTrue();
        await Assert.That(round.Contains((12, 0))).IsTrue();
        await Assert.That(round.Contains((-2, 1))).IsFalse();
        await Assert.That(round.Contains((13, 0))).IsFalse();
        await Assert.That(round.All(cell => Shape.Line([[0.5, 0.5], [10.5, 0.5]], 2, ends: LineEnds.Round).Holds(cell.X + 0.5, cell.Z + 0.5))).IsTrue();
    }

    [Test]
    public async Task A_round_ended_lines_outline_rounds_each_end()
    {
        var outline = Shape.Line([[0, 0], [20, 0]], 3, ends: LineEnds.Round).Outline;

        await Assert.That(outline.Min(point => point[0])).IsEqualTo(-3).Within(1e-9);
        await Assert.That(outline.Max(point => point[0])).IsEqualTo(23).Within(1e-9);
        await Assert.That(outline.All(point => double.Hypot(point[0] - Math.Clamp(point[0], 0, 20), point[1]) <= 3 + 1e-9)).IsTrue();
    }

    [Test]
    [Arguments(0.0, 0.0, 0.0)]
    [Arguments(5.0, 0.0, 1.0)]
    [Arguments(0.0, 2.0, 1.0)]
    [Arguments(10.0, 0.0, 2.0)]
    [Arguments(3.0, 1.6, 1.0)]
    public async Task An_ellipse_says_how_far_out_a_point_lies_in_its_own_radii(double x, double z, double expected)
    {
        await Assert.That(new EllipseAxes(3, 4, 5, 2, 0).Out(3 + x, 4 + z)).IsEqualTo(expected).Within(1e-12);
        await Assert.That(new EllipseAxes(3, 4, 5, 2, 90).Out(3 - z, 4 + x)).IsEqualTo(expected).Within(1e-12);
    }

    [Test]
    public async Task A_point_on_a_circles_rim_is_exactly_one_radius_out()
    {
        await Assert.That(new EllipseAxes(0, 0, 20.5, 20.5, 0).Out(4.5, 20)).IsEqualTo(1);
    }

    [Test]
    [Arguments(Turn.FlipX)]
    [Arguments(Turn.FlipZ)]
    [Arguments(Turn.Transpose)]
    [Arguments(Turn.Clockwise)]
    [Arguments(Turn.Anticlockwise)]
    [Arguments(Turn.HalfTurn)]
    [Arguments(Turn.AntiTranspose)]
    public async Task A_turned_ellipse_holds_the_turned_points_as_far_out(Turn turn)
    {
        var ellipse = new EllipseAxes(14, 6, 9, 3, 30);
        var turned = ellipse.Turned(turn, 10, 10);

        foreach (var (x, z) in new[] { (1.5, 2.5), (14.5, 6.5), (9.5, 8.5), (30.5, 12.5) })
        {
            var (turnedX, turnedZ) = turn.About(x, z, 10, 10);
            await Assert.That(turned.Out(turnedX, turnedZ)).IsEqualTo(ellipse.Out(x, z)).Within(1e-12);
        }
    }
}
