using PgmStudio.Build.Builder;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Movement;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Scan;

/// <summary>A built world's columns read against what the studio laid: the layer of each run, and the runs a
/// walk stands on once the props, the floating things and the passed blocks are taken out.</summary>
public static class LaidColumns
{
    private static readonly BlockGroup Water = BlockGroups.Named(BlockGroups.Water)!, Lava = BlockGroups.Named(BlockGroups.Lava)!;

    /// <summary>Every column holding a solid block, each run with the layer that drew it: the layer of the
    /// segment whose <c>[YFloor, YTop)</c> holds the run's lowest block, or null for a run beginning outside
    /// every segment — a structure or a prop standing on the terrain rather than being it.
    ///
    /// <para>A run is attributed by where it <b>starts</b>: the painter writes several runs inside one segment —
    /// a stone core and the bands over it — and every one of them begins inside the segment that made the
    /// ground. A segment is half-open in Y, so a run starting exactly at one's top starts above it: a
    /// sculpture's lowest course sits at the top of the ground it was seated on, and an inclusive bound hands
    /// every thing's feet to the terrain under them.</para></summary>
    public static IEnumerable<(int X, int Z, IReadOnlyList<(ColumnRun Run, string? Layer)> Runs)> Attributed(
        VoxelWorld world, IReadOnlyList<ColumnSegment>? segments, BlockCuboid? within = null)
    {
        var spans = new Dictionary<(int X, int Z), List<ColumnSegment>>();
        foreach (var segment in segments ?? [])
        {
            if (!spans.TryGetValue(segment.Cell, out var here)) spans[segment.Cell] = here = [];
            here.Add(segment);
        }

        foreach (var (x, z, runs) in WorldColumns.Of(world, within))
        {
            var here = spans.GetValueOrDefault((x, z));
            var attributed = new (ColumnRun Run, string? Layer)[runs.Count];
            for (var index = 0; index < runs.Count; index++)
            {
                var run = runs[index];
                string? layer = null;
                foreach (var span in here ?? [])
                    if (span.YFloor <= run.YBottom && run.YBottom < span.YTop) { layer = span.Layer; break; }
                attributed[index] = (run, layer);
            }
            yield return (x, z, attributed);
        }
    }

    /// <summary>Every block that a sketch layer laid and no thing, or null where the layers are not known.</summary>
    public static IReadOnlySet<(int X, int Y, int Z)>? Ground(BuiltWorld built)
    {
        if (built.Columns is null) return null;
        var ground = new HashSet<(int X, int Y, int Z)>();
        foreach (var (x, z, runs) in Attributed(built.World, built.Columns))
            foreach (var (run, layer) in runs)
            {
                if (layer is null || built.ThingLayers?.Contains(layer) == true) continue;
                for (var y = run.YBottom; y <= run.YTopCourse; y++) ground.Add((x, y, z));
            }
        return ground;
    }

