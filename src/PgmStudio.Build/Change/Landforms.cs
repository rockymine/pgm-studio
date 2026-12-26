using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Change;

/// <summary>Spire, gullies, warp and profile, each answering the change it makes to every column.</summary>
internal static class Landforms
{
    private static double[] None(AreaView view) => new double[view.E.Length];

    private const double SpireCell = 4;

    /// <summary>A needle from the ground at the mask's rim to <c>top</c> at its middle, its sides falling as
    /// <c>(1 − e)^(1 / taper)</c>. Only lifts.</summary>
    public static double[] Spire(ModifierSpec spec, AreaView view, Ground ground)
    {
        var change = None(view);
        if (!view.Is(ShapeKind.Area)) return change;
        double taper = spec.Taper ?? ModifierDefaults.SpireTaper;
        var rough = new Roughness(spec.Jag ?? ModifierDefaults.SpireJag, SpireCell, 3);
        var (middleX, middleZ) = view.Area.Centre;
        var median = Modifiers.MedianWithin(ground.Heights, view.E, 1);
        if (double.IsNaN(median)) return change;
        var baseHeight = ground.HeightAt(middleX, middleZ) ?? median;
        var top = spec.Top ?? median + ModifierDefaults.SpireHeight;
        for (var i = 0; i < change.Length; i++)
        {
            var (drawnX, drawnZ, _) = view.Drawn(i);
            var across = rough.Moved(view.E[i], drawnX, drawnZ, spec.Seed);
            if (across >= 1) continue;
            var shaped = baseHeight + (top - baseHeight) * Math.Pow(1 - Math.Max(across, 0), 1 / Math.Max(taper, 1e-6));
            change[i] = Math.Max(0, shaped - ground.Heights[i]);
        }
        return change;
    }

    /// <summary>Grooves cut outward from the middle of an area between a quarter of its scale and the scale, each
    /// up to <c>depth</c> deep and its own depth by noise. <c>wander</c> bends them, <c>sharpness</c> narrows them.
    /// Only cuts.</summary>
    public static double[] Gullies(ModifierSpec spec, AreaView view, Ground ground)
    {
        var change = None(view);
        if (!view.Is(ShapeKind.Area)) return change;
        var count = spec.Count ?? ModifierDefaults.GulliesCount;
        double depth = Math.Abs(spec.Depth ?? ModifierDefaults.GulliesDepth), wander = spec.Wander ?? ModifierDefaults.GulliesWander;
        var sharpness = spec.Sharpness ?? ModifierDefaults.GulliesSharpness;
        var (middleX, middleZ) = view.Area.Drawn.Centre;
        double inner = 0.25 * view.Area.Scale, outer = view.Area.Scale;
        for (var i = 0; i < change.Length; i++)
        {
            if (view.E[i] >= 1) continue;
            var (x, z, _) = view.Drawn(i);
            var distance = view.Blocks(i);
            var turns = (Heading.YawTo(middleX, middleZ, x, z) + 90) / 360 * count;
            if (wander != 0) turns += wander * ValueNoise.Fractal(x, z, 50, 3, spec.Seed);
            var groove = Math.Pow(1 - Math.Abs(Wave.Arch(turns, 1)), sharpness);
            var each = Math.Max(0, 0.55 + 0.45 * ValueNoise.Fractal(x, z, 25, 2, spec.Seed + 1));
            var along = Modifiers.SmoothStep(inner, inner + 0.25 * (outer - inner), distance)
                        * Modifiers.SmoothStep(outer, outer - 0.3 * (outer - inner), distance);
            change[i] = -depth * groove * each * along;
        }
        return change;
    }

