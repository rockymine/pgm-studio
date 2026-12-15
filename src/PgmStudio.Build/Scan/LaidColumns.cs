using PgmStudio.Minecraft.Movement;
using PgmStudio.World;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Scan;

/// <summary>A built world's columns read against what the studio laid: the layer of each run, and the runs a
/// walk stands on once the props, the floating things and the passed blocks are taken out.</summary>
public static class LaidColumns
{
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

    /// <summary>Every solid run of a built world as a walk takes it, as <c>(x, z, bottom, top)</c> inclusive,
    /// split in two: the <c>Ground</c> a player may stand on, and the <c>Props</c> — the blocks a tree or a
    /// boulder stamped (<see cref="WorldProvenance.PropVolumeAt"/>), which are solid and never stood on. In a
    /// column a prop claimed, a block inside a span the rasterizer laid (<paramref name="terrain"/>) is the
    /// ground it stands in and every other block is the prop's, so a crown hanging past a board's rim is the
    /// prop's all the way down. Lava is taken the way a prop is: nobody stands in it and nothing under it is a
    /// place to stand, where water is ground a player swims — and the third set, <c>Water</c>, is every column
    /// a run of water tops, whatever put it there. A block a player walks through
    /// (<see cref="BlockRoles.WalkedThrough"/>) is in neither set: a ladder, a door or a tuft of grass is the
    /// air a player stands in, not the ground under them. The fourth set, <c>Lifts</c>, is every run a player
    /// moves up and down in: a ladder or a vine (<see cref="BlockRoles.Climbable"/>) and a run of water. The courses
    /// a floating thing holds (<see cref="WorldProvenance.AloftAt"/>) — a cloud — are a prop's too.
    /// <paramref name="passed"/> are blocks a player passes whatever they are made of — a wool room's breakable
    /// door — and are in neither set either.</summary>
    public static (List<(int X, int Z, int YFloor, int YTopCourse)> Ground, List<(int X, int Z, int YFloor, int YTopCourse)> Props,
        HashSet<(int X, int Z)> Water, List<(int X, int Z, WalkLift Lift)> Lifts)
        ForWalk(VoxelWorld world, WorldProvenance provenance, IReadOnlyList<ColumnSegment> terrain,
                IReadOnlySet<(int X, int Y, int Z)>? passed = null)
    {
        var passedAt = (passed ?? new HashSet<(int X, int Y, int Z)>())
            .GroupBy(block => (block.X, block.Z))
            .ToDictionary(group => group.Key, group => group.Select(block => block.Y).ToHashSet());
        var laid = terrain.GroupBy(segment => segment.Cell)
            .ToDictionary(group => group.Key, group => group.Select(segment => (segment.YFloor, segment.YTop)).ToList());
        var ground = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        var props = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        var water = new HashSet<(int X, int Z)>();
        var lifts = new List<(int X, int Z, WalkLift Lift)>();
        foreach (var (x, z, read) in WorldColumns.Of(world))
        {
            foreach (var run in read)
                if (Lift(run) is { } lift) lifts.Add((x, z, lift));
            var runs = read.Where(run => !BlockRoles.WalkedThrough(run.BlockId)).ToList();
            if (passedAt.TryGetValue((x, z), out var through)) runs = Without(runs, through);
            if (provenance.AloftAt(x, z) is { } aloft) runs = OutOfTheSky(runs, aloft, x, z, props);
            if (runs.Count == 0) continue;
            if (runs[0].BlockId is Blocks.Water or Blocks.StationaryWater) water.Add((x, z));
            if (!provenance.PropVolumeAt(x, z))
            {
                foreach (var run in runs) (IsLava(run.BlockId) ? props : ground).Add((x, z, run.YBottom, run.YTopCourse));
                continue;
            }
            var spans = laid.GetValueOrDefault((x, z)) ?? [];
            foreach (var run in runs)
            {
                if (IsLava(run.BlockId)) { props.Add((x, z, run.YBottom, run.YTopCourse)); continue; }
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
            BlockRoles.Climbable.Contains(run.BlockId) ? WalkLift.Climbed(run.YBottom, run.YTopCourse)
            : run.BlockId is Blocks.Water or Blocks.StationaryWater ? WalkLift.Swum(run.YBottom, run.YTopCourse)
            : null;

        static bool IsLava(int blockId) => blockId is Blocks.Lava or Blocks.StationaryLava;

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

        // The courses something floating holds are a prop's, and the runs either side of them are read as
        // the column's own.
        static List<ColumnRun> OutOfTheSky(List<ColumnRun> runs, (int Floor, int TopCourse) aloft, int x, int z,
                                           List<(int X, int Z, int YFloor, int YTopCourse)> props)
        {
            var kept = new List<ColumnRun>(runs.Count);
            foreach (var run in runs)
            {
                if (run.YBottom > aloft.TopCourse || run.YTopCourse < aloft.Floor) { kept.Add(run); continue; }
                if (run.YTopCourse > aloft.TopCourse) kept.Add(run with { YBottom = aloft.TopCourse + 1 });
                props.Add((x, z, Math.Max(run.YBottom, aloft.Floor), Math.Min(run.YTopCourse, aloft.TopCourse)));
                if (run.YBottom < aloft.Floor) kept.Add(run with { YTopCourse = aloft.Floor - 1 });
            }
            return kept;
        }

        // The bedrock course a grounded column rests on is terrain as much as the stone over it.
        static bool Laid(List<(int YFloor, int YTop)> spans, int y) =>
            (y == 0 && spans.Count > 0) || spans.Any(span => span.YFloor <= y && y < span.YTop);
    }
}
