using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>The natural cubic Bézier spline runs through its knots, one parameter unit per segment.</summary>
public sealed class BezierSplineTests
{
    [Test]
    public async Task The_curve_passes_through_every_knot_at_its_whole_parameter()
    {
        Vec3[] knots = [new(0, 0, 0), new(4, 2, 1), new(9, -1, 3), new(11, 5, 8)];
        var spline = new BezierSpline(knots);
        for (var i = 0; i < knots.Length; i++)
            await Assert.That((spline.Point(i) - knots[i]).Length).IsLessThan(1e-12);
    }

    [Test]
    public async Task Two_knots_make_a_straight_segment_walked_at_an_even_pace()
    {
        var spline = new BezierSpline([new Vec3(1, 2, 3), new Vec3(11, 2, 3)]);
        await Assert.That(spline.Length).IsEqualTo(10).Within(1e-9);
        await Assert.That(spline.Point(0.25).X).IsEqualTo(3.5).Within(1e-12);
    }

    [Test]
    public async Task The_curve_runs_on_smoothly_through_an_inner_knot()
    {
        var spline = new BezierSpline([new Vec3(0, 0, 0), new Vec3(3, 4, 0), new Vec3(8, 1, 0)]);
        const double step = 1e-5;
        var before = (spline.Point(1) - spline.Point(1 - step)) * (1 / step);
        var after = (spline.Point(1 + step) - spline.Point(1)) * (1 / step);
        await Assert.That((before - after).Length).IsLessThan(1e-3);
    }

    [Test]
    public async Task Samples_run_from_the_first_knot_to_the_last()
    {
        var spline = new BezierSpline([new Vec3(0, 0, 0), new Vec3(2, 1, 0), new Vec3(5, 0, 2)]);
        var samples = spline.Sample(7);
        await Assert.That(samples[0]).IsEqualTo(new Vec3(0, 0, 0));
        await Assert.That(samples[^1]).IsEqualTo(new Vec3(5, 0, 2));
    }
}
