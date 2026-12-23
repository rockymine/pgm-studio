using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests;

/// <summary>A shape whose points state heights answers one at any place: a line along it, an area between its corners,
/// a loft and a mesh on their surface.</summary>
public sealed class ShapeHeightTests
{
    private static readonly double[][] Bent = [[2.3, 1.6, 4], [14.7, 3.2, 9], [21.4, 15.8, 6]];

    private static Shape Climb => Shape.Line([[0, 0, 4], [100, 0, 20]], 2);

    [Test]
    [Arguments(0, 4)]
    [Arguments(25, 8)]
    [Arguments(50, 12)]
    [Arguments(100, 20)]
    [Arguments(-30, 4)]
    [Arguments(400, 20)]
    public async Task A_line_runs_straight_between_its_stated_heights_and_level_past_its_ends(double arc, double height)
        => await Assert.That(Climb.HeightAlong(arc)).IsEqualTo(height);

    [Test]
    public async Task A_point_that_states_no_height_lies_on_the_run_between_the_others()
    {
        var line = Shape.Line([[0, 0, 4], [30, 0], [100, 0, 24]], 2);

        await Assert.That(line.HeightAlong(30)!.Value).IsEqualTo(10).Within(1e-9);
        await Assert.That(Shape.Line([[0, 0], [30, 0]], 2).HeightAlong(10)).IsNull();
    }

    [Test]
    public async Task A_place_beside_a_line_reads_its_nearest_point()
    {
        await Assert.That(Climb.HeightAt(50, 2)).IsEqualTo(12);
        await Assert.That(Climb.HeightAt(-5, 1)).IsEqualTo(4);
    }

    [Test]
    public async Task A_smoothed_line_keeps_each_stated_height_where_its_point_was_drawn()
    {
        var curve = Shape.Line(Centerline.Of(Bent), 2);

        foreach (var point in Bent) await Assert.That(curve.HeightAt(point[0], point[1])!.Value).IsEqualTo(point[2]).Within(1e-9);
        await Assert.That(curve.HeightAt(8.5, 1.8)!.Value).IsBetween(4, 9);
    }

    [Test]
    public async Task Grading_a_line_states_heights_at_distances_and_leaves_its_course()
    {
        var line = Shape.Line([[0, 0, 50], [10, 0, 50], [10, 10, 50]], 2);
        var graded = line.Graded([(0, 1), (5, 6), (20, 3)]);

        await Assert.That(graded.Points.Select(point => (point[0], point[1]))).IsEquivalentTo(new[] { (0.0, 0.0), (5.0, 0.0), (10.0, 0.0), (10.0, 10.0) });
        await Assert.That(graded.Arcs[^1]).IsEqualTo(line.Arcs[^1]);
        await Assert.That(graded.HeightAlong(5)).IsEqualTo(6);
        // The corner at 10 states nothing any more, and lies a third of the way from 6 down to 3.
        await Assert.That(graded.HeightAlong(10)!.Value).IsEqualTo(5).Within(1e-9);
    }

    [Test]
    public async Task An_area_reads_the_heights_of_its_corners_and_needs_one_at_each()
    {
        double[][] corners = [[0, 0, 0], [10, 0, 0], [10, 10, 10], [0, 10, 10]];

        await Assert.That(Shape.Polygon(corners).HeightAt(3, 5)!.Value).IsEqualTo(5).Within(1e-9);
        await Assert.That(Shape.Polygon([.. corners[..3], [0, 10]]).HeightAt(3, 5)).IsNull();
    }

    private static readonly double[][] Across = [[1.3, 14.6, 8], [13.2, 15.7, 3], [22.6, 27.3, 11]];

    private static Shape Lofted(IEnumerable<double[]> first, IEnumerable<double[]> last)
        => Shape.Loft([Shape.Line([.. first], 0), Shape.Line([.. last], 0)], samplesPerBlock: 4);

    [Test]
    public async Task A_loft_tops_at_the_course_of_every_stated_point_or_as_it_climbs_one_over()
    {
        var loft = Lofted(Bent, Across);

        foreach (var point in Bent.Concat(Across)) await Assert.That(loft.HeightAt(point[0], point[1])!.Value).IsBetween(point[2], point[2] + 1);
        await Assert.That(loft.Cells().Count()).IsEqualTo(loft.Tops.Count);
        await Assert.That(loft.Holds(-20, 5)).IsFalse();
        await Assert.That(loft.HeightAt(-20, 5)).IsNull();
    }

    private static readonly double[][] Scattered = [[2.3, 1.6, 4], [14.7, 3.2, 9], [21.4, 15.8, 6], [6.1, 18.9, 12], [11.6, 9.4, 2]];

    [Test]
    public async Task A_mesh_runs_through_every_stated_point_and_its_grid_reads_the_same_surface()
    {
        var mesh = Shape.Mesh(Scattered);
        var grid = ColumnRect.FromLast(-2, -3, 24, 22);
        var heights = mesh.Heights(grid);

        foreach (var point in Scattered) await Assert.That(mesh.HeightAt(point[0], point[1])!.Value).IsEqualTo(point[2]).Within(1e-9);
        for (var at = 0; at < heights.Length; at++)
        {
            var centre = new Column(grid.MinX + at % grid.Width, grid.MinZ + at / grid.Width).Centre;
            await Assert.That(heights[at]).IsEqualTo(mesh.HeightAt(centre[0], centre[1])!.Value).Within(1e-9);
        }
        await Assert.That(mesh.Cells().All(cell => mesh.Holds(cell.X + 0.5, cell.Z + 0.5))).IsTrue();
        await Assert.That(mesh.Cells()).Contains((11, 9));
        await Assert.That(mesh.Cells().Contains((23, 1))).IsFalse();
    }

