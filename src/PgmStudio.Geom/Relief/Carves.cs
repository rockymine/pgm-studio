using PgmStudio.Fields.Noise;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Relief;

/// <summary>Which carve a <see cref="CarveSpec"/> cuts.</summary>
public enum CarveOp
{
    /// <summary>A passage along a line, its floor level between its mouths.</summary>
    Tunnel,

    /// <summary>A hall under an area, domed.</summary>
    Chamber,

    /// <summary>A well from a floor up to the sky, with a ladder.</summary>
    Shaft,
}

/// <summary>What a Tunnel's passage is cut with.</summary>
public enum CarveBrush
{
    /// <summary>A smooth tube round an axis over the floor.</summary>
    Tube,

    /// <summary>Boulders of air, one every block along the run, each the passage's width with its bottom on the
    /// floor (<see cref="Algorithms.Boulder"/>), so the walls and the roof are lumpy. The brush a Tunnel takes
    /// unless it states another.</summary>
    Boulder,
}

/// <summary>
/// One carve: empty space cut into the built ground, which keeps the relief over it. A number left null takes
/// <see cref="CarveDefaults"/>.
/// </summary>
public sealed record CarveSpec
{
    public CarveOp Op { get; init; } = CarveOp.Tunnel;

    /// <summary>Where it cuts, a Tunnel's line with the floor each of its points states.</summary>
    public IReadOnlyList<MaskArea> Areas { get; init; } = [];

    /// <summary>A Chamber's or a Shaft's floor, as a world y.</summary>
    public double? Floor { get; init; }

    /// <summary>How high a Chamber's dome stands over its floor at its middle.</summary>
    public double? Height { get; init; }

    /// <summary>The fewest blocks of ground a Tunnel keeps as its roof, or else it is cut open to the sky there; the
    /// fewest a Chamber keeps over it.</summary>
    public double? Cover { get; init; }

    /// <summary>How far in from each end a Tunnel is cut open to the sky whatever its roof.</summary>
    public double? Mouth { get; init; }

    /// <summary>How far a Tunnel's floor dips under the straight run between its ends, at the middle.</summary>
    public double? Sag { get; init; }

    /// <summary>How far a Tunnel's line weaves to either side of the drawn one, in blocks: a sum of sine waves of
    /// <see cref="WeaveWaves"/>, fading in over the first and last blocks of the run so each end stays where it
    /// was drawn. Null or 0 weaves none.</summary>
    public double? Weave { get; init; }

    /// <summary>The wavelengths along the run, in blocks, a Tunnel's weave is summed from.</summary>
    public IReadOnlyList<double>? WeaveWaves { get; init; }

    /// <summary>How far a Tunnel's floor rises and falls about its straight run, in blocks, on one wave
    /// <see cref="CarveDefaults.UndulationWave"/> blocks long, fading in from each end as the weave does.</summary>
    public double? Undulation { get; init; }

    /// <summary>The most a Tunnel's floor climbs or falls over one block of its run.</summary>
    public double? MaxClimb { get; init; }

    /// <summary>What a Tunnel's passage is cut with.</summary>
    public CarveBrush Brush { get; init; } = CarveBrush.Boulder;

    /// <summary>Whether a Tunnel's floor lies level over the <see cref="Mouth"/> blocks at each end, at that end's
    /// floor, so a mouth opens onto a flat.</summary>
    public bool LevelMouths { get; init; }

    /// <summary>How much a Tunnel's width breathes along its run, as a share of it.</summary>
    public double? Wander { get; init; }

    /// <summary>How roughened a Chamber's wall is, as a share of its radius.</summary>
    public double? Jag { get; init; }

    /// <summary>Whether a Shaft carries a ladder up one wall.</summary>
    public bool Ladder { get; init; } = true;

    /// <summary>Whether the cave is dressed: floors of gravel and clay, stalactites, ore in the faces.</summary>
    public bool Dress { get; init; } = true;

    public int Seed { get; init; } = 1;
}

/// <summary>What a carve reads where its document states nothing.</summary>
public static class CarveDefaults
{
    public const double Cover = 3;
    public const double Mouth = 4;
    public const double TunnelWander = 0.2;

    /// <summary>How far over a Tunnel's floor its tube's axis runs, as a share of its radius.</summary>
    public const double TunnelLift = 0.45;
    public const double ChamberHeight = 6;
    public const double ChamberJag = 0.15;

