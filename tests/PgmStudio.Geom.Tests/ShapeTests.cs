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
            Enumerable.Range(2, 4).SelectMany(x => new[] { 3, 4 }.Select(z => (x, z))))).IsTrue();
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
    public async Task A_solid_covers_the_columns_its_body_meets_and_its_outline_is_its_plan_box()
    {
        var body = new Solid(SolidForm.Sphere, 10, 10, 6, 6, 6);
        var sphere = Shape.Of(body);

        await Assert.That(sphere.Cells().ToHashSet().SetEquals(body.Columns().Select(run => (run.X, run.Z)))).IsTrue();
        await Assert.That(sphere.Cells().Count()).IsEqualTo(body.Columns().Select(run => (run.X, run.Z)).Distinct().Count());
        await Assert.That(sphere.Outline.Count).IsEqualTo(4);
        await Assert.That(Shape.Of(new Solid(SolidForm.Box, 0, 0, 0, 4, 4)).Outline).IsEmpty();
    }

    [Test]
    public async Task A_point_covers_the_block_it_stands_in()
    {
        var point = Shape.Point(3.7, -1.2);

        await Assert.That(point.Cells()).IsEquivalentTo([(3, -2)]);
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
}
