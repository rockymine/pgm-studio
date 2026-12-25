using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>Which points an ellipse holds, a circle among them, and where a move comes from.</summary>
public sealed class EllipseTests
{
    [Test]
    public async Task A_circle_holds_the_points_within_its_radius_and_its_rim_only_when_told()
    {
        var circle = Ellipse.Circle(10, -4, 5);
        await Assert.That(circle.Holds(13, 0)).IsTrue();
        await Assert.That((circle with { Edge = false }).Holds(13, 0)).IsFalse();
        await Assert.That(circle.Holds(14, 0)).IsFalse();
    }

    [Test]
    public async Task A_circle_holds_exactly_what_the_squared_distance_says()
    {
        double[] radii = [.. Enumerable.Range(1, 40).Select(half => half / 2.0), 0.7, 7.3, 13.37];
        (double X, double Z)[] centres = [(0, 0), (0.25, -3.7), (-12.1, 0.3)];
        var apart = 0;
        foreach (var radius in radii)
        foreach (var (centreX, centreZ) in centres)
        foreach (var edge in new[] { true, false })
        {
            var circle = Ellipse.Circle(centreX, centreZ, radius, edge);
            for (var stepX = -44; stepX <= 44; stepX++)
            for (var stepZ = -44; stepZ <= 44; stepZ++)
            {
                double x = centreX + stepX / 2.0, z = centreZ + stepZ / 2.0;
                double across = x - centreX, up = z - centreZ, squared = up * up + across * across;
                var expected = edge ? squared <= radius * radius : squared < radius * radius;
                if (circle.Holds(x, z) != expected || Ellipse.Holds(radius, across, up, edge) != expected) apart++;
            }
        }
        await Assert.That(apart).IsEqualTo(0);
    }

    [Test]
    public async Task A_turned_ellipse_keeps_its_choice_about_the_rim()
    {
        var turned = new Ellipse(0, 0, 4, 2, 0, Edge: false).Turned(Turn.FlipX, 0, 0);
        await Assert.That(turned.Edge).IsFalse();
        await Assert.That(turned.Holds(4, 0)).IsFalse();
    }

    [Test]
    public async Task The_radius_of_an_area_is_the_one_of_the_circle_that_covers_it() =>
        await Assert.That(Ellipse.RadiusOf(9 * Math.PI)).IsEqualTo(3).Within(1e-12);
}
