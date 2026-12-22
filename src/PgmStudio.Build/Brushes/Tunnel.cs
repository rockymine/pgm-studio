using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom.Relief;

namespace PgmStudio.Build.Brushes;

internal static class Tunnel
{
    private const double StampSpacing = 1;

    internal static void Cut(CarveSpec spec, MaskArea drawn, Func<int, int, int?> groundTop, HashSet<(int X, int Y, int Z)> air)
    {
        var line = drawn.Line!;
        if (drawn.Length <= 0) return;

        double? Standing(double[] end)
        {
            if (end is [_, _, var floor, ..]) return floor;
            var (x, z) = Column.Holding(end[0], end[1]);
            return groundTop(x, z);
        }
        var (first, last) = (Standing(line.Points[0]), Standing(line.Points[^1]));
        if ((first ?? last) is not { } either) return;
        var stated = Shape.Line([[.. line.Points[0][..2], first ?? either], .. line.Points.Skip(1).SkipLast(1),
                                 [.. line.Points[^1][..2], last ?? either]], drawn.Scale);

        var mouth = spec.Mouth ?? CarveDefaults.Mouth;
        var floors = Profile(spec, stated, drawn.Length, mouth);
        var path = Woven(spec, drawn.Smoothed(1).Line!, drawn.Length);
        if (spec.Brush == CarveBrush.Boulder) Boulders(spec, drawn, path, floors, mouth, groundTop, air);
        else Tube(spec, drawn, path, floors, mouth, groundTop, air);
    }

    private static void Tube(CarveSpec spec, MaskArea drawn, Shape path, Shape floors, double mouth,
                             Func<int, int, int?> groundTop, HashSet<(int X, int Y, int Z)> air)
    {
        double length = drawn.Length, radius = drawn.Scale, sag = spec.Sag ?? 0, cover = spec.Cover ?? CarveDefaults.Cover;
        var widest = radius * (1 + Math.Abs(spec.Wander ?? CarveDefaults.TunnelWander));
        foreach (var (x, z, hit) in Shape.Line(path.Points, widest, LineEnds.Round).Hits())
        {
            if (groundTop(x, z) is not { } top) continue;
            var along = hit.Arc / Math.Max(path.Arcs[^1], 1e-9) * length;
            var breathing = Breathing(spec, radius, along);
            if (hit.Distance > Math.Min(widest, breathing)) continue;
            var floor = Math.Round(floors.HeightAlong(along)!.Value - sag * Wave.Arch(along, length));
            var axis = floor + CarveDefaults.TunnelLift * breathing;
            var crown = (int)Math.Ceiling(axis + Disc.HalfChord(breathing, hit.Distance)) - 1;
            var cutting = along < mouth || along > length - mouth || crown >= top - cover;
            for (var course = (int)floor; course < top; course++)
            {
                var over = course + 0.5 - axis;
                if (!cutting && over > 0 && !Disc.Holds(breathing, hit.Distance, over)) break;
                air.Add((x, course, z));
            }
        }
    }

    private static void Boulders(CarveSpec spec, MaskArea drawn, Shape path, Shape floors, double mouth,
                                 Func<int, int, int?> groundTop, HashSet<(int X, int Y, int Z)> air)
    {
        double length = drawn.Length, cover = spec.Cover ?? CarveDefaults.Cover;
        foreach (var stamp in BrushedLine.Stamps(path, floors, length, StampSpacing))
        {
            var size = 2 * Breathing(spec, drawn.Scale, stamp.Along);
            var floor = Math.Round(stamp.Height);
            var middle = Column.Holding(stamp.X, stamp.Z);
            var (drawnX, drawnZ, turn) = drawn.ToDrawn(stamp.X, stamp.Z);
            var origin = Column.Holding(drawnX, drawnZ);
            var course = Icosphere.MiddleCourse(size / 2, floor);
            var body = Boulder.Body(size, (uint)(spec.Seed * 7919 + stamp.Index), (0, 0));
            var crown = course + body.Max(block => block.Y);
            var open = stamp.Along < mouth || stamp.Along > length - mouth
                       || groundTop(middle.X, middle.Z) is { } over && crown >= over - cover;
            var lowest = new Dictionary<Column, int>();
            foreach (var (x, y, z) in body)
            {
                var centre = origin.Shifted(x, z).Centre;
                var (imageX, imageZ) = drawn.FromDrawn(centre[0], centre[1], turn);
                var column = Column.Holding(imageX, imageZ);
                var at = course + y;
                if (at < floor || groundTop(column.X, column.Z) is not { } top || at >= top) continue;
                air.Add((column.X, at, column.Z));
                lowest[column] = Math.Min(at, lowest.GetValueOrDefault(column, at));
            }
            if (!open) continue;
            foreach (var (column, low) in lowest)
                for (var at = low; at < groundTop(column.X, column.Z); at++) air.Add((column.X, at, column.Z));
        }
    }