    /// <summary>Every solid run of a built world, split for a walk into ground, prop volume, water columns and lifts.</summary>
    public static (List<(int X, int Z, int YFloor, int YTopCourse)> Ground, List<(int X, int Z, int YFloor, int YTopCourse)> Props,
        HashSet<(int X, int Z)> Water, List<(int X, int Z, WalkLift Lift)> Lifts)
        ForWalk(VoxelWorld world, WorldProvenance provenance, IReadOnlyList<ColumnSegment> terrain,
                IReadOnlySet<BlockPlace>? passed = null)
    {
        var passedAt = (passed ?? new HashSet<BlockPlace>())
            .GroupBy(block => block.Column)
            .ToDictionary(group => group.Key, group => group.Select(block => block.Y).ToHashSet());
        var laid = terrain.GroupBy(segment => segment.Cell)
            .ToDictionary(group => group.Key, group => group.Select(segment => (segment.YFloor, segment.YTop)).ToList());
        var ground = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        var props = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        var water = new HashSet<(int X, int Z)>();
        var lifts = new List<(int X, int Z, WalkLift Lift)>();
        var over = HeightDifference.Floating(provenance, blocks: 1);
        var topOnGround = HeightDifference.TopOnGround(provenance, PieceKinds.Snow);
        foreach (var (x, z, read) in WorldColumns.Of(world))
        {
            foreach (var run in read)
                if (Lift(run) is { } lift) lifts.Add((x, z, lift));
            var runs = read.Where(run => !Blocks.Is(run.BlockId, BlockTag.Passed)).ToList();
            if (passedAt.TryGetValue((x, z), out var through)) runs = Without(runs, through);
            if (over.TryGetValue((x, z), out var raised))
                foreach (var span in raised.Runs()) runs = OutOfTheSky(runs, span, x, z, props);
            if (runs.Count == 0) continue;
            if (Water.Holds(runs[0].BlockId, runs[0].BlockData)) water.Add((x, z));
            if (topOnGround(x, z) is not { Piece.Kind: PieceKinds.Tree or PieceKinds.Boulder })
            {
                foreach (var run in runs) (Lava.Holds(run.BlockId, run.BlockData) ? props : ground).Add((x, z, run.YBottom, run.YTopCourse));
                continue;
            }
            var spans = laid.GetValueOrDefault((x, z)) ?? [];
            foreach (var run in runs)
            {
                if (Lava.Holds(run.BlockId, run.BlockData)) { props.Add((x, z, run.YBottom, run.YTopCourse)); continue; }
                // Walk the run bottom up, cutting it wherever it passes between the terrain and the prop.
                var start = run.YBottom;
                var inTerrain = Laid(spans, start);
                for (var y = run.YBottom + 1; y <= run.YTopCourse + 1; y++)
                {
                    var here = y <= run.YTopCourse && Laid(spans, y);
                    if (y <= run.YTopCourse && here == inTerrain) continue;
                    (inTerrain ? ground : props).Add((x, z, start, y - 1));
                    (start, inTerrain) = (y, here);
                }
            }
        }
        return (ground, props, water, lifts);

        static WalkLift? Lift(ColumnRun run) =>
            Blocks.Is(run.BlockId, BlockTag.Climbable) ? WalkLift.Climbed(run.YBottom, run.YTopCourse)
            : Water.Holds(run.BlockId, run.BlockData) ? WalkLift.Swum(run.YBottom, run.YTopCourse)
            : null;

        // The runs with the passed courses taken out, a run cut in two where one passes through its middle.
        static List<ColumnRun> Without(List<ColumnRun> runs, HashSet<int> courses)
        {
            var kept = new List<ColumnRun>(runs.Count);
            foreach (var run in runs)
            {
                var top = run.YTopCourse;
                for (var y = run.YTopCourse; y >= run.YBottom - 1; y--)
                {
                    if (y >= run.YBottom && !courses.Contains(y)) continue;
                    if (top > y) kept.Add(run with { YTopCourse = top, YBottom = y + 1 });
                    top = y - 1;
                }
            }
            return kept;
        }

        static List<ColumnRun> OutOfTheSky(List<ColumnRun> runs, (int Floor, int TopCourse) over, int x, int z,
                                           List<(int X, int Z, int YFloor, int YTopCourse)> props)
        {
            var kept = new List<ColumnRun>(runs.Count);
            foreach (var run in runs)
            {
                if (run.YBottom > over.TopCourse || run.YTopCourse < over.Floor) { kept.Add(run); continue; }
                if (run.YTopCourse > over.TopCourse) kept.Add(run with { YBottom = over.TopCourse + 1 });
                props.Add((x, z, Math.Max(run.YBottom, over.Floor), Math.Min(run.YTopCourse, over.TopCourse)));
                if (run.YBottom < over.Floor) kept.Add(run with { YTopCourse = over.Floor - 1 });
            }
            return kept;
        }

        // The bedrock course a grounded column rests on is terrain as much as the stone over it.
        static bool Laid(List<(int YFloor, int YTop)> spans, int y) =>
            (y == 0 && spans.Count > 0) || spans.Any(span => span.YFloor <= y && y < span.YTop);
    }
}
