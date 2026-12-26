using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Change;

/// <summary>What a landform's height is counted from.</summary>
public enum LandFrom
{
    /// <summary>A course.</summary>
    At,

    /// <summary>The ground of each column.</summary>
    Each,

    /// <summary>The ground along the line.</summary>
    Along,
}

/// <summary>How the share runs from one point of a section to the next.</summary>
public enum SectionCurve
{
    /// <summary>Evenly.</summary>
    Straight,

    /// <summary>Slow at both ends.</summary>
    Eased,

    /// <summary>Bent by the point's power.</summary>
    Power,
}

/// <summary>One point of a section.</summary>
/// <param name="Out">Blocks out from the rim of an area, or from a line.</param>
/// <param name="Share">How much of the way to the height is taken there.</param>
/// <param name="Curve">How the share runs to the next point.</param>
/// <param name="Power">The power of a bent run.</param>
public readonly record struct SectionPoint(double Out, double Share, SectionCurve Curve = SectionCurve.Straight, double Power = 1);

/// <summary>How a section's edge wanders.</summary>
/// <param name="Share">The most it moves, as a share of the distance.</param>
/// <param name="Cell">The width of the noise's largest feature.</param>
/// <param name="Octaves">How many finer sizes ride on it.</param>
/// <param name="Inward">Whether it only draws the edge in.</param>
public readonly record struct Roughness(double Share, double Cell, int Octaves, bool Inward = false);

/// <summary>How high the ground gets and how it falls off, which every landform translates into.</summary>
public sealed record Landform
{
    /// <summary>What <see cref="Height"/> is counted from.</summary>
    public required LandFrom From { get; init; }

    /// <summary>A course, or blocks over what it is counted from.</summary>
    public required double Height { get; init; }

    /// <summary>The points, in order outward.</summary>
    public required IReadOnlyList<SectionPoint> Section { get; init; }

    /// <summary>How the edge wanders; null keeps it as drawn.</summary>
    public Roughness? Rough { get; init; }

    /// <summary>Which way the ground may move.</summary>
    public ModifierMode Mode { get; init; }

    /// <summary>The hand of the line counted outward, the other below zero; null for both.</summary>
    public int? Hand { get; init; }

    /// <summary>The farthest column it moves, in blocks from the middle or the line.</summary>
    public double Reach { get; init; } = double.PositiveInfinity;

    /// <summary>The height of the steps its fall is cut in; zero cuts none.</summary>
    public double Ledges { get; init; }
}

/// <summary>Lays a <see cref="Landform"/> over one outline.</summary>
internal static class LandformLay
{
    public static double[] Lay(Landform land, AreaView view, Ground ground, int seed)
    {
        var change = new double[view.E.Length];
        Shape? line = null;
        if (land.From == LandFrom.Along && (line = ground.Under(view.Area.Line!)) is null) return change;
        var rim = view.Along is null ? view.Area.Scale : 0;
        for (var i = 0; i < change.Length; i++)
        {
            var distance = view.Blocks(i);
            if (distance > land.Reach) continue;
            if (land.Hand is { } hand && view.Side![i] != hand) distance = -Math.Max(distance, double.Epsilon);
            else if (land.Rough is { } rough)
            {
                var (x, z, _) = view.Drawn(i);
                var noise = ValueNoise.Fractal(x, z, rough.Cell, rough.Octaves, seed);
                distance *= 1 + rough.Share * (rough.Inward ? 0.5 + 0.5 * noise : noise);
            }
            var share = ShareAt(land.Section, distance - rim);
            var height = ground.Heights[i];
            var to = land.From switch
            {
                LandFrom.At => land.Height,
                LandFrom.Each => height + land.Height,
                _ => line!.HeightAlong(view.Along![i])!.Value + land.Height,
            };
            var moved = land.From == LandFrom.Each ? land.Height * share : (to - height) * share;
            if (land.Ledges > 0 && share < 1)
                moved = to + Math.Floor((1 - share) * (height - to) / land.Ledges) * land.Ledges - height;
            change[i] = land.Mode switch
            {
                ModifierMode.Lift => Math.Max(moved, 0),
                ModifierMode.Cut => Math.Min(moved, 0),
                _ => moved,
            };
        }
        return change;
    }

