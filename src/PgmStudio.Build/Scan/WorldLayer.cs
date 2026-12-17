using PgmStudio.Build.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Scan;

/// <summary>
/// One layer of a built world, as a world of its own: the blocks a named sketch layer laid down, and
/// everything standing on them up to whatever the next layer starts at.
///
/// <para>The reads that project a column to one cell — top-down, heightmap, surface, structures — draw the
/// highest thing in it, so on a stacked board they draw the topmost layer and nothing else. <c>ymax</c> is
/// the only cut they had, and a single height separates two layers only where the upper one happens to be
/// flat: on <c>opus5-mineshaft</c> the deck roofs all 6,400 cells and the gallery under it is reachable at
/// <c>ymax=19</c> because that deck is level, which is a property of that board rather than of stacking.</para>
///
/// <para><b>A layer's view is its own span plus what stands on it.</b> Keeping only the span would drop the
/// houses, the trees and the goal markers — which is most of what a picture of a layer is for — so the
/// window runs from the layer's floor up to the block below the next layer's floor in that same column, and
/// to the world ceiling for the topmost. A column the layer never drew contributes nothing, which is what
/// makes a gallery under a deck read as the gallery's own footprint rather than as the whole board.</para>
///
/// <para><b>The provenance record is narrowed with the world.</b> A claim is recorded per column and carries
/// no course, so it describes that column's <em>topmost</em> block: left alone under a narrowed read it
/// paints the layer over it — a house onto a cellar floor, a tree into a tunnel. What replaces it is what
/// the spans already say about the course this view actually shows: at or below the layer's own top the
/// block is the rasterizer's terrain and reads <see cref="ProvenancePass.Ground"/>, above it something is
/// standing on the layer and the recorded claim is kept only where this view shows the column's own top.
/// A claim that describes neither is dropped, so the render falls back to the material estimate and its
/// legend says so rather than attributing a course nothing recorded.</para>
/// </summary>
public static class WorldLayer
{
    /// <summary>One layer as a read of it sees it: the narrowed world, the provenance record that describes
    /// the courses it shows, and the layer's own ground — per column the first course above the last one the
    /// layer drew, in the count <c>BuiltWorld.Surface</c> keeps, so a height or a step on that layer is read
    /// against the layer rather than the board. Null where the world was not narrowed.</summary>
    public sealed record View(VoxelWorld World, WorldProvenance Provenance,
        IReadOnlyDictionary<(int X, int Z), int>? Ground);

    /// <summary>The world narrowed to one layer's view, or the world itself where the layer is not named.
    /// Null where the spans carry no such layer — the caller's cue to refuse by naming the ones they do.
    /// </summary>
    /// <param name="world">The built world.</param>
    /// <param name="columns">The rasterizer's spans, which carry the layer that drew each.</param>
    /// <param name="layer">The layer id to keep. Null or empty answers <paramref name="world"/> unchanged.</param>
    /// <param name="provenance">The record the build kept, narrowed with the world.</param>
    public static View? Of(VoxelWorld world, IReadOnlyList<ColumnSegment>? columns, string? layer,
        WorldProvenance provenance)
    {
        if (layer is not { Length: > 0 }) return new View(world, provenance, null);
        if (columns is null || !columns.Any(segment => segment.Layer == layer)) return null;

        // Per column: where this layer starts, and where the next one up does. Both are read off the spans
        // rather than off the world, because the world no longer knows which slab any of its blocks came from.
        // A span is half-open — `[YFloor, YTop)` — so the layer above starts *at* this one's YTop and the
        // last course this layer drew is YTop - 1. `Drawn` is that course: at or below it a block is the
        // rasterizer's terrain, above it something is standing on the layer.
        var window = new Dictionary<(int X, int Z), (int Floor, int Ceiling, int Drawn)>();
        foreach (var group in columns.GroupBy(segment => segment.Cell))
        {
            var ordered = group.OrderBy(segment => segment.YFloor).ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].Layer != layer) continue;
                var above = ordered.Skip(i + 1).Select(segment => segment.YFloor)
                                   .Where(floor => floor >= ordered[i].YTop)
                                   .DefaultIfEmpty(VoxelWorld.MaxHeight).Min();
                window[group.Key] = (ordered[i].YFloor, above - 1, ordered[i].YTop - 1);
                break;
            }
        }

        var cut = new VoxelWorld();
        foreach (var (x, z, runs) in WorldColumns.Of(world))
        {
            if (!window.TryGetValue((x, z), out var keep)) continue;
            foreach (var run in runs)
                for (var y = Math.Max(run.YBottom, keep.Floor); y <= Math.Min(run.YTopCourse, keep.Ceiling); y++)
                    cut.SetBlock(x, y, z, run.BlockId, run.BlockData);
        }
        var tops = WorldColumns.Tops(cut);
        var ground = window.Where(entry => tops.ContainsKey(entry.Key))
            .ToDictionary(entry => entry.Key, entry => Math.Min(entry.Value.Drawn, tops[entry.Key]) + 1);
        return new View(cut, Narrow(provenance, cut, world, window), ground);
    }

    /// <summary>The record as this view's read of it: the claim kept where the view still shows the
    /// column's own top, <see cref="ProvenancePass.Ground"/> where the course shown is inside the layer's
    /// own drawn span, and nothing where it is neither. What floats over a column inside the window is kept.</summary>
    private static WorldProvenance Narrow(WorldProvenance provenance, VoxelWorld cut, VoxelWorld world,
        IReadOnlyDictionary<(int X, int Z), (int Floor, int Ceiling, int Drawn)> window)
    {
        var whole = WorldColumns.Tops(world);
        var narrowed = new WorldProvenance();
        var clear = HeightDifference.AtLeast(provenance, 1);
        var topOnGround = HeightDifference.TopOnGround(provenance);
        foreach (var (x, z, runs) in WorldColumns.Of(cut))
        {
            var top = runs[0].YTopCourse;
            if (whole.TryGetValue((x, z), out var over) && top == over)
            {
                if (topOnGround(x, z) is { Courses: { } courses } claim)
                    narrowed.Claim([(x, z)], new Dictionary<(int X, int Z), CourseSet> { [(x, z)] = courses }, claim.Pass, claim.Owner, claim.Part);
            }
            else if (window.TryGetValue((x, z), out var keep) && top <= keep.Drawn)
            {
                narrowed.Claim([(x, z)], new Dictionary<(int X, int Z), CourseSet> { [(x, z)] = CourseSet.Span(top, top) }, ProvenancePass.Ground, null);
            }
        }
        foreach (var (cell, claim) in provenance.Every)
            if (claim is { Owner: { } owner, Courses: { } courses, Span: { } span } && clear.Contains(owner)
                && window.TryGetValue(cell, out var keep) && span.Floor <= keep.Ceiling && span.TopCourse >= keep.Floor)
                narrowed.Claim([cell], new Dictionary<(int X, int Z), CourseSet> { [cell] = courses }, claim.Pass, owner, claim.Part);
        return narrowed;
    }

    /// <summary>The layer ids a board's spans carry, in the order the stack holds them — for the refusal that
    /// names what a caller could have asked for.</summary>
    public static IReadOnlyList<string> Names(IReadOnlyList<ColumnSegment>? columns)
        => [.. (columns ?? []).Select(segment => segment.Layer).Distinct()];
}
