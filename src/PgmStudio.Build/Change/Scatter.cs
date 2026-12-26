using PgmStudio.Build.Reading;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Change;

/// <summary>
/// The operations that strew pieces over an area by seed: lumps on the ground, and the ground broken into plates.
/// Each places its pieces in the frame of the outline as drawn (<see cref="MaskArea.ToDrawn"/>), so every image of
/// the mask under the map's symmetry carries the same pieces.
/// </summary>
internal static class Scatter
{
    private const double LumpTurn = 25;
    /// <summary>How many times its size a lump reaches with the roughest edge, one drawn in to half its distance.</summary>
    private const double RoughReach = 2;
    private const double Jitter = 0.8;
    private static readonly Rectangle Unit = new(0, 0, 1, 1);

    /// <summary>Up to <c>count</c> lumps whose middles fall inside the mask, each a hill on an ellipse
    /// <c>across</c> blocks long, its short axis a share <c>stretch</c> of that, turned at random or within 25
    /// degrees of <c>angle</c>, its edge as <c>rough</c> as stated, <c>heights</c> blocks high and falling as
    /// <c>1 − e^power</c>. Where two lumps overlap their heights add. Only lifts.</summary>
    public static double[] Lumps(ModifierSpec spec, AreaView view)
    {
        var change = new double[view.E.Length];
        var drawn = view.Area.Drawn;
        if (!view.Is(ShapeKind.Area) || drawn.Reach is not { } bounds) return change;
        var count = spec.Count ?? ModifierDefaults.LumpsCount;
        var across = spec.Across ?? ModifierDefaults.LumpsAcross;
        var heights = spec.Heights ?? ModifierDefaults.LumpsHeights;
        var stretch = spec.Stretch ?? ModifierDefaults.LumpsStretch;
        var power = spec.Power ?? ModifierDefaults.LumpsPower;

        var lumps = new List<(MaskArea Outline, Rectangle Reach, double Rise)>();
        for (var k = 0; k < count; k++)
        {
            double Draw(int row) => ValueNoise.Hash(k, row, spec.Seed);
            var (x, z) = Unit.Onto(bounds, Draw(0), Draw(1));
            if (!drawn.Holds(x, z, edge: false) || drawn.ToDrawn(x, z).Turn != Turn.None) continue;
            var radius = Math.Max(0.5, Between(across, Draw(2)) / 2);
            var turn = spec.Angle is { } heading ? heading + LumpTurn * (2 * Draw(4) - 1) : 180 * Draw(4);
            var outline = MaskArea.Of(Shape.Ellipse(x, z, radius, Math.Max(0.5, radius * Between(stretch, Draw(3))), turn));
            lumps.Add((outline, new Rectangle(x, z, x, z).Grown(radius * (spec.Rough is null ? 1 : RoughReach)), Between(heights, Draw(5))));
        }
        if (lumps.Count == 0) return change;

        for (var i = 0; i < change.Length; i++)
        {
            foreach (var ((x, z), lump) in view.DrawnPlaces(i).SelectMany(place => lumps.Select(lump => (place, lump))))
            {
                if (!lump.Reach.Contains(x, z)) continue;
                var e = lump.Outline.E(x, z) * (spec.Rough?.Invoke(x, z) ?? 1);
                if (e < 1) change[i] += lump.Rise * (1 - Math.Pow(Math.Max(e, 0), power));
            }
        }
        return change;
    }

    /// <summary>The ground inside broken into pieces about <c>cell</c> blocks across, their seams bent up to
    /// <c>wander</c> blocks by noise. Each piece is lifted or dropped up to <c>amount</c> blocks and tilted up to
    /// <c>tilt</c> blocks a block about its middle; within <c>gap</c> blocks of a seam the ground is cut up to
    /// <c>depth</c> into a cleft. Plates, seracs, floes and outcrops.</summary>
    public static double[] Shatter(ModifierSpec spec, AreaView view)
    {
        var change = new double[view.E.Length];
        if (!(view.Is(ShapeKind.Area) || view.Area.IsBoard)) return change;
        var cell = Math.Max(spec.Cell ?? ModifierDefaults.ShatterCell, 2);
        double amount = spec.Amount ?? ModifierDefaults.ShatterAmount, tilt = spec.Tilt ?? ModifierDefaults.ShatterTilt;
        double gap = spec.Gap ?? ModifierDefaults.ShatterGap, depth = Math.Abs(spec.Depth ?? ModifierDefaults.ShatterDepth);
        var wander = spec.Wander ?? ModifierDefaults.ShatterWander;
        var seed = spec.Seed;

        Vec3 Middle(Column seat)
        {
            var (a, b) = seat;
            return new Vec3(a + 0.5 + Jitter * (ValueNoise.Hash(a, b, seed) - 0.5), 0,
                            b + 0.5 + Jitter * (ValueNoise.Hash(a, b, unchecked(seed + 1)) - 0.5)) * cell;
        }

        var others = new (Vec3 Middle, double Squared)[25];
        for (var i = 0; i < change.Length; i++)
        {
            if (view.E[i] >= 1) continue;
            var (x, z, _) = view.Drawn(i);
            var bend = new Vec3(ValueNoise.Fractal(x, z, 4 * cell, 2, unchecked(seed + 50)), 0,
                                ValueNoise.Fractal(x, z, 4 * cell, 2, unchecked(seed + 51))) * wander;
            var (bentX, bentZ) = bend.Moves(x, z);
            var bent = new Vec3(bentX, 0, bentZ);

            var nearest = (Seat: default(Column), Middle: default(Vec3), Squared: double.PositiveInfinity);
            var count = 0;
            foreach (var seat in Column.Holding(bentX / cell, bentZ / cell).Within(2).CellsAlongZ())
            {
                var middle = Middle(seat);
                var away = bent - middle;
                var squared = away.Dot(away);
                others[count++] = (middle, squared);
                if (squared < nearest.Squared) nearest = (seat, middle, squared);
            }
            var edge = double.PositiveInfinity;
            foreach (var other in others.AsSpan(0, count))
            {
                var apart = (other.Middle - nearest.Middle).Length;
                if (apart < 1e-9) continue;
                edge = Math.Min(edge, (other.Squared - nearest.Squared) / (2 * apart));
            }

            var (nearestA, nearestB) = nearest.Seat;
            double Draw(int row) => 2 * ValueNoise.Hash(nearestA, nearestB, unchecked(seed + row)) - 1;
            var piece = new Vec3(tilt * Draw(3), amount * Draw(2), tilt * Draw(4)).Dot((bent - nearest.Middle) with { Y = 1 });
            var cleft = gap > 0 ? depth * Modifiers.SmoothStep(gap, 0, edge) : 0;
            change[i] = piece - cleft;
        }
        return change;
    }

    private static double Between((double Least, double Most) range, double share) =>
        range.Least + (range.Most - range.Least) * share;
}
