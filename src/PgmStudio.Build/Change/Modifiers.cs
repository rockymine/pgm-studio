using PgmStudio.Build.Reading;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Change;

/// <summary>
/// The terraform operations a sketch's modifier stack runs over the ground, each one a change to a field of column
/// heights inside its mask. <see cref="Apply"/> measures every column against each area, computes the operation's
/// change per area, combines the areas, fades the result by <see cref="ModifierSpec.Soft"/>, lets
/// <see cref="ModifierSpec.Mode"/> clamp its direction and adds it to the heights.
/// </summary>
public static class Modifiers
{
    private const int SeedStride = 37;

    /// <summary>The spacing of the curve a River, a Canyon or a Road follows through the points of its line.</summary>
    private const double PathStep = 1;

    /// <summary>The area an operation follows: a canyon, river or road rounds the line it is given.</summary>
    public static MaskArea Followed(ModifierOp op, MaskArea area) =>
        op is ModifierOp.Canyon or ModifierOp.River or ModifierOp.Road ? area.Smoothed(PathStep) : area;

    /// <summary>Runs one modifier over the heights in place, noting the surface of any water it makes.</summary>
    public static void Apply(ModifierSpec spec, double[] heights, double[] xs, double[] zs, double[]? waters = null,
                             double[]? standing = null)
    {
        var areas = spec.Areas;
        var count = heights.Length;
        if (areas.Count == 0 || count == 0) return;

        var ground = new Ground(heights, xs, zs, standing);
        var stepWater = new double[count];
        Array.Fill(stepWater, double.NaN);
        var nearest = new double[count];
        Array.Fill(nearest, double.PositiveInfinity);
        var changes = new double[areas.Count][];
        for (var at = 0; at < areas.Count; at++)
        {
            var area = Followed(spec.Op, areas[at]);
            var view = new AreaView(area, xs, zs);
            for (var i = 0; i < count; i++) nearest[i] = Math.Min(nearest[i], view.E[i]);
            changes[at] = spec.Op switch
            {
                ModifierOp.Mound or ModifierOp.Level or ModifierOp.Ridge or ModifierOp.Butte or ModifierOp.Scarp
                    or ModifierOp.Canyon => LandformWords.Of(spec, view, ground) is { } land
                        ? LandformLay.Lay(land, view, ground, spec.Seed)
                        : new double[count],
                ModifierOp.Crater => CraterChange(spec, area.Scale, view.E, heights),
                ModifierOp.Noise => NoiseChange(spec, view),
                ModifierOp.Spire => Landforms.Spire(spec, view, ground),
                ModifierOp.Gullies => Landforms.Gullies(spec, view, ground),
                ModifierOp.Warp => Landforms.Warp(spec, view, ground),
                ModifierOp.River => Paths.River(spec, view, ground, stepWater),
                ModifierOp.Road => Paths.Road(spec, view, ground),
                ModifierOp.Profile => Landforms.Profile(spec, view, ground),
                ModifierOp.Coast => Paths.Coast(spec, view, ground, stepWater),
                ModifierOp.Lumps => Scatter.Lumps(spec, view),
                ModifierOp.Shatter => Scatter.Shatter(spec, view),
                _ => new double[count],
            };
        }
        if (waters is not null)
            for (var i = 0; i < count; i++)
                if (!double.IsNaN(stepWater[i])) waters[i] = stepWater[i];

        var change = Combine(spec, changes);
        var soft = spec.Soft is > 0 ? spec.Soft : null;
        for (var i = 0; i < count; i++)
        {
            var moved = soft is { } share ? change[i] * SmoothStep(1, 1 - share, nearest[i]) : change[i];
            heights[i] += spec.Mode switch
            {
                ModifierMode.Lift => Math.Max(moved, 0),
                ModifierMode.Cut => Math.Min(moved, 0),
                _ => moved,
            };
        }
    }

    /// <summary>Lays one landform over one outline, over the heights in place.</summary>
    public static void Lay(Landform land, MaskArea area, double[] heights, double[] xs, double[] zs, int seed = 1)
    {
        var change = LandformLay.Lay(land, new AreaView(area, xs, zs), new Ground(heights, xs, zs), seed);
        for (var i = 0; i < change.Length; i++) heights[i] += change[i];
    }

