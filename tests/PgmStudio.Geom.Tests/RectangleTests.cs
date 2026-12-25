using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>
/// The two shapes every consumer shares, and the conventions that make them two types
/// rather than one.
///
/// <para>Neither is interesting arithmetic. What is worth pinning is the convention each carries, because
/// that is what a re-declaration loses: a copy written from the field names alone gets the numbers right and
/// the edges wrong, and an off-by-one on a footprint edge is a wool room an author can stand outside of.</para>
/// </summary>
public sealed class RectangleTests
{
    /// <summary>A footprint covers both its edges, where <see cref="ColumnRect.Contains"/> is half-open.</summary>
    [Test]
    public async Task A_footprint_covers_both_of_its_edges()
    {
        var footprint = new Rectangle(10, 20, 14, 26);

        await Assert.That(footprint.Contains(10, 20)).IsTrue();
        await Assert.That(footprint.Contains(14, 26)).IsTrue();
        await Assert.That(footprint.Contains(14.5, 26)).IsFalse();
        await Assert.That(footprint.Contains(9.5, 20)).IsFalse();

        await Assert.That(new ColumnRect(10, 20, 14, 26).Contains(14, 26)).IsFalse();
    }

    /// <summary>The half-block lattice is the point of the doubles: a marker is placed on a half-step, so a
    /// footprint that could only hold integers would round every one of them onto a block corner.</summary>
    [Test]
    public async Task A_footprint_holds_the_half_steps_a_marker_sits_on()
    {
        var room = new Rectangle(0.5, 0.5, 8.5, 8.5);

        await Assert.That(room.Contains(0.5, 8.5)).IsTrue();
        await Assert.That(room.Contains(0.4, 8.5)).IsFalse();
    }

    /// <summary>A volume's centre falls on a half-step whenever its span is odd, because both corners are
    /// occupied blocks: a 5-wide casing from x=0 covers 0..4 and is centred on 2.5, not on 2. Getting this
    /// wrong puts an objective's marker one half-block off its own casing.</summary>
    [Test]
    public async Task A_volumes_centre_counts_both_of_its_corner_blocks()
    {
        var casing = BlockCuboid.FromLast(0, 64, 0, 4, 68, 4);

        await Assert.That(casing.Width).IsEqualTo(5);
        await Assert.That(casing.CentreX).IsEqualTo(2.5);
        await Assert.That(casing.CentreZ).IsEqualTo(2.5);
    }

    [Test]
    public async Task A_rectangle_holds_one_whose_bounds_lie_within_its_own_edges_included()
    {
        var room = new Rectangle(-4.5, -4.5, 4.5, 4.5);
        await Assert.That(room.Contains(new Rectangle(-4.5, 0, 0, 4.5))).IsTrue();
        await Assert.That(room.Contains(new Rectangle(-4.5, 0, 0, 5))).IsFalse();
    }

    /// <summary>Two corners given in any order span the same bounds.</summary>
    [Test]
    public async Task Two_corners_span_the_same_bounds_in_either_order()
    {
        var expected = new Rectangle(-3, 2, 5, 9.5);

        await Assert.That(Rectangle.Spanning(5, 9.5, -3, 2)).IsEqualTo(expected);
        await Assert.That(Rectangle.Spanning(-3, 9.5, 5, 2)).IsEqualTo(expected);
    }

    /// <summary>The bounds round points reach the outermost point on each side, and round rectangles their
    /// outermost edges; neither answers for nothing.</summary>
    [Test]
    public async Task Bounds_round_points_and_rectangles_reach_the_outermost_and_refuse_nothing()
    {
        (double X, double Z)[] points = [(2, 7), (-1.5, 3), (4, -2)];
        await Assert.That(Rectangle.Around(points)).IsEqualTo(new Rectangle(-1.5, -2, 4, 7));
        await Assert.That(Rectangle.Around(new[] { new[] { 2.0, 7.0 }, new[] { -1.5, 3.0 } }.Select(point => (point[0], point[1]))))
            .IsEqualTo(new Rectangle(-1.5, 3, 2, 7));

        Rectangle[] rooms = [new(0, 0, 4, 4), new(6, -2, 9, 3)];
        await Assert.That(Rectangle.Around(rooms)).IsEqualTo(new Rectangle(0, -2, 9, 4));
        await Assert.That(rooms[0].Around(rooms[1])).IsEqualTo(new Rectangle(0, -2, 9, 4));

        await Assert.That(() => Rectangle.Around(Array.Empty<Rectangle>())).Throws<ArgumentException>();
        await Assert.That(() => Rectangle.Around(Array.Empty<(double, double)>())).Throws<ArgumentException>();
    }

    /// <summary>Growing adds the margin on every side, and shifting moves both corners alike.</summary>
    [Test]
    public async Task Growing_widens_every_side_and_shifting_keeps_the_size()
    {
        var rect = new Rectangle(1, 2, 5, 8);

        await Assert.That(rect.Grown(1.5)).IsEqualTo(new Rectangle(-0.5, 0.5, 6.5, 9.5));
        await Assert.That(rect.Shifted(-3, 4)).IsEqualTo(new Rectangle(-2, 6, 2, 12));
    }

    [Test]
    public async Task A_stretch_carries_the_corners_onto_the_corners_and_the_middle_onto_the_middle()
    {
        var from = new Rectangle(0, 10, 4, 20);
        var to = new Rectangle(-6, 0, 2, 5);

        await Assert.That(from.Onto(to, 0, 10)).IsEqualTo((-6.0, 0.0));
        await Assert.That(from.Onto(to, 4, 20)).IsEqualTo((2.0, 5.0));
        await Assert.That(from.Onto(to, 2, 15)).IsEqualTo(to.Centre);
    }

    [Test]
    [Arguments(1, 1, 3, 4, false)]
    [Arguments(1, 1, 1, 4, true)]
    [Arguments(1, 4, 3, 1, true)]
    public async Task Bounds_without_a_width_or_a_depth_hold_no_area(double minX, double minZ, double maxX, double maxZ, bool empty)
        => await Assert.That(new Rectangle(minX, minZ, maxX, maxZ).IsEmpty).IsEqualTo(empty);

    [Test]
    public async Task A_rectangle_of_columns_keeps_its_numbers()
    {
        Rectangle bounds = new ColumnRect(-2, 3, 5, 9);

        await Assert.That(bounds).IsEqualTo(new Rectangle(-2, 3, 5, 9));
        await Assert.That((bounds.Width, bounds.Depth)).IsEqualTo((7.0, 6.0));
    }

    [Test]
    public async Task Bounds_without_a_width_stretch_no_point()
        => await Assert.That(double.IsFinite(new Rectangle(1, 0, 1, 4).Onto(new Rectangle(0, 0, 2, 4), 1, 2).X)).IsFalse();

    [Test]
    [Arguments(1, 0, 2, 4)]
    [Arguments(0, -1, 4, 2)]
    [Arguments(0.6, 0.8, 4.4, 2.5)]
    public async Task Bounds_are_measured_from_their_centre_across_a_way_and_along_it(double x, double z, double across, double along)
    {
        var bounds = new Rectangle(10, -3, 18, 1);

        await Assert.That(bounds.HalfAcross(new Vec3(x, 0, z))).IsEqualTo(across).Within(1e-9);
        await Assert.That(bounds.HalfAlong(new Vec3(x, 0, z))).IsEqualTo(along).Within(1e-9);
    }
}