    private static double[] Turned(Frame frame, double[] point)
    {
        var (x, z) = frame.ToMap(point[0], point[1]);
        return [x, z, point[2]];
    }

    [Test]
    [MatrixDataSource]
    public async Task A_shape_of_turned_points_is_the_turned_shape(
        [Matrix(Turn.None, Turn.FlipX, Turn.FlipZ, Turn.Transpose, Turn.Clockwise, Turn.Anticlockwise, Turn.HalfTurn, Turn.AntiTranspose)] Turn turn)
    {
        var frame = new Frame(new Column(-7, 12), turn);
        double[][] Turn(double[][] points) => [.. points.Select(point => Turned(frame, point))];

        foreach (var (drawn, image) in new[]
                 {
                     (Shape.Line(Bent, 2.2), Shape.Line(Turn(Bent), 2.2)),
                     (Lofted(Bent, Across), Lofted(Turn(Bent), Turn(Across))),
                     (Shape.Mesh(Scattered), Shape.Mesh(Turn(Scattered))),
                 })
        {
            await Assert.That(image.Cells().ToHashSet().SetEquals(drawn.Cells().Select(cell => frame.ToMap(new Column(cell.X, cell.Z))).Select(cell => new Column(cell.X, cell.Z)))).IsTrue();
            foreach (var (x, z) in drawn.Cells())
            {
                var (imageX, imageZ) = frame.ToMap(x + 0.5, z + 0.5);
                await Assert.That(image.HeightAt(imageX, imageZ)!.Value).IsEqualTo(drawn.HeightAt(x + 0.5, z + 0.5)!.Value).Within(1e-9);
            }
        }
    }

    [Test]
    public async Task Only_a_line_of_one_width_is_graded()
    {
        var line = Shape.Line([[0, 0], [20, 0]], 4, widths: LineWidths.Tapered);

        await Assert.That(() => line.Graded([(0, 1), (20, 3)])).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_place_beside_a_line_stands_square_to_it()
    {
        var line = Shape.Line([[0, 0], [10, 0], [10, 10]], 2);

        await Assert.That(line.PointBeside(5, 3, 0.5)).IsEqualTo((5.0, 3.0));
        await Assert.That(line.PointBeside(15, 3, 0.5)).IsEqualTo((7.0, 5.0));
        await Assert.That(line.PointBeside(15, -3, 0.5)).IsEqualTo((13.0, 5.0));
    }

    [Test]
    public async Task A_place_along_a_line_knows_the_way_its_leg_runs()
    {
        var line = Shape.Line([[0, 0], [10, 0], [10, 10]], 2);

        await Assert.That(line.PlaceAlong(4)).IsEqualTo(new LinePlace(4, 0, 1, 0));
        await Assert.That(line.PlaceAlong(10)).IsEqualTo(new LinePlace(10, 0, 1, 0));
        await Assert.That(line.PlaceAlong(13)).IsEqualTo(new LinePlace(10, 3, 0, 1));
        await Assert.That(line.PlaceAlong(99)).IsEqualTo(new LinePlace(10, 10, 0, 1));
    }

    [Test]
    public async Task A_place_along_a_line_passes_over_a_leg_of_no_length()
    {
        var line = Shape.Line([[2, 2], [2, 2], [2, 8], [2, 8], [6, 8], [6, 8]], 2);

        await Assert.That(line.PlaceAlong(0)).IsEqualTo(new LinePlace(2, 2, 0, 1));
        await Assert.That(line.PlaceAlong(6)).IsEqualTo(new LinePlace(2, 8, 0, 1));
        await Assert.That(line.PlaceAlong(7)).IsEqualTo(new LinePlace(3, 8, 1, 0));
        await Assert.That(line.PlaceAlong(10)).IsEqualTo(new LinePlace(6, 8, 1, 0));
    }

    [Test]
    public async Task A_place_moves_ahead_and_aside_and_keeps_its_way()
    {
        var place = Shape.Line([[0.5, 0.5], [6.5, 8.5]], 0).PlaceAlong(5);
        var beside = place.Beside(5);

        await Assert.That(beside.X).IsEqualTo(-0.5).Within(1e-9);
        await Assert.That(beside.Z).IsEqualTo(7.5).Within(1e-9);
        await Assert.That(beside.Column).IsEqualTo(new Column(-1, 7));
        await Assert.That(Polyline.Nearest([[0.5, 0.5], [6.5, 8.5]], beside.X, beside.Z).Side).IsEqualTo(1);
        await Assert.That(place.AheadTo(beside.Point)).IsEqualTo(0.0).Within(1e-9);
        await Assert.That(place.AheadTo(beside.Ahead(-3).Point)).IsEqualTo(-3.0).Within(1e-9);
    }
}