    /// <summary>The lower of two heights with the seam between them rounded over <paramref name="melt"/> blocks;
    /// where they meet it lies a quarter of the melt under both. A melt of zero is the plain minimum.</summary>
    public static double SmoothMin(double ground, double bowl, double melt)
    {
        if (melt <= 0) return Math.Min(ground, bowl);
        var blend = Math.Clamp(0.5 + 0.5 * (bowl - ground) / melt, 0, 1);
        return bowl * (1 - blend) + ground * blend - melt * blend * (1 - blend);
    }

    /// <summary>0 at <paramref name="edge0"/>, 1 at <paramref name="edge1"/>, eased between; equal edges make a step.</summary>
    public static double SmoothStep(double edge0, double edge1, double value)
    {
        var span = edge1 - edge0;
        if (span == 0) return value >= edge0 ? 1 : 0;
        var along = Math.Clamp((value - edge0) / span, 0, 1);
        return along * along * (3 - 2 * along);
    }

    // The bowl is flat to `flat` blocks, climbs `slope` a block, and past the rim climbs out of reach.
    private static double[] CraterChange(ModifierSpec spec, double scale, double[] distance, double[] heights)
    {
        double floor = spec.Floor ?? ModifierDefaults.CraterFloor, flat = spec.Flat ?? ModifierDefaults.CraterFlat;
        double slope = spec.Slope ?? ModifierDefaults.CraterSlope, melt = spec.Melt ?? ModifierDefaults.CraterMelt;
        var change = new double[distance.Length];
        for (var i = 0; i < change.Length; i++)
        {
            var bowl = floor + slope * Math.Max(0, distance[i] * scale - flat)
                       + (distance[i] > 1 ? 1000 * (distance[i] - 1) : 0);
            change[i] = SmoothMin(heights[i], bowl, melt) - heights[i];
        }
        return change;
    }

    private static double[] NoiseChange(ModifierSpec spec, AreaView view)
    {
        IReadOnlyList<NoiseSize> sizes = spec.Sizes is { Count: > 0 } stated ? stated : [ModifierDefaults.Size];
        var change = new double[view.E.Length];
        for (var i = 0; i < change.Length; i++)
        {
            if (view.E[i] >= 1) continue;
            var (x, z, _) = view.Drawn(i);
            var sum = 0.0;
            for (var size = 0; size < sizes.Count; size++)
                sum += sizes[size].Rise * ValueNoise.Fractal(x, z, sizes[size].Cell, sizes[size].Octaves,
                                                              unchecked(spec.Seed + size * SeedStride));
            change[i] = sum;
        }
        return change;
    }

    // Several areas of a Hill or Hollow join by the p-norm of their magnitudes, which fills the saddle where two
    // overlap; zero keeps the greater. Cuts are depths and join the same way. Any other operation takes, per
    // column, the change that moves the ground furthest.
    private static double[] Combine(ModifierSpec spec, double[][] changes)
    {
        if (changes.Length == 1) return changes[0];
        var combined = new double[changes[0].Length];
        if (spec.Op is ModifierOp.Mound or ModifierOp.Crater)
        {
            var cut = changes.All(area => area.All(value => value <= 0)) && changes.Any(area => area.Any(value => value < 0));
            var join = spec.Join ?? ModifierDefaults.Join;
            var sign = cut ? -1.0 : 1.0;
            for (var i = 0; i < combined.Length; i++)
            {
                double largest = 0, sum = 0;
                foreach (var area in changes)
                {
                    var magnitude = Math.Max(sign * area[i], 0);
                    largest = Math.Max(largest, magnitude);
                    if (join > 0) sum += Math.Pow(magnitude, join);
                }
                combined[i] = sign * (join > 0 ? Math.Pow(sum, 1 / join) : largest);
            }
            return combined;
        }
        Array.Copy(changes[0], combined, combined.Length);
        foreach (var area in changes.Skip(1))
            for (var i = 0; i < combined.Length; i++)
                if (Math.Abs(area[i]) > Math.Abs(combined[i])) combined[i] = area[i];
        return combined;
    }

    /// <summary>The median of the heights of the columns nearer than <paramref name="below"/>, or NaN.</summary>
    internal static double MedianWithin(double[] heights, double[] distance, double below) =>
        Median(heights.Where((_, column) => distance[column] < below));

    /// <summary>The middle value, or the mean of the two middle ones; NaN of none.</summary>
    internal static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length == 0 ? double.NaN
             : sorted.Length % 2 == 1 ? sorted[middle]
             : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
