using PgmStudio.Geom;

namespace PgmStudio.Analysis.Suggest;

/// <summary>Which symmetries the island outlines have about the middle of their bounds, each with its confidence.</summary>
public static class SymmetryDetector
{
    /// <summary>An island as the detection reads it.</summary>
    /// <param name="Id">Its number.</param>
    /// <param name="Area">How many columns it holds.</param>
    /// <param name="Exterior">The corners of its outline.</param>
    /// <param name="Bounds">The bounds round it.</param>
    public sealed record Island(int Id, int Area, IReadOnlyList<(double x, double z)> Exterior, Rectangle Bounds)
    {
        /// <summary>The middle of its bounds, on the ground.</summary>
        public Vec3 Middle { get; } = OnGround(Bounds.Centre);
    }

    public sealed record Mode(string Type, bool Detected, double Confidence);
    public sealed record Result(IReadOnlyList<Mode> Modes, double Cx, double Cz);

    private static readonly FoldMode[] Candidates = [.. Enum.GetValues<FoldMode>().Where(mode => mode.Order() > 1)];
    private static readonly Turn[] PairTransforms = [.. Candidates.SelectMany(mode => mode.Turns()).Distinct()];
    private const double GroupIouThreshold = 0.85;

    /// <summary>Detect symmetry from islands (already excluding observer/excluded islands).</summary>
    public static Result Detect(IReadOnlyList<Island> islands)
    {
        if (islands.Count == 0)
            return new Result(Candidates.Select(t => new Mode(t.Word(), false, 0.0)).ToArray(), 0.0, 0.0);

        var centre = OnGround(Rectangle.Around(islands.Select(island => island.Bounds)).Centre);

        var (pairs, counts, totalPairs) = AggregatePairTransforms(islands, centre);
        var ground = Ground(islands);
        var ious = Candidates.ToDictionary(t => t, t => ground.SharedWith(t.Turns()[0], centre.X, centre.Z));

        var modes = new List<Mode>();
        foreach (var symType in Candidates)
        {
            var iou = ious[symType];
            double pairSupport;
            if (symType == FoldMode.Rot90)
            {
                if (counts.GetValueOrDefault(Turn.Clockwise) == 0 || counts.GetValueOrDefault(Turn.Anticlockwise) == 0)
                    pairSupport = 0.0;
                else
                {
                    var compatible = new HashSet<Turn> { Turn.Clockwise, Turn.Anticlockwise };
                    if (ious[FoldMode.Rot180] >= GroupIouThreshold) compatible.Add(Turn.HalfTurn);
                    if (ious[FoldMode.MirrorX] >= GroupIouThreshold && ious[FoldMode.MirrorZ] >= GroupIouThreshold)
                    { compatible.Add(Turn.FlipX); compatible.Add(Turn.FlipZ); }
                    var supporting = pairs.Count(p => p.Transforms.Any(compatible.Contains));
                    pairSupport = totalPairs > 0 ? (double)supporting / totalPairs : 0.0;
                }
            }
            else
            {
                var (sup, tot) = GeometricPairSupport(islands, symType.Turns()[0], centre);
                pairSupport = tot > 0 ? (double)sup / tot : 0.0;
            }

            var confidence = totalPairs > 0 ? 0.4 * pairSupport + 0.6 * iou : iou;
            confidence = Math.Round(confidence, 3, MidpointRounding.ToEven);
            modes.Add(new Mode(symType.Word(), confidence >= 0.60, confidence));
        }

        return new Result(modes, centre.X, centre.Z);
    }

    // ── pairing ──────────────────────────────────────────────────────────────────
    private sealed record PairDetail(int IslandA, int IslandB, int Area, List<Turn> Transforms);

    private static (List<PairDetail> pairs, Dictionary<Turn, int> counts, int total)
        AggregatePairTransforms(IReadOnlyList<Island> islands, Vec3 centre, double tolerance = 3.0)
    {
        var byArea = islands.GroupBy(i => i.Area);
        var canonical = new List<(Island a, Island b)>();
        foreach (var group in byArea)
        {
            var g = group.ToList();
            if (g.Count == 2) canonical.Add((g[0], g[1]));
            else if (g.Count >= 4)
                for (var i = 0; i < g.Count; i++)
                    for (var j = i + 1; j < g.Count; j++)
                        canonical.Add((g[i], g[j]));
        }

        var counts = new Dictionary<Turn, int>();
        var details = new List<PairDetail>();
        foreach (var (a, b) in canonical)
        {
            var transforms = DetectPairTransform(a, b, centre, tolerance);
            foreach (var t in transforms) counts[t] = counts.GetValueOrDefault(t) + 1;
            details.Add(new PairDetail(a.Id, b.Id, a.Area, transforms));
        }
        return (details, counts, canonical.Count);
    }

    private static List<Turn> DetectPairTransform(Island a, Island b, Vec3 centre, double tolerance) =>
        [.. PairTransforms.Where(turn => Image(a, turn, centre).Beside(b.Middle, tolerance))];

    // ── geometric pair support (handles groups of 4+ identical-area islands) ───────
    private static (int supporting, int total) GeometricPairSupport(IReadOnlyList<Island> islands, Turn transform, Vec3 centre, double tolerance = 3.0)
    {
        int supporting = 0, total = 0;
        foreach (var group in islands.GroupBy(i => i.Area))
        {
            var selfSym = new List<Island>();
            var needsPartner = new List<Island>();
            foreach (var isl in group)
            {
                var dist = (Image(isl, transform, centre) - isl.Middle).Length;
                if (dist < tolerance) selfSym.Add(isl); else needsPartner.Add(isl);
            }

            supporting += selfSym.Count;
            total += selfSym.Count;

            var n = needsPartner.Count;
            if (n == 0) continue;
            if (n == 1) { total += 1; continue; }

            total += n / 2;
            if (n % 2 == 1) total += 1;

            var unassigned = Enumerable.Range(0, n).ToList();
            var paired = 0;
            while (unassigned.Count >= 2)
            {
                var i = unassigned[0];
                var image = Image(needsPartner[i], transform, centre);
                int? bestJ = null;
                var bestDist = double.PositiveInfinity;
                foreach (var j in unassigned.Skip(1))
                {
                    var d = (image - needsPartner[j].Middle).Length;
                    if (d < bestDist) { bestDist = d; bestJ = j; }
                }
                unassigned.Remove(i);
                if (bestJ is { } bj && bestDist < tolerance) { unassigned.Remove(bj); paired++; }
            }
            supporting += paired;
        }
        return (supporting, total);
    }

    private static Vec3 Image(Island island, Turn turn, Vec3 centre) => (island.Middle - centre).Turned(turn) + centre;

    private static Vec3 OnGround((double X, double Z) at) => new(at.X, 0, at.Z);

    private static Columns Ground(IReadOnlyList<Island> islands) =>
        Columns.Of(islands.SelectMany(island => Shape.Inside([.. island.Exterior.Select(at => new[] { at.x, at.z })])));
}
