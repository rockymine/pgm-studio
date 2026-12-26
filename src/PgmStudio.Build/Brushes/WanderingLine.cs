using PgmStudio.Geom;
using PgmStudio.Fields.Noise;

namespace PgmStudio.Build.Brushes;

/// <summary>A drawn line that meanders between its points.</summary>
public static class WanderingLine
{
    /// <summary>The blocks of line in a bend that states no length.</summary>
    public const int DefaultLength = 16;

    /// <summary>The farthest a line strays from the drawn one, in blocks.</summary>
    public const double MaxWander = 8;

    /// <summary>The shortest and longest bend a line may state, in blocks.</summary>
    public const int MinLength = 4, MaxLength = 64;

    private const uint Salt = 0x5A17;

    /// <summary>The curve through the drawn points, pushed aside and held at both ends, with every height a point states.</summary>
    /// <param name="vertices">The drawn points.</param>
    /// <param name="wander">How far the line may stray, in blocks.</param>
    /// <param name="length">How many blocks of line one bend takes.</param>
    /// <param name="seed">What the noise is drawn from.</param>
    public static List<double[]> Of(IReadOnlyList<double[]> vertices, double wander, int? length, uint seed)
    {
        var line = Centreline.Of(vertices);
        var reach = Math.Clamp(wander, 0, MaxWander);
        if (reach <= 0 || line.Count < 2) return line;
        var period = Math.Clamp(length ?? DefaultLength, MinLength, MaxLength);

        var total = Polyline.Length(line);
        var steps = (int)Math.Ceiling(total);
        if (steps < 2) return line;
        var ease = Math.Min(period / 2.0, total / 4);
        var flip = (int)(PatternNoise.Hash(0, 2, seed + Salt) & 1);

        double Offset(int at)
        {
            var along = total * at / steps;
            var fade = Math.Clamp(Math.Min(along, total - along) / ease, 0, 1);
            fade = fade * fade * (3 - 2 * fade);
            var grain = 2 * PatternNoise.Value(at, 1, seed + Salt, Math.Max(1, period / 2)) - 1;
            return reach * fade * Math.Clamp(Swing(at, period, flip, seed + Salt) + 0.25 * grain, -1, 1);
        }
        var bent = Centreline.Aside(Centreline.Even(line, steps), [.. Enumerable.Range(0, steps + 1).Select(Offset)]);
        foreach (var (point, arc) in line.Zip(Shape.Line(line, 0).Arcs).Where(place => place.First.Length > 2))
        {
            var at = (int)Math.Round(arc / total * steps);
            bent[at] = [.. bent[at][..2], point[2]];
        }
        return bent;
    }

    private static double Swing(int at, int period, int flip, uint seed)
    {
        var bends = (double)at / period;
        var bend = (int)Math.Floor(bends);
        var share = bends - bend;
        double from = Bend(bend, flip, seed), to = Bend(bend + 1, flip, seed);
        return from + (to - from) * (share * share * (3 - 2 * share));
    }

    private static double Bend(int bend, int flip, uint seed)
        => (((bend + flip) & 1) == 0 ? 1 : -1) * (0.55 + 0.45 * PatternNoise.Unit(bend, 0, seed));
}
