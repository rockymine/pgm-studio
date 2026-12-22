using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>Draws the walk a distance term measured as evidence. Distances between markers are <see cref="Walk"/>'s,
/// in blocks along the ground a player travels.</summary>
internal static class SurfaceNav
{
    /// <summary>Draws a walk shorter than <paramref name="least"/>: its ends, its distance and its route.</summary>
    public static IReadOnlyList<Evidence> RouteEvidence(
        WalkGround ground, (int, int)? first, (int, int)? second, double walkedBlocks, double? least)
    {
        if (first is not { } a || second is not { } b || ground.Stand(a) is not { } from || ground.Stand(b) is not { } to) return [];
        if (Walk.Between(from, to, ground) is not { } walked) return [];
        var path = walked.Cells.Select(cell => (cell.X, cell.Z)).ToList();
        var evidence = new List<Evidence>
        {
            Ev.Marker(EvidenceTags.Offender, a.Item1 + 0.5, a.Item2 + 0.5),
            Ev.Marker(EvidenceTags.Offender, b.Item1 + 0.5, b.Item2 + 0.5),
            Ev.Measure(a.Item1 + 0.5, a.Item2 + 0.5, b.Item1 + 0.5, b.Item2 + 0.5, $"{walkedBlocks:0} < {least:0}"),
        };
        foreach (var (s, e) in Runs(path))
            evidence.Add(Ev.Segment(EvidenceTags.Measure, s.Item1 + 0.5, s.Item2 + 0.5, e.Item1 + 0.5, e.Item2 + 0.5));
        return evidence;
    }

    // Collapse a cell path into its straight runs: one (start, end) segment per change of direction.
    private static IEnumerable<((int, int) Start, (int, int) End)> Runs(List<(int, int)> path)
    {
        var start = 0;
        for (var i = 1; i < path.Count; i++)
        {
            var prevDir = (path[i].Item1 - path[i - 1].Item1, path[i].Item2 - path[i - 1].Item2);
            var runDir = (path[start + 1].Item1 - path[start].Item1, path[start + 1].Item2 - path[start].Item2);
            if (prevDir != runDir) { yield return (path[start], path[i - 1]); start = i - 1; }
        }
        yield return (path[start], path[^1]);
    }
}
