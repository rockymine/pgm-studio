using PgmStudio.Build.Reading;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Brushes;

internal static class Tunnel
{
    private const double StampSpacing = 1;

    internal static void Cut(CarveSpec spec, MaskArea drawn, CarveGround ground, HashSet<BlockPlace> air)
    {
        var line = drawn.Line!;
        if (drawn.Length <= 0) return;

        double? Standing(double[] end)
        {
            if (end is [_, _, var floor, ..]) return floor;
            return ground.TopAt(end[0], end[1]);
        }
        var (first, last) = (Standing(line.Points[0]), Standing(line.Points[^1]));
        if ((first ?? last) is not { } either) return;
        var stated = Shape.Line([[.. line.Points[0][..2], first ?? either], .. line.Points.Skip(1).SkipLast(1),
                                 [.. line.Points[^1][..2], last ?? either]], drawn.Scale);

        var mouth = spec.Mouth ?? CarveDefaults.Mouth;
        var floors = Profile(spec, stated, drawn.Length, spec.Mouth is > 0 ? spec.Mouth.Value : CarveDefaults.LevelRun);
        var path = Woven(spec, drawn.Smoothed(1).Line!, drawn.Length);
        if (spec.Brush == CarveBrush.Boulder) Boulders(spec, drawn, path, floors, mouth, ground, air);
        else Tube(spec, drawn, path, floors, mouth, ground, air);
    }

    private static void Tube(CarveSpec spec, MaskArea drawn, Shape path, Shape floors, double mouth,
                             CarveGround ground, HashSet<BlockPlace> air)
    {
        double length = drawn.Length, radius = drawn.Scale, sag = spec.Sag ?? 0, cover = spec.Cover ?? CarveDefaults.Cover;
        var widest = radius * (1 + Math.Abs(spec.Wander ?? CarveDefaults.TunnelWander));
        foreach (var (x, z, hit) in Shape.Line(path.Points, widest, LineEnds.Round).Hits())
        {
            if (ground.Top(x, z) is not { } top) continue;
            var along = hit.Arc / Math.Max(path.Arcs[^1], 1e-9) * length;
            var breathing = Breathing(spec, radius, along);
            if (hit.Distance > Math.Min(widest, breathing)) continue;
            var floor = Math.Round(floors.HeightAlong(along)!.Value - sag * Wave.Arch(along, length));
            var axis = floor + CarveDefaults.TunnelLift * breathing;
            var crown = (int)Math.Ceiling(axis + Ellipse.HalfChord(breathing, hit.Distance)) - 1;
            var cutting = along < mouth || along > length - mouth || crown >= top - cover;
            for (var course = (int)floor; course < top; course++)
            {
                var over = course + 0.5 - axis;
                if (!cutting && over > 0 && !Ellipse.Contains(breathing, hit.Distance, over)) break;
                air.Add((x, course, z));
            }
        }
    }

    private static void Boulders(CarveSpec spec, MaskArea drawn, Shape path, Shape floors, double mouth,
                                 CarveGround ground, HashSet<BlockPlace> air)
    {
        double length = drawn.Length, cover = spec.Cover ?? CarveDefaults.Cover;
        foreach (var stamp in BrushedLine.Stamps(path, floors, length, StampSpacing))
        {
            var size = 2 * Breathing(spec, drawn.Scale, stamp.Along);
            var floor = Math.Round(stamp.Height);
            var middle = Column.Holding(stamp.X, stamp.Z);
            var course = Icosphere.MiddleCourse(size / 2, floor);
            var body = Boulder.Body(size, (uint)(spec.Seed * 7919 + stamp.Index), (0, 0));
            var crown = course + body.Max(block => block.Y);
            var mouthed = stamp.Along < mouth || stamp.Along > length - mouth;
            var thin = ground.TopAt(stamp.X, stamp.Z) is { } over && crown >= over - cover;
            var spans = new Dictionary<Column, (int Low, int High)>();
            foreach (var (x, y, z) in body)
            {
                var column = middle.Shifted(x, z);
                var at = course + y;
                if (at < floor || ground.Top(column.X, column.Z) is not { } top || at >= top) continue;
                air.Add((column.X, at, column.Z));
                var (low, high) = spans.GetValueOrDefault(column, (at, at));
                spans[column] = (Math.Min(at, low), Math.Max(at, high));
            }
            foreach (var (column, (low, high)) in spans)
            {
                if (ground.Top(column.X, column.Z) is not { } top || !mouthed && !(thin && high >= top - cover)) continue;
                for (var at = low; at < top; at++) air.Add((column.X, at, column.Z));
            }
        }
    }

    private static double Breathing(CarveSpec spec, double radius, double along) =>
        radius * (1 + (spec.Wander ?? CarveDefaults.TunnelWander) * ValueNoise.Fractal(along, 0.5, 9, 2, spec.Seed));

    private static Shape Profile(CarveSpec spec, Shape floors, double length, double levelRun)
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
                var level = Math.Min(levelRun, length / 2);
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
