using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests;

/// <summary>
/// How a mask outline measures a point: 0 at its middle, 1 on its rim, over 1 outside, and the same distances
/// from an image of the outline as from the outline itself.
/// </summary>
public sealed class MaskAreaTests
{
    private static readonly double[][] Square = [[0, 0], [20, 0], [20, 20], [0, 20]];

    [Test]
    public async Task An_ellipse_measures_in_its_own_radii()
    {
        var ellipse = MaskArea.Of(Shape.Ellipse(50, 50, 10, 4));

        await Assert.That(ellipse.E(50, 50)).IsEqualTo(0).Within(1e-12);
        await Assert.That(ellipse.E(60, 50)).IsEqualTo(1).Within(1e-12);
        await Assert.That(ellipse.E(50, 54)).IsEqualTo(1).Within(1e-12);
        await Assert.That(ellipse.E(70, 50)).IsEqualTo(2).Within(1e-12);
        await Assert.That(ellipse.Scale).IsEqualTo(10);
    }

    [Test]
    public async Task A_turned_ellipse_swaps_its_radii_at_a_quarter_turn()
    {
        var turned = MaskArea.Of(Shape.Ellipse(0, 0, 10, 4, turnDegrees: 90));

        await Assert.That(turned.E(0, 10)).IsEqualTo(1).Within(1e-9);
        await Assert.That(turned.E(4, 0)).IsEqualTo(1).Within(1e-9);
    }

    [Test]
    public async Task A_polygon_is_zero_at_its_deepest_point_and_one_on_its_outline()
    {
        var square = MaskArea.Of(Shape.Polygon(Square));

        await Assert.That(square.E(10, 10)).IsEqualTo(0).Within(1e-9);
        await Assert.That(square.E(0, 10)).IsEqualTo(1).Within(1e-9);
        await Assert.That(square.E(5, 10)).IsEqualTo(1 - 5 / 9.5).Within(1e-9);
        await Assert.That(square.E(-9.5, 10)).IsEqualTo(2).Within(1e-9);
        await Assert.That(square.Scale).IsEqualTo(9.5).Within(1e-9);   // the deepest cell centre is 9.5 from the outline
    }

    [Test]
    public async Task A_polygon_never_measures_under_zero_inside()
    {
        var square = MaskArea.Of(Shape.Polygon(Square));
        var lowest = double.PositiveInfinity;
        for (var x = 0; x < 20; x++)
            for (var z = 0; z < 20; z++)
                lowest = Math.Min(lowest, square.E(x + 0.5, z + 0.5));

        await Assert.That(lowest).IsGreaterThanOrEqualTo(0);
    }

    [Test]
    public async Task A_board_is_zero_everywhere()
    {
        await Assert.That(MaskArea.Board.E(-900, 1234)).IsEqualTo(0);
    }

    [Test]
    [Arguments(Turn.HalfTurn)]
    [Arguments(Turn.FlipX)]
    [Arguments(Turn.FlipZ)]
    [Arguments(Turn.Transpose)]
    [Arguments(Turn.Clockwise)]
    public async Task An_image_measures_a_point_as_the_original_measures_the_point_it_came_from(Turn axis)
    {
        var ellipse = MaskArea.Of(Shape.Ellipse(14, 6, 9, 3, turnDegrees: 30));
        var polygon = MaskArea.Of(Shape.Polygon([[2, 3], [18, 5], [12, 17], [4, 11]]));

        foreach (var area in new[] { ellipse, polygon })
        {
            var image = area.Image(axis, 10, 10);
            foreach (var (x, z) in new[] { (1.5, 2.5), (14.5, 6.5), (9.5, 8.5), (30.5, 12.5) })
            {
                var (imageX, imageZ) = axis.About(x, z, 10, 10);
                await Assert.That(image.E(imageX, imageZ)).IsEqualTo(area.E(x, z)).Within(1e-9);
            }
        }
    }