    /// <summary>The ground inside resampled at positions shifted by noise, up to <c>amount</c> blocks, so its
    /// outlines swirl while its heights are the ground's own.</summary>
    public static double[] Warp(ModifierSpec spec, AreaView view, Ground ground)
    {
        var change = None(view);
        double amount = spec.Amount ?? ModifierDefaults.WarpAmount, cell = spec.Cell ?? ModifierDefaults.WarpCell;
        for (var i = 0; i < change.Length; i++)
        {
            if (view.E[i] >= 1) continue;
            var (x, z, turn) = view.Drawn(i);
            var shiftX = amount * (0.75 * ValueNoise.Fractal(x, z, cell, 3, spec.Seed)
                                   + 0.25 * ValueNoise.Fractal(x, z, cell / 4, 2, spec.Seed + 2));
            var shiftZ = amount * (0.75 * ValueNoise.Fractal(x, z, cell, 3, spec.Seed + 1)
                                   + 0.25 * ValueNoise.Fractal(x, z, cell / 4, 2, spec.Seed + 3));
            var (warpedX, warpedZ) = new Vec3(shiftX, 0, shiftZ).Moves(x, z);
            var (sampleX, sampleZ) = view.Area.FromDrawn(warpedX, warpedZ, turn);
            change[i] = ground.Sample(sampleX, sampleZ, ground.Heights[i]) - ground.Heights[i];
        }
        return change;
    }

    private const double ProfileCell = 6;

    /// <summary>A cross-section set by distance from a line. Out to the first step the floor is the ground, or
    /// <c>floor</c> where it is stated; each step then eases from the level before it to <c>rise</c> blocks over
    /// the floor between its start and its end, and holds there beyond, so a floor and two steps are a lower
    /// cliff, a bench, an upper cliff and a plateau. The first cliff rises out of the floor and never cuts it.
    /// <c>talus</c> lifts the floor over that many blocks before the first step by <c>apron</c> of its rise;
    /// <c>jag</c> moves every step's edges in and out by noise; <c>side</c> keeps one hand of the line.</summary>
    public static double[] Profile(ModifierSpec spec, AreaView view, Ground ground)
    {
        var change = None(view);
        if (view.Side is not { } sides) return change;
        var half = view.Area.Scale;
        var steps = spec.Steps is { Count: > 0 } stated
            ? stated.OrderBy(step => step.Start).ToArray()
            : ModifierDefaults.ProfileSteps.Select(step => new ProfileStep(step.Start * half, step.End * half, step.Rise)).ToArray();
        var nominal = spec.Floor ?? (ground.Under(view.Area.Line!) is { } stood ? Modifiers.Median(stood.Points.Select(point => point[2])) : double.NaN);
        if (double.IsNaN(nominal)) return change;
        var rough = new Roughness(spec.Jag ?? ModifierDefaults.ProfileJag, ProfileCell, 2);
        var talus = spec.Talus ?? ModifierDefaults.ProfileTalus;
        var apron = spec.Apron ?? ModifierDefaults.Apron;
        for (var i = 0; i < change.Length; i++)
        {
            if (view.E[i] >= 1 || spec.Side is { } hand && sides[i] != (hand >= 0 ? 1 : -1)) continue;
            var distance = view.Blocks(i);
            var (drawnX, drawnZ, _) = view.Drawn(i);
            var ragged = rough.At(drawnX, drawnZ, spec.Seed);
            var height = ground.Heights[i];
            var shaped = spec.Floor ?? height;
            if (talus > 0)
                shaped += apron * steps[0].Rise * Modifiers.SmoothStep(steps[0].Start - talus, steps[0].Start, distance);
            var before = nominal;
            for (var n = 0; n < steps.Length; n++)
            {
                var top = nominal + steps[n].Rise;
                var cliff = before + (top - before) * Modifiers.SmoothStep(steps[n].Start + ragged, steps[n].End + ragged, distance);
                if (n == 0) cliff = top >= before ? Math.Max(shaped, cliff) : Math.Min(shaped, cliff);
                if (distance >= steps[n].Start + ragged) shaped = cliff;
                if (distance >= steps[n].End + ragged) shaped = top;
                before = top;
            }
            change[i] = shaped - height;
        }
        return change;
    }
}