    /// <summary>The length of a Tunnel's floor undulation, in blocks.</summary>
    public const double UndulationWave = 17;

    /// <summary>Where a Tunnel's weave and undulation start to fade in from an end, and where they are whole, in
    /// blocks of run.</summary>
    public const double FadeFrom = 3, FadeTo = 11;

    /// <summary>The step along a Tunnel's run its weave and floor are sampled at, in blocks.</summary>
    public const double RunStep = 0.5;

    /// <summary>How far under the lowest ground of its area a Shaft with no floor stated reaches.</summary>
    public const double ShaftDepth = 16;
}

/// <summary>The cells one carve empties and the ladder it hangs.</summary>
/// <param name="Air">Every block it empties, as (x, y, z).</param>
/// <param name="Ladders">Every ladder block, as (x, y, z) and the block data that turns it to its wall.</param>
public sealed record CarveCut(IReadOnlyList<(int X, int Y, int Z)> Air, IReadOnlyList<(int X, int Y, int Z, int Data)> Ladders);

/// <summary>
/// Where a carve cuts, over a ground it reads the surface of. <c>groundTop(x, z)</c> answers the first course of
/// air over the ground at a column, or null where there is none; a carve never cuts a column with no ground.
/// Noise is read along a Tunnel's run and in a Chamber's drawn frame, so every image of a mask is cut alike.
/// </summary>
public static class Carves
{
    /// <summary>A ladder's data facing north, hung on the wall to its south.</summary>
    private const int LadderFacingNorth = 2;

    public static CarveCut Cut(CarveSpec spec, Func<int, int, int?> groundTop)
    {
        var air = new HashSet<(int X, int Y, int Z)>();
        var ladders = new List<(int X, int Y, int Z, int Data)>();
        foreach (var area in spec.Areas)
        {
            switch (spec.Op)
            {
                case CarveOp.Tunnel when area.Kind == ShapeKind.Line:
                    Tunnel(spec, area, groundTop, air);
                    break;
                case CarveOp.Chamber when area is { Kind: ShapeKind.Area, IsBoard: false }:
                    Chamber(spec, area, groundTop, air);
                    break;
                case CarveOp.Shaft when area is { Kind: ShapeKind.Area, IsBoard: false }:
                    Shaft(spec, area, groundTop, air, ladders);
                    break;
            }
        }
        return new CarveCut([.. air.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ThenBy(cell => cell.Z)], ladders);
    }

    private static void Tunnel(CarveSpec spec, MaskArea drawn, Func<int, int, int?> groundTop, HashSet<(int X, int Y, int Z)> air)
    {
        var line = drawn.Line!;
        double length = drawn.Length, radius = drawn.Scale;
        if (length <= 0) return;

        double? Standing(double[] end) => end is [_, _, var floor, ..] ? floor : groundTop((int)Math.Floor(end[0]), (int)Math.Floor(end[1]));
        var (first, last) = (Standing(line.Points[0]), Standing(line.Points[^1]));
        if ((first ?? last) is not { } either) return;
        var floors = Shape.Line([[.. line.Points[0][..2], first ?? either], .. line.Points.Skip(1).SkipLast(1),
                                 [.. line.Points[^1][..2], last ?? either]], radius);

        double sag = spec.Sag ?? 0, mouth = spec.Mouth ?? CarveDefaults.Mouth;
        double cover = spec.Cover ?? CarveDefaults.Cover, wander = spec.Wander ?? CarveDefaults.TunnelWander;
        floors = Profile(spec, floors, length, mouth);
        var path = Woven(spec, drawn.Smoothed(1), length);
        if (spec.Brush == CarveBrush.Boulder)
        {
            Boulders(spec, drawn, path, floors, length, radius, groundTop, air);
            return;
        }
        var widest = radius * (1 + Math.Abs(wander));
        var (minX, minZ, maxX, maxZ) = path.Bounds!.Value;
        for (var x = (int)Math.Floor(minX - widest); x <= (int)Math.Ceiling(maxX + widest); x++)
            for (var z = (int)Math.Floor(minZ - widest); z <= (int)Math.Ceiling(maxZ + widest); z++)
            {
                if (groundTop(x, z) is not { } top) continue;
                var fix = path.Fix(x + 0.5, z + 0.5);
                if (fix.Distance > widest) continue;
                var along = fix.Arc / Math.Max(path.Length, 1e-9) * length;
                var breathing = radius * (1 + wander * ValueNoise.Fractal(along, 0.5, 9, 2, spec.Seed));
                if (fix.Distance > breathing) continue;
                var floor = Math.Round(floors.HeightAlong(along)!.Value - sag * Math.Sin(Math.PI * along / length));
                var axis = floor + CarveDefaults.TunnelLift * breathing;
                var reach = Math.Sqrt(breathing * breathing - fix.Distance * fix.Distance);
                var crown = (int)Math.Ceiling(axis + reach) - 1;
                var cutting = along < mouth || along > length - mouth || crown >= top - cover;
                for (var y = (int)floor; y < top; y++)
                {
                    var rise = y + 0.5 - axis;
                    if (!cutting && rise > 0 && rise * rise + fix.Distance * fix.Distance > breathing * breathing) break;
                    air.Add((x, y, z));
                }
            }
    }