    [Test]
    public async Task The_image_of_a_turned_circle_holds_the_images_of_its_columns()
    {
        foreach (var degrees in Enumerable.Range(1, 89))
        {
            var circle = MaskArea.Of(Shape.Ellipse(28.5, -28.5, 5, 5, turnDegrees: degrees));
            foreach (var turn in new[] { Turn.HalfTurn, Turn.Clockwise, Turn.FlipX, Turn.Transpose })
            {
                var images = circle.Cells().Select(cell => turn.CellAbout(cell.Column.X, cell.Column.Z, 0, 0)).ToHashSet();
                await Assert.That(images.SetEquals(circle.Image(turn, 0, 0).Cells().Select(cell => cell.Column))).IsTrue();
            }
        }
    }

    [Test]
    public async Task Fanning_adds_each_image_once()
    {
        var fanned = MaskArea.Fanned([MaskArea.Of(Shape.Ellipse(4, 6, 3, 3))], new Fold(FoldMode.Rot180, 10, 10));

        await Assert.That(fanned.Count).IsEqualTo(2);
        await Assert.That(fanned[1].E(16, 14)).IsEqualTo(0).Within(1e-12);
    }

    [Test]
    public async Task An_area_standing_on_the_symmetry_is_not_doubled()
    {
        var circle = MaskArea.Of(Shape.Ellipse(10, 10, 5, 5));
        var square = MaskArea.Of(Shape.Polygon([[5, 5], [15, 5], [15, 15], [5, 15]]));
        var tilted = MaskArea.Of(Shape.Ellipse(10, 10, 8, 3, turnDegrees: 25));

        await Assert.That(MaskArea.Fanned([circle], new Fold(FoldMode.Rot180, 10, 10)).Count).IsEqualTo(1);
        await Assert.That(MaskArea.Fanned([square], new Fold(FoldMode.Rot180, 10, 10)).Count).IsEqualTo(1);
        await Assert.That(MaskArea.Fanned([tilted], new Fold(FoldMode.Rot180, 10, 10)).Count).IsEqualTo(1);
        await Assert.That(MaskArea.Fanned([circle], new Fold(FoldMode.Rot90, 10, 10)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_area_names_the_images_it_stands_on()
    {
        var beside = MaskArea.Of(Shape.Ellipse(4, 6, 3, 3));
        var round = MaskArea.Of(Shape.Ellipse(10, 10, 5, 5));
        var across = MaskArea.Of(Shape.Ellipse(10, 10, 8, 3));

        await Assert.That(beside.OwnImages(new Fold(FoldMode.Rot90, 10, 10))).IsEquivalentTo(new[] { 0, 1, 2, 3 });
        await Assert.That(across.OwnImages(new Fold(FoldMode.Rot90, 10, 10))).IsEquivalentTo(new[] { 0, 1 });
        await Assert.That(across.OwnImages(new Fold(FoldMode.Rot180, 10, 10))).IsEquivalentTo(new[] { 0 });
        await Assert.That(round.OwnImages(new Fold(FoldMode.Rot90, 10, 10))).IsEquivalentTo(new[] { 0 });
        await Assert.That(beside.OwnImages(Fold.None)).IsEquivalentTo(new[] { 0 });
        await Assert.That(MaskArea.Board.OwnImages(new Fold(FoldMode.Rot90, 10, 10))).IsEquivalentTo(new[] { 0 });
    }

    [Test]
    public async Task An_image_the_author_also_drew_is_not_doubled()
    {
        var drawn = new[] { MaskArea.Of(Shape.Ellipse(4, 6, 3, 3)), MaskArea.Of(Shape.Ellipse(16, 14, 3, 3)) };

        await Assert.That(MaskArea.Fanned(drawn, new Fold(FoldMode.Rot180, 10, 10)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_board_has_no_image()
    {
        await Assert.That(MaskArea.Fanned([MaskArea.Board], new Fold(FoldMode.Rot180, 10, 10)).Count).IsEqualTo(1);
    }

    private static readonly double[][] Track = [[0, 0], [10, 0], [10, 10]];

    [Test]
    public async Task A_line_is_zero_on_the_path_and_one_at_half_its_width()
    {
        var line = MaskArea.Of(Shape.Line(Track, 3));

        await Assert.That(line.E(5, 0)).IsEqualTo(0).Within(1e-12);
        await Assert.That(line.E(5, 3)).IsEqualTo(1).Within(1e-12);
        await Assert.That(line.E(5, -3)).IsEqualTo(1).Within(1e-12);
        await Assert.That(line.E(5, -6)).IsEqualTo(2).Within(1e-12);
        await Assert.That(line.E(13, 5)).IsEqualTo(1).Within(1e-12);
        await Assert.That(line.Scale).IsEqualTo(3);
        await Assert.That(line.Length).IsEqualTo(20).Within(1e-12);
    }

    [Test]
    public async Task A_line_says_how_far_along_it_a_point_stands_and_which_hand_it_lies_on()
    {
        var line = MaskArea.Of(Shape.Line(Track, 3));

        var south = line.Fix(4, 2);
        var north = line.Fix(4, -2);
        await Assert.That(south.Arc).IsEqualTo(4).Within(1e-12);
        await Assert.That(south.Distance).IsEqualTo(2).Within(1e-12);
        await Assert.That(south.Side).IsEqualTo(1).Because("walking east, south is the right hand");
        await Assert.That(north.Side).IsEqualTo(-1);
        await Assert.That(line.Fix(11, 7).Arc).IsEqualTo(17).Within(1e-12);
    }

    [Test]
    public async Task A_line_needs_two_points_and_a_width()
    {
        await Assert.That(() => MaskArea.Of(Shape.Line([[0, 0]], 2))).Throws<ArgumentException>();
        await Assert.That(() => MaskArea.Of(Shape.Line(Track, 0))).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task A_lines_middle_is_halfway_along_its_length()
    {
        var (x, z) = MaskArea.Of(Shape.Line(Track, 3)).Centre;

        await Assert.That(x).IsEqualTo(10).Within(1e-12);
        await Assert.That(z).IsEqualTo(0).Within(1e-12);
    }

    [Test]
    [Arguments(Turn.HalfTurn)]
    [Arguments(Turn.FlipX)]
    [Arguments(Turn.FlipZ)]
    [Arguments(Turn.Clockwise)]
    public async Task A_lines_image_measures_a_point_as_the_line_measures_the_point_it_came_from(Turn axis)
    {
        var line = MaskArea.Of(Shape.Line(Track, 3));
        var image = line.Image(axis, 5, 5);
        foreach (var (x, z) in new[] { (4.5, 2.5), (3.5, -1.5), (12.5, 6.5) })
        {
            var (imageX, imageZ) = axis.About(x, z, 5, 5);
            await Assert.That(image.E(imageX, imageZ)).IsEqualTo(line.E(x, z)).Within(1e-9);
            await Assert.That(image.Fix(imageX, imageZ).Arc).IsEqualTo(line.Fix(x, z).Arc).Within(1e-9);
        }
    }

    [Test]
    public async Task A_reflected_line_keeps_the_hand_it_raised_on_the_image_of_that_side()
    {
        var line = MaskArea.Of(Shape.Line([[0, 0], [10, 0]], 3));
        var mirrored = line.Image(Turn.FlipZ, 0, 5);
        var turned = line.Image(Turn.HalfTurn, 5, 0);

        // (5, 2) is on the right of the original; its reflection across z = 5 is (5, 8) and its half turn about (5, 0) is (5, -2).
        await Assert.That(line.Fix(5, 2).Side).IsEqualTo(1);
        await Assert.That(mirrored.Fix(5, 8).Side).IsEqualTo(1);
        await Assert.That(turned.Fix(5, -2).Side).IsEqualTo(1);
    }

    [Test]
    public async Task A_line_is_doubled_by_an_image_that_raises_the_other_hand_and_not_by_one_that_raises_the_same()
    {
        var through = MaskArea.Of(Shape.Line([[0, 10], [20, 10]], 2));

        await Assert.That(MaskArea.Fanned([through], new Fold(FoldMode.MirrorX, 10, 10)).Count).IsEqualTo(1)
            .Because("the reflection across x = 10 swaps the line's ends and keeps its south hand south");
        await Assert.That(MaskArea.Fanned([through], new Fold(FoldMode.MirrorZ, 10, 10)).Count).IsEqualTo(2)
            .Because("the reflection across z = 10 lies on the strip but puts its right hand on the north");
        await Assert.That(MaskArea.Fanned([through], new Fold(FoldMode.Rot180, 10, 10)).Count).IsEqualTo(2)
            .Because("the half turn lies on the strip and puts its right hand on the north");
    }

    [Test]
    public async Task A_smoothed_line_passes_through_its_points_and_keeps_its_width()
    {
        var line = MaskArea.Of(Shape.Line([[0, 0], [10, 0], [10, 10], [20, 10]], 2));
        var smooth = line.Smoothed(0.5);

        await Assert.That(smooth.Scale).IsEqualTo(2);
        await Assert.That(smooth.Line!.Points.Count).IsGreaterThan(line.Line!.Points.Count);
        foreach (var point in line.Line!.Points)
            await Assert.That(smooth.E(point[0], point[1])).IsEqualTo(0).Within(1e-9);
        await Assert.That(smooth.E(10, 0)).IsEqualTo(0).Within(1e-9);
    }

    [Test]
    public async Task A_smoothed_line_never_turns_back_at_a_short_leg()
    {
        var smooth = MaskArea.Of(Shape.Line([[0, 0], [40, 0], [41, 3], [80, 3]], 2)).Smoothed(0.5).Line!.Points;

        await Assert.That(smooth.Zip(smooth.Skip(1)).All(pair => pair.Second[0] > pair.First[0])).IsTrue();
    }

    public static IEnumerable<(string Shape, FoldMode Mode, double Centre)> Copies() =>
        from shape in new[] { "line", "corner", "polygon", "ellipse" }
        from mode in new[] { FoldMode.MirrorX, FoldMode.MirrorZ, FoldMode.Rot180, FoldMode.Rot90, FoldMode.MirrorD1, FoldMode.MirrorD2 }
        from centre in new[] { 0, 0.5, 3 }
        select (shape, mode, centre);

    [Test, MethodDataSource(nameof(Copies))]
    public async Task An_image_answers_a_column_as_the_drawn_outline_answers_its_copy(string shape, FoldMode mode, double centre)
    {
        var fold = new Fold(mode, centre, centre);
        var area = MaskArea.Of(shape switch
        {
            "line" => Shape.Line([[6.5, 8.5], [14.5, 12.5], [21.3, 30.7]], 5),
            "corner" => Shape.Line([[6.5, 20.5], [14.5, 20.5], [14.5, 9.5]], 5),
            "polygon" => Shape.Polygon([[6.5, 8.5], [18.5, 8.5], [22.5, 20.5], [8.5, 17.5]]),
            _ => Shape.Ellipse(14, 12.5, 6.5, 4, 30),
        });
        var smooth = area.Smoothed(0.5);
        var images = MaskArea.Fanned([area], fold);
        var apart = new List<Column>();
        for (var k = 1; k < fold.Order; k++)
        {
            var turn = fold.ImageTurn(k);
            foreach (var (one, copy) in new[] { (area, area.Image(turn, centre, centre)), (smooth, area.Image(turn, centre, centre).Smoothed(0.5)) })
                foreach (var cell in new ColumnRect(0, 0, 30, 34).Cells())
                {
                    var (x, z) = turn.About(cell.Centre[0], cell.Centre[1], centre, centre);
                    var same = copy.E(x, z) == one.E(cell.Centre[0], cell.Centre[1]) && copy.Holds(x, z, edge: false) == one.Holds(cell.Centre[0], cell.Centre[1], edge: false)
                        && (one.Line is null || copy.Fix(x, z) == one.Fix(cell.Centre[0], cell.Centre[1]));
                    if (!same) apart.Add(cell);
                }
        }

        await Assert.That(apart).IsEmpty();
        await Assert.That(images.Count).IsEqualTo(fold.Order);
    }
}
