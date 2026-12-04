using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests.Algorithms;

/// <summary>Cross-element morphology over a row-major mask, with the grid's outside counted as unset.</summary>
public sealed class MorphologyTests
{
    private static bool[] Mask(int width, int depth, Func<int, int, bool> set)
        => [.. Enumerable.Range(0, width * depth).Select(cell => set(cell % width, cell / width))];

    private static bool[] Scattered(int width, int depth, int seed, double share)
    {
        var random = new Random(seed);
        return Mask(width, depth, (_, _) => random.NextDouble() < share);
    }

    [Test]
    public async Task A_dilation_contains_its_mask_and_reaches_only_the_cross()
    {
        const int width = 19, depth = 13;
        var mask = Scattered(width, depth, 3, 0.15);
        var grown = Morphology.Dilate(mask, width, depth);
        for (var cell = 0; cell < mask.Length; cell++)
        {
            int x = cell % width, z = cell / width;
            var crossHit = mask[cell]
                || (x > 0 && mask[cell - 1]) || (x < width - 1 && mask[cell + 1])
                || (z > 0 && mask[cell - width]) || (z < depth - 1 && mask[cell + width]);
            await Assert.That(grown[cell]).IsEqualTo(crossHit);
        }
    }

    [Test]
    public async Task Three_iterations_grow_a_cell_into_the_diamond_of_radius_three()
    {
        const int width = 11, depth = 11;
        var grown = Morphology.Dilate(Mask(width, depth, (x, z) => x == 5 && z == 5), width, depth, 3);
        var diamond = Mask(width, depth, (x, z) => Math.Abs(x - 5) + Math.Abs(z - 5) <= 3);
        await Assert.That(grown.SequenceEqual(diamond)).IsTrue();
    }

    [Test]
    public async Task Open_then_close_is_idempotent_on_a_rectangle()
    {
        const int width = 14, depth = 10;
        var rectangle = Mask(width, depth, (x, z) => x is >= 3 and <= 10 && z is >= 2 and <= 6);
        var once = Morphology.Close(Morphology.Open(rectangle, width, depth), width, depth);
        var twice = Morphology.Close(Morphology.Open(once, width, depth), width, depth);
        await Assert.That(twice.SequenceEqual(once)).IsTrue();
        await Assert.That(Morphology.Close(rectangle, width, depth).SequenceEqual(rectangle)).IsTrue();
        await Assert.That(once.Count(cell => cell)).IsEqualTo(rectangle.Count(cell => cell) - 4);
    }

    [Test]
    public async Task Opening_removes_a_one_cell_strand_and_closing_bridges_a_one_cell_gap()
    {
        const int width = 12, depth = 7;
        var withStrand = Mask(width, depth, (x, z) => (x is >= 1 and <= 4 && z is >= 1 and <= 5) || (z == 3 && x is >= 5 and <= 9));
        var opened = Morphology.Open(withStrand, width, depth);
        await Assert.That(opened[3 * width + 7]).IsFalse();
        await Assert.That(opened[3 * width + 2]).IsTrue();

        var gapped = Mask(width, depth, (x, z) => z is >= 2 and <= 4 && x is >= 1 and <= 10 && x != 5);
        await Assert.That(Morphology.Close(gapped, width, depth)[3 * width + 5]).IsTrue();
    }

    [Test]
    public async Task Fill_holes_fills_an_enclosed_cell_and_not_an_open_bay()
    {
        const int width = 9, depth = 7;
        var ring = Mask(width, depth, (x, z) => x is >= 1 and <= 3 && z is >= 1 and <= 3 && !(x == 2 && z == 2));
        var bay = Mask(width, depth, (x, z) => x is >= 5 and <= 7 && z is >= 1 and <= 3 && !(x == 6 && z is 2 or 3));
        var both = ring.Zip(bay, (a, b) => a || b).ToArray();
        var filled = Morphology.FillHoles(both, width, depth);
        await Assert.That(filled[2 * width + 2]).IsTrue();
        await Assert.That(filled[2 * width + 6]).IsFalse();
        await Assert.That(filled.Count(cell => cell)).IsEqualTo(both.Count(cell => cell) + 1);
    }

    [Test]
    public async Task A_hole_joined_to_the_outside_only_by_a_diagonal_is_filled()
    {
        const int width = 5, depth = 5;
        var mask = Mask(width, depth, (x, z) => x <= 2 && z <= 2 && !(x == 1 && z == 1));
        mask[2 * width + 2] = false;
        var filled = Morphology.FillHoles(mask, width, depth);
        await Assert.That(filled[1 * width + 1]).IsTrue();
    }

    [Test]
    public async Task Closing_a_mask_that_fills_the_grid_erodes_its_edge()
    {
        // scipy.ndimage.binary_closing(np.ones((4, 3), bool)) leaves only the two inner cells.
        const int width = 4, depth = 3;
        var closed = Morphology.Close(Mask(width, depth, (_, _) => true), width, depth);
        var expected = Mask(width, depth, (x, z) => z == 1 && x is 1 or 2);
        await Assert.That(closed.SequenceEqual(expected)).IsTrue();
    }
}
