using PgmStudio.Build.Reading;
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
        var path = drawn.Smoothed(1).Line!;
        if (spec.Brush == CarveBrush.Boulder) Boulders(spec, drawn, path, stated, mouth, ground, air);
        else Tube(spec, drawn, path, stated, mouth, ground, air);
    }

    private static void Tube(CarveSpec spec, MaskArea drawn, Shape path, Shape floors, double mouth,
                             CarveGround ground, HashSet<BlockPlace> air)
    {
        double length = drawn.Length, radius = drawn.Scale, cover = spec.Cover ?? CarveDefaults.Cover;
        foreach (var (x, z, hit) in Shape.Line(path.Points, 2 * radius, LineEnds.Round).Hits())
        {
            if (ground.Top(x, z) is not { } top) continue;
            var along = hit.Arc / Math.Max(path.Arcs[^1], 1e-9) * length;
            var centre = new Column(x, z).Centre;
            var breathing = radius / drawn.RoughAt(centre[0], centre[1]);
            if (hit.Distance > breathing) continue;
            var floor = Math.Round(floors.HeightAlong(along)!.Value);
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
            var size = 2 * drawn.Scale / drawn.RoughAt(stamp.X, stamp.Z);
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
}