    private static double ShareAt(IReadOnlyList<SectionPoint> points, double at)
    {
        var n = points.Count - 1;
        while (n >= 0 && at < points[n].Out) n--;
        if (n < 0) return points[0].Share;
        if (n == points.Count - 1) return points[n].Share;
        SectionPoint from = points[n], next = points[n + 1];
        var along = (at - from.Out) / Math.Max(next.Out - from.Out, 1e-9);
        var bent = from.Curve switch
        {
            SectionCurve.Eased => Modifiers.SmoothStep(0, 1, along),
            SectionCurve.Power => Math.Pow(along, from.Power),
            _ => along,
        };
        return from.Share + (next.Share - from.Share) * bent;
    }
}

/// <summary>The operations that are a <see cref="Landform"/>: each only says which one its fields state.</summary>
internal static class LandformWords
{
    private const double RidgeCell = 10;
    private const double ButteCell = 8;

    /// <summary>The landform one outline states, or null where the operation reads no such outline.</summary>
    public static Landform? Of(ModifierSpec spec, AreaView view, Ground ground)
    {
        var scale = view.Area.Scale;
        var rim = view.Along is null ? scale : 0;
        switch (spec.Op)
        {
            case ModifierOp.Mound:
                return new Landform
                {
                    From = LandFrom.Each, Height = spec.Rise ?? ModifierDefaults.MoundRise,
                    Section = [new(-rim, 1, SectionCurve.Power, spec.Power ?? ModifierDefaults.MoundPower), new(scale - rim, 0)],
                };
            case ModifierOp.Ridge when view.Is(ShapeKind.Line, ShapeKind.Area):
                return new Landform
                {
                    From = LandFrom.Each, Height = spec.Rise ?? ModifierDefaults.RidgeRise,
                    Section = [new(-rim, 1, SectionCurve.Power, 2), new(scale - rim, 0)],
                    Rough = new((spec.Wander ?? ModifierDefaults.RidgeWander) / scale, RidgeCell, 2, Inward: true),
                };
            case ModifierOp.Level:
            {
                double inner = spec.Inner ?? ModifierDefaults.LevelInner, outer = spec.Outer ?? ModifierDefaults.LevelOuter;
                var top = spec.Top ?? Modifiers.MedianWithin(ground.Heights, view.E, inner);
                return double.IsNaN(top) ? null : new Landform
                {
                    From = LandFrom.At, Height = top,
                    Section = [new(inner * scale - rim, 1, SectionCurve.Eased), new(Math.Max(outer, inner) * scale - rim, 0)],
                };
            }
            case ModifierOp.Butte when view.Is(ShapeKind.Area):
            {
                var top = spec.Top ?? Modifiers.MedianWithin(ground.Heights, view.E, 1) + ModifierDefaults.ButteHeight;
                var cliff = Math.Max(spec.Cliff ?? ModifierDefaults.ButteCliff, 1e-6);
                var talus = Math.Max(spec.Talus ?? ModifierDefaults.ButteTalus, 1e-6);
                return double.IsNaN(top) ? null : new Landform
                {
                    From = LandFrom.At, Height = top, Mode = ModifierMode.Lift,
                    Section = [new(0, 1), new(cliff, spec.Apron ?? ModifierDefaults.Apron), new(cliff + talus, 0)],
                    Rough = new(spec.Jag ?? ModifierDefaults.ButteJag, ButteCell, 3),
                };
            }
            case ModifierOp.Scarp when view.Side is not null:
            {
                var cliff = Math.Max(spec.Cliff ?? ModifierDefaults.ScarpCliff, 1e-6);
                var talus = Math.Max(spec.Talus ?? ModifierDefaults.ScarpTalus, 1e-6);
                var apron = spec.Apron ?? ModifierDefaults.Apron;
                return new Landform
                {
                    From = LandFrom.Each, Height = spec.Height ?? ModifierDefaults.ScarpHeight,
                    Section = [new(-talus, 0), new(0, apron), new(0, 0.5), new(cliff, 1)],
                    Hand = (spec.Side ?? ModifierDefaults.ScarpSide) >= 0 ? 1 : -1,
                    Reach = Math.BitDecrement(scale),
                };
            }
            case ModifierOp.Canyon when view.Along is not null:
            {
                var flat = (spec.Bed ?? ModifierDefaults.CanyonBed) * scale;
                return new Landform
                {
                    From = LandFrom.Along, Height = -(spec.Depth ?? ModifierDefaults.CanyonDepth), Mode = ModifierMode.Cut,
                    Section = [new(flat, 1, SectionCurve.Power, spec.Wall ?? ModifierDefaults.CanyonWall), new(Math.Max(scale, flat + 1e-6), 0)],
                    Reach = scale, Ledges = spec.Ledges ?? ModifierDefaults.CanyonLedges,
                };
            }
            default:
                return null;
        }
    }
}
