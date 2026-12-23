using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>The distance field is exact: every cell reads the straight-line distance to the nearest source,
/// not a chamfer's approximation of it.</summary>
public sealed class DistanceTransformTests
{
    [Test]
    public async Task Every_cell_reads_the_exact_distance_to_its_nearest_source()
    {
        const int width = 23, depth = 17;
        var random = new Random(7);
        var source = new bool[width * depth];
        for (var cell = 0; cell < source.Length; cell++) source[cell] = random.NextDouble() < 0.04;
        source[5 * width + 9] = true;

        var field = DistanceTransform.ToNearest(source, width, depth);
        for (var cell = 0; cell < source.Length; cell++)
        {
            var best = double.PositiveInfinity;
            for (var other = 0; other < source.Length; other++)
                if (source[other])
                    best = Math.Min(best, Math.Sqrt(Math.Pow(cell % width - other % width, 2) + Math.Pow(cell / width - other / width, 2)));
            await Assert.That(field[cell]).IsEqualTo(best).Within(1e-9);
        }
    }

    [Test]
    public async Task A_grid_with_no_source_is_infinitely_far_from_one()
    {
        var field = DistanceTransform.ToNearest(new bool[12], 4, 3);
        await Assert.That(field.All(double.IsPositiveInfinity)).IsTrue();
    }

    [Test]
    public async Task The_nearest_source_is_a_source_at_the_transforms_distance()
    {
        const int width = 21, depth = 15;
        var random = new Random(12);
        var source = new bool[width * depth];
        for (var cell = 0; cell < source.Length; cell++) source[cell] = random.NextDouble() < 0.05;
        source[3] = true;

        var distance = DistanceTransform.ToNearest(source, width, depth);
        var nearest = DistanceTransform.Nearest(source, width, depth);
        for (var cell = 0; cell < source.Length; cell++)
        {
            await Assert.That(source[nearest[cell]]).IsTrue();
            var reach = Math.Sqrt(Math.Pow(cell % width - nearest[cell] % width, 2) + Math.Pow(cell / width - nearest[cell] / width, 2));
            await Assert.That(reach).IsEqualTo(distance[cell]).Within(1e-9);
        }
    }

    [Test]
    public async Task Equally_near_sources_resolve_as_scipy_resolves_them()
    {
        // Sources at the corners of a 5 x 5 grid. scipy's distance_transform_edt with return_indices answers
        // (0, 0) for (2, 2) and (2, 1), (0, 4) for (2, 3) and (4, 0) for (3, 2).
        const int width = 5, depth = 5;
        var source = new bool[width * depth];
        foreach (var cell in new[] { 0, 4, 20, 24 }) source[cell] = true;
        var nearest = DistanceTransform.Nearest(source, width, depth);
        await Assert.That(nearest[2 * width + 2]).IsEqualTo(0);
        await Assert.That(nearest[1 * width + 2]).IsEqualTo(0);
        await Assert.That(nearest[3 * width + 2]).IsEqualTo(20);
        await Assert.That(nearest[2 * width + 3]).IsEqualTo(4);
        await Assert.That(DistanceTransform.Nearest(new bool[6], 3, 2).All(cell => cell == -1)).IsTrue();
    }

    [Test]
    public async Task A_rectangle_of_columns_reads_the_distance_to_the_nearest_column_held()
    {
        var grid = new ColumnRect(-4, 10, 5, 16);
        Column[] held = [(-3, 11), (4, 15)];

        var field = DistanceTransform.ToNearest(grid, held.Contains);

        foreach (var cell in grid.Cells())
            await Assert.That(field[grid.IndexOf(cell)]).IsEqualTo(held.Min(one => one.DistanceTo(cell))).Within(1e-9);
    }
}