    private static double Breathing(CarveSpec spec, double radius, double along) =>
        radius * (1 + (spec.Wander ?? CarveDefaults.TunnelWander) * ValueNoise.Fractal(along, 0.5, 9, 2, spec.Seed));

    private static Shape Profile(CarveSpec spec, Shape floors, double length, double mouth)
    {
        var run = Run(length);
        var floor = new double[run.Length];
        var phase = Wave.Phase(spec.Seed, 0);
        for (var i = 0; i < run.Length; i++)
        {
            var along = run[i];
            var held = along;
            if (spec.LevelMouths)
            {
                var level = Math.Min(mouth, length / 2);
                held = length - 2 * level > 0 ? Math.Clamp((along - level) / (length - 2 * level), 0, 1) * length : along;
            }
            floor[i] = floors.HeightAlong(held)!.Value
                       + (spec.Undulation ?? 0) * Wave.At(along, CarveDefaults.UndulationWave, phase) * Fade(along, length);
        }
        if (spec.MaxClimb is { } climb and > 0)
            for (var pass = 0; pass < 3; pass++)
            {
                for (var i = 1; i < run.Length; i++)
                    floor[i] = Math.Clamp(floor[i], floor[i - 1] - climb * (run[i] - run[i - 1]), floor[i - 1] + climb * (run[i] - run[i - 1]));
                for (var i = run.Length - 2; i >= 0; i--)
                    floor[i] = Math.Clamp(floor[i], floor[i + 1] - climb * (run[i + 1] - run[i]), floor[i + 1] + climb * (run[i + 1] - run[i]));
            }
        return floors.Graded(run.Zip(floor));
    }

    private static double[] Run(double length)
        => [.. Enumerable.Range(0, (int)Math.Floor(length / CarveDefaults.RunStep) + 2).Select(step => Math.Min(step * CarveDefaults.RunStep, length))];

    private static Shape Woven(CarveSpec spec, Shape path, double length)
    {
        var whole = path.Arcs[^1];
        if (spec.Weave is not { } weave || weave == 0 || spec.WeaveWaves is not { Count: > 0 } waves || whole <= 0) return path;
        var points = new List<double[]>();
        foreach (var along in Run(length))
        {
            var offset = 0.0;
            for (var wave = 0; wave < waves.Count; wave++) offset += Wave.At(along, waves[wave], Wave.Phase(spec.Seed, wave + 1));
            offset = weave * offset / waves.Count * Fade(along, length);
            var (x, z) = path.PointBeside(along / Math.Max(length, 1e-9) * whole, offset, CarveDefaults.RunStep);
            points.Add([x, z]);
        }
        return Shape.Line(points, path.HalfWidth);
    }

    private static double Fade(double along, double length)
    {
        static double Ramp(double distance)
        {
            var share = Math.Clamp((distance - CarveDefaults.FadeFrom) / (CarveDefaults.FadeTo - CarveDefaults.FadeFrom), 0, 1);
            return share * share * (3 - 2 * share);
        }
        return Math.Min(Ramp(along), Ramp(length - along));
    }
}