    private static void Boulders(CarveSpec spec, MaskArea area, MaskArea path, Shape floors, double length, double radius,
                                  Func<int, int, int?> groundTop, HashSet<(int X, int Y, int Z)> air)
    {
        double mouth = spec.Mouth ?? CarveDefaults.Mouth, cover = spec.Cover ?? CarveDefaults.Cover;
        var wander = spec.Wander ?? CarveDefaults.TunnelWander;
        var sample = 0;
        for (var along = 0.0; along <= length; along += 1, sample++)
        {
            var (centreX, centreZ) = path.Line!.PointAlong(along / Math.Max(length, 1e-9) * path.Length);
            var size = 2 * radius * (1 + wander * ValueNoise.Fractal(along, 0.5, 9, 2, spec.Seed));
            var floor = Math.Round(floors.HeightAlong(along)!.Value);
            var half = size / 2;
            int originX = (int)Math.Floor(centreX), originZ = (int)Math.Floor(centreZ);
            var (drawnX, drawnZ, turn) = area.ToDrawn(centreX, centreZ);
            int drawnOriginX = (int)Math.Floor(drawnX), drawnOriginZ = (int)Math.Floor(drawnZ);
            var originY = (int)Math.Round(floor + half - 0.5);
            var body = Boulder.Body(size, (uint)(spec.Seed * 7919 + sample), (0, 0));
            var crown = originY + body.Max(cell => cell.Y);
            var open = along < mouth || along > length - mouth
                       || groundTop(originX, originZ) is { } middle && crown >= middle - cover;
            var lowest = new Dictionary<(int X, int Z), int>();
            foreach (var (x, y, z) in body)
            {
                var (imageX, imageZ) = area.FromDrawn(drawnOriginX + x + 0.5, drawnOriginZ + z + 0.5, turn);
                var (atX, atY, atZ) = ((int)Math.Floor(imageX), originY + y, (int)Math.Floor(imageZ));
                if (atY < floor || groundTop(atX, atZ) is not { } top || atY >= top) continue;
                air.Add((atX, atY, atZ));
                lowest[(atX, atZ)] = lowest.TryGetValue((atX, atZ), out var low) ? Math.Min(low, atY) : atY;
            }
            if (!open) continue;
            foreach (var ((x, z), low) in lowest)
                for (var y = low; y < groundTop(x, z); y++) air.Add((x, y, z));
        }
    }

