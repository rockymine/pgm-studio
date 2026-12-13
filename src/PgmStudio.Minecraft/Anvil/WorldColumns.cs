using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Anvil;

/// <summary>One vertical span of a column that is solid throughout and one material throughout:
/// <paramref name="YTopCourse"/> and <paramref name="YBottom"/> are both inclusive, so a single block has them
/// equal. A run ends where the column turns to air or where the block changes, which is the same boundary
/// twice — what a surface stops at and what a colour changes at.</summary>
public readonly record struct ColumnRun(int YTopCourse, int YBottom, int BlockId, int BlockData);

/// <summary>
/// A built <see cref="VoxelWorld"/> read back per column: everything solid in the world, in the order a column
/// stacks it, with nothing resolved a second time. This is the one read-back of a world held in memory —
/// the 3-D preview meshes it, and the playability reads take their column sets from
/// <see cref="Membership"/> rather than walking the chunks a second time.
///
/// <para>One structure answers three questions a top-only read cannot. A column with air in the middle keeps
/// both of its spans, so a sky bridge over ground reads as two things rather than one; a wall reports its own
/// courses rather than the surface colour smeared down it; and water is a run like any other, so a viewer that
/// stops at the topmost gets an opaque surface without a special case.</para>
///
/// <para>Reading the chunk sections directly rather than through <see cref="VoxelWorld.GetBlock"/> is what
/// makes a whole-board read cheap: one dictionary lookup per column instead of one per block, and a section
/// that was never allocated is skipped as a unit instead of probed sixteen times. It also settles the extent
/// — the allocated chunks <em>are</em> the built world, so nothing has to guess a bounding box or emit empty
/// columns to prove they are empty.</para>
/// </summary>
public static class WorldColumns
{
    /// <summary>Every column holding at least one solid block, top run first. Columns come back in chunk
    /// order and, inside a chunk, in x-then-z order, so the same world reads back the same way twice.
    /// <paramref name="within"/> restricts the read on all three axes; omitted, the whole world is read.</summary>
    public static IEnumerable<(int X, int Z, IReadOnlyList<ColumnRun> Runs)> Of(
        VoxelWorld world, BlockCuboid? within = null)
    {
        // Chunk order is the dictionary's, which is insertion order in practice and nothing in principle;
        // sorting the keys costs one pass over a few hundred entries and buys a reproducible payload.
        var chunks = world.Chunks.OrderBy(entry => entry.Key.Cx).ThenBy(entry => entry.Key.Cz);

        foreach (var ((chunkX, chunkZ), chunk) in chunks)
        {
            for (var localX = 0; localX < 16; localX++)
            for (var localZ = 0; localZ < 16; localZ++)
            {
                var x = (chunkX << 4) | localX;
                var z = (chunkZ << 4) | localZ;
                if (within is { } box && (x < box.MinX || x > box.LastX || z < box.MinZ || z > box.LastZ)) continue;

                var runs = ColumnRuns(chunk, localX, localZ, within);
                if (runs.Count > 0) yield return (x, z, runs);
            }
        }
    }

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

        foreach (var (x, z, runs) in Of(world, within))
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

    /// <summary>The top course of every column holding a solid block — the one number a claim recorded per
    /// column is a claim about, and what a read narrowed to a storey is compared against
    /// (<c>WorldProvenance.WhereTopShows</c>). A projection of <see cref="Of"/>, so a caller that
    /// needs the runs themselves takes that instead of calling both.</summary>
    public static Dictionary<(int X, int Z), int> Tops(VoxelWorld world, BlockCuboid? within = null)
    {
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var (x, z, runs) in Of(world, within)) tops[(x, z)] = runs[0].YTopCourse;
        return tops;
    }

    /// <summary>Two membership sets over a world held in memory: <c>Surface</c> is every column holding a
    /// solid block, <c>Y0</c> every column holding one at Y=0 — the layer PGM's void filter reads, and the
    /// twin of <c>SegmentIndex.Y0Columns</c>. Both are projections of the runs above, so the height is
    /// discarded here and only here; a read that needs it takes <see cref="Of"/> instead.
    ///
    /// <para><c>Surface</c> is not a walkable set and no playability read takes it: standing somewhere asks
    /// for <see cref="PgmStudio.Geom.Walk.Headroom"/> clear blocks over a surface, which a column's mere
    /// membership cannot answer. <c>SegmentIndex.StandingTops</c> is the read that does.</para></summary>
    public static (HashSet<(int X, int Z)> Surface, HashSet<(int X, int Z)> Y0) Membership(VoxelWorld world)
    {
        var surface = new HashSet<(int X, int Z)>();
        var y0 = new HashSet<(int X, int Z)>();
        foreach (var (x, z, runs) in Of(world))
        {
            surface.Add((x, z));
            // Runs come back top first and a whole-world read bottoms out at 0, so a column carries a block
            // at Y=0 exactly when its lowest run reaches that far down.
            if (runs[^1].YBottom == 0) y0.Add((x, z));
        }
        return (surface, y0);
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
        foreach (var (x, z, read) in Of(world))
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

    /// <summary>One column's runs, walked from the top of the world down so the list comes back top first.
    /// A run is carried while the block below matches it and closed by air, by a different block, by a
    /// section that was never allocated, or by the bottom of the read.</summary>
    private static List<ColumnRun> ColumnRuns(VoxelWorld.ChunkData chunk, int localX, int localZ, BlockCuboid? within)
    {
        var minY = within is { } box ? Math.Max(0, box.MinY) : 0;
        var maxY = within is { } clip ? Math.Min(VoxelWorld.MaxHeight - 1, clip.LastY) : VoxelWorld.MaxHeight - 1;

        var runs = new List<ColumnRun>();
        int openTop = 0, openId = 0, openData = 0;
        var open = false;

        void Close(int bottom)
        {
            if (open) runs.Add(new ColumnRun(openTop, bottom, openId, openData));
            open = false;
        }

        for (var sectionY = maxY >> 4; sectionY >= minY >> 4; sectionY--)
        {
            var ids = chunk.Ids[sectionY];
            if (ids is null) { Close(((sectionY + 1) << 4)); continue; }   // a whole section of air
            var data = chunk.Data[sectionY];

            var from = Math.Min(maxY, ((sectionY + 1) << 4) - 1);
            var to = Math.Max(minY, sectionY << 4);
            for (var y = from; y >= to; y--)
            {
                var index = ((y & 15) << 8) | (localZ << 4) | localX;
                int id = ids[index];
                if (id == 0) { Close(y + 1); continue; }

                int value = data?[index] ?? 0;
                if (open && id == openId && value == openData) continue;   // the run carries on down
                Close(y + 1);
                openTop = y; openId = id; openData = value; open = true;
            }
        }

        Close(minY);
        return runs;
    }
}
