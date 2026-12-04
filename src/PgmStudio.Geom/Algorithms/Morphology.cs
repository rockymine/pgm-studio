namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Binary morphology over a dense cell mask, row-major with x along a row (<c>index = z·width + x</c>), the
/// layout <see cref="DistanceTransform"/> takes. The structuring element is the four-neighbour cross, and a
/// cell past the grid's edge counts as unset in every operation — so an erosion eats a mask from the edge it
/// touches, and a closing can lose cells on that edge that the mask held.
/// </summary>
public static class Morphology
{
    /// <summary>The mask grown by one cross step per iteration: a cell is set when it or one of its four
    /// neighbours was.</summary>
    public static bool[] Dilate(bool[] mask, int width, int depth, int iterations = 1)
    {
        var grown = (bool[])mask.Clone();
        for (var pass = 0; pass < iterations; pass++) grown = Step(grown, width, depth, grow: true);
        return grown;
    }

    /// <summary>The mask shrunk by one cross step per iteration: a cell stays set only while it and all four
    /// neighbours are, and a neighbour past the edge is not.</summary>
    public static bool[] Erode(bool[] mask, int width, int depth, int iterations = 1)
    {
        var shrunk = (bool[])mask.Clone();
        for (var pass = 0; pass < iterations; pass++) shrunk = Step(shrunk, width, depth, grow: false);
        return shrunk;
    }

    /// <summary>Dilate then erode, each <paramref name="iterations"/> times: gaps narrower than the
    /// structuring element are bridged.</summary>
    public static bool[] Close(bool[] mask, int width, int depth, int iterations = 1)
        => Erode(Dilate(mask, width, depth, iterations), width, depth, iterations);

    /// <summary>Erode then dilate, each <paramref name="iterations"/> times: spurs and strands narrower than
    /// the structuring element are removed.</summary>
    public static bool[] Open(bool[] mask, int width, int depth, int iterations = 1)
        => Dilate(Erode(mask, width, depth, iterations), width, depth, iterations);

    /// <summary>The mask with every hole set: an unset cell is a hole when no four-neighbour path of unset
    /// cells joins it to the grid's edge.</summary>
    public static bool[] FillHoles(bool[] mask, int width, int depth)
    {
        var open = new bool[mask.Length];
        var frontier = new Stack<int>();
        void Seed(int cell)
        {
            if (mask[cell] || open[cell]) return;
            open[cell] = true;
            frontier.Push(cell);
        }
        for (var x = 0; x < width; x++) { Seed(x); Seed((depth - 1) * width + x); }
        for (var z = 0; z < depth; z++) { Seed(z * width); Seed(z * width + width - 1); }
        while (frontier.Count > 0)
        {
            var cell = frontier.Pop();
            int x = cell % width, z = cell / width;
            if (x > 0) Seed(cell - 1);
            if (x < width - 1) Seed(cell + 1);
            if (z > 0) Seed(cell - width);
            if (z < depth - 1) Seed(cell + width);
        }
        var filled = new bool[mask.Length];
        for (var cell = 0; cell < mask.Length; cell++) filled[cell] = !open[cell];
        return filled;
    }

    private static bool[] Step(bool[] mask, int width, int depth, bool grow)
    {
        var result = new bool[mask.Length];
        for (var z = 0; z < depth; z++)
        for (var x = 0; x < width; x++)
        {
            var cell = z * width + x;
            var west = x > 0 && mask[cell - 1];
            var east = x < width - 1 && mask[cell + 1];
            var north = z > 0 && mask[cell - width];
            var south = z < depth - 1 && mask[cell + width];
            result[cell] = grow
                ? mask[cell] || west || east || north || south
                : mask[cell] && west && east && north && south;
        }
        return result;
    }
}