    private static Shape Profile(CarveSpec spec, Shape floors, double length, double mouth)
    {
        var run = Run(length);
        var floor = new double[run.Length];
        var phase = Phase(spec.Seed, 0);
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
                       + (spec.Undulation ?? 0) * Math.Sin(2 * Math.PI * along / CarveDefaults.UndulationWave + phase) * Fade(along, length);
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

    private static MaskArea Woven(CarveSpec spec, MaskArea path, double length)
    {
        if (spec.Weave is not { } weave || weave == 0 || spec.WeaveWaves is not { Count: > 0 } waves || path.Length <= 0) return path;
        var (line, points) = (path.Line!, new List<double[]>());
        foreach (var along in Run(length))
        {
            var share = along / Math.Max(length, 1e-9) * path.Length;
            var (x, z) = line.PointAlong(share);
            var ahead = line.PointAlong(Math.Min(share + CarveDefaults.RunStep, path.Length));
            var behind = line.PointAlong(Math.Max(share - CarveDefaults.RunStep, 0));
            double tangentX = ahead.X - behind.X, tangentZ = ahead.Z - behind.Z;
            var norm = Math.Max(double.Hypot(tangentX, tangentZ), 1e-9);
            var offset = 0.0;
            for (var wave = 0; wave < waves.Count; wave++)
                offset += Math.Sin(2 * Math.PI * along / waves[wave] + Phase(spec.Seed, wave + 1));
            offset = weave * offset / waves.Count * Fade(along, length);
            points.Add([x - tangentZ / norm * offset, z + tangentX / norm * offset]);
        }
        return MaskArea.Of(Shape.Line(points, path.Scale));
    }

    /// <summary>How whole a Tunnel's weave and undulation are at a point of its run: nothing within
    /// <see cref="CarveDefaults.FadeFrom"/> of an end, all of it past <see cref="CarveDefaults.FadeTo"/>, smoothly
    /// between.</summary>
    private static double Fade(double along, double length)
    {
        static double Ramp(double distance)
        {
            var share = Math.Clamp((distance - CarveDefaults.FadeFrom) / (CarveDefaults.FadeTo - CarveDefaults.FadeFrom), 0, 1);
            return share * share * (3 - 2 * share);
        }
        return Math.Min(Ramp(along), Ramp(length - along));
    }

    /// <summary>A wave's phase, fixed by the carve's seed so every image of it is cut alike.</summary>
    private static double Phase(int seed, int wave)
    {
        var hashed = Math.Sin(seed * 12.9898 + wave * 78.233) * 43758.5453;
        return 2 * Math.PI * (hashed - Math.Floor(hashed));
    }

    private static void Chamber(CarveSpec spec, MaskArea area, Func<int, int, int?> groundTop,
                                HashSet<(int X, int Y, int Z)> air)
    {
        double height = Math.Max(1, spec.Height ?? CarveDefaults.ChamberHeight), cover = spec.Cover ?? CarveDefaults.Cover;
        var jag = spec.Jag ?? CarveDefaults.ChamberJag;
        var inside = Inside(area, groundTop);
        if (inside.Count == 0) return;
        var floor = spec.Floor ?? inside.Min(cell => cell.Top) - height - cover;
        foreach (var (x, z, top) in inside)
        {
            var (drawnX, drawnZ, _) = area.ToDrawn(x + 0.5, z + 0.5);
            var e = area.E(x + 0.5, z + 0.5) * (1 + jag * ValueNoise.Fractal(drawnX, drawnZ, 5, 2, spec.Seed));
            if (e >= 1) continue;
            var roof = floor + height * Math.Sqrt(1 - e * e);
            for (var y = (int)Math.Round(floor); y < roof && y < top - cover; y++) air.Add((x, y, z));
        }
    }

    private static void Shaft(CarveSpec spec, MaskArea area, Func<int, int, int?> groundTop,
                              HashSet<(int X, int Y, int Z)> air, List<(int X, int Y, int Z, int Data)> ladders)
    {
        var inside = Inside(area, groundTop);
        if (inside.Count == 0) return;
        var floor = (int)Math.Round(spec.Floor ?? inside.Min(cell => cell.Top) - CarveDefaults.ShaftDepth);
        foreach (var (x, z, top) in inside)
            for (var y = floor; y < top; y++) air.Add((x, y, z));
        if (!spec.Ladder) return;
        var (middleX, _) = area.Centre;
        var column = inside.Where(cell => cell.X == (int)Math.Floor(middleX)).DefaultIfEmpty(inside[0])
                           .OrderByDescending(cell => cell.Z).First();
        for (var y = floor; y < column.Top; y++) ladders.Add((column.X, y, column.Z, LadderFacingNorth));
    }

    private static List<(int X, int Z, int Top)> Inside(MaskArea area, Func<int, int, int?> groundTop)
    {
        var cells = new List<(int X, int Z, int Top)>();
        if (area.Bounds is not { } bounds) return cells;
        for (var x = (int)Math.Floor(bounds.MinX); x <= (int)Math.Ceiling(bounds.MaxX); x++)
            for (var z = (int)Math.Floor(bounds.MinZ); z <= (int)Math.Ceiling(bounds.MaxZ); z++)
                if (area.E(x + 0.5, z + 0.5) < 1 && groundTop(x, z) is { } top) cells.Add((x, z, top));
        return cells;
    }
}
