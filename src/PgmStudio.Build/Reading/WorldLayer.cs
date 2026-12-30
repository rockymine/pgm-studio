using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>One sketch layer of a built world as its own world, with everything standing on it.</summary>
public static class WorldLayer
{
    /// <summary>One layer as a read of it sees it: the narrowed world, the provenance record that describes
    /// the courses it shows, and the layer's own ground — per column the first course above the last one the
    /// layer drew, in the count <c>BuiltWorld.Surface</c> keeps, so a height or a step on that layer is read
    /// against the layer rather than the board. Null where the world was not narrowed.</summary>
    public sealed record View(VoxelWorld World, WorldProvenance Provenance,
        IReadOnlyDictionary<Column, int>? Ground);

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
        var window = new Dictionary<Column, (int Floor, int Ceiling, int Drawn)>();
        foreach (var group in columns.GroupBy(segment => segment.Cell))
        {
            var ordered = group.OrderBy(segment => segment.YFloor).ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].Layer != layer) continue;
                var above = ordered.Skip(i + 1).Select(segment => segment.YFloor)
                                   .Where(floor => floor >= ordered[i].YTop)
                                   .DefaultIfEmpty(VoxelWorld.MaxHeight).Min();
                window[group.Key] = (ordered[i].YFloor, above - 1, ordered[i].LastY);
                break;
            }
        }

        var cut = world.Cut(window.Select(column => (column.Key, CourseSet.Span(column.Value.Floor, column.Value.Ceiling))));
        var tops = WorldColumns.Tops(cut);
        var ground = window.Where(entry => tops.ContainsKey(entry.Key))
            .ToDictionary(entry => entry.Key, entry => Math.Min(entry.Value.Drawn, tops[entry.Key]) + 1);
        return new View(cut, Narrow(provenance, cut, world, window), ground);
    }

    private static WorldProvenance Narrow(WorldProvenance provenance, VoxelWorld cut, VoxelWorld world,
        IReadOnlyDictionary<Column, (int Floor, int Ceiling, int Drawn)> window)
    {
        var whole = WorldColumns.Tops(world);
        var clear = HeightDifference.AtLeast(provenance, 1);
        var topOnGround = HeightDifference.TopOnGround(provenance);
        var kept = new Dictionary<Column, CourseSet>();
        void Keep(Column cell, CourseSet courses) => kept[cell] = kept.GetValueOrDefault(cell).Union(courses);
        foreach (var (x, z, runs) in WorldColumns.Of(cut))
        {
            var top = runs[0].YTopCourse;
            if (whole.TryGetValue((x, z), out var over) && top == over)
            {
                if (topOnGround(x, z) is { } standing) Keep((x, z), standing.Courses);
            }
            else if (window.TryGetValue((x, z), out var keep) && top <= keep.Drawn) Keep((x, z), CourseSet.Span(top, top));
        }
        foreach (var (cell, (piece, courses, _)) in provenance.Every)
            if (clear.Contains(piece) && window.TryGetValue(cell, out var keep)
                && courses.Lowest <= keep.Ceiling && courses.Highest >= keep.Floor)
                Keep(cell, courses);
        return provenance.Keeping(kept);
    }

    /// <summary>The layer ids a board's spans carry, in the order the stack holds them — for the refusal that
    /// names what a caller could have asked for.</summary>
    public static IReadOnlyList<string> Names(IReadOnlyList<ColumnSegment>? columns)
        => [.. (columns ?? []).Select(segment => segment.Layer).Distinct()];
}
