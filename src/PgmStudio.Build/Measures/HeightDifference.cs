using PgmStudio.World;

namespace PgmStudio.Build.Measures;

/// <summary>The height difference of a thing to the ground: from its lowest block down to the highest block another claim owns under it.</summary>
public static class HeightDifference
{
    /// <summary>Every thing's height difference to the ground under its footprint, the smallest over columns with ground below.</summary>
    public static IReadOnlyDictionary<StampId, int> OfThings(WorldProvenance record)
    {
        var heights = new Dictionary<StampId, int>();
        foreach (var group in record.Every.GroupBy(entry => entry.Cell))
        {
            var stack = record.StackAt(group.Key.X, group.Key.Z);
            foreach (var thing in stack.Where(claim => claim.Owner is not null && !claim.OfTheGround).Select(claim => claim.Owner!.Value).Distinct())
            {
                var lowest = stack.Where(claim => claim.Owner == thing && claim.Courses is { IsEmpty: false })
                    .Select(claim => claim.Courses!.Value.Lowest).DefaultIfEmpty(-1).Min();
                if (lowest < 0) continue;
                var ground = -1;
                foreach (var claim in stack)
                    if (claim.Owner != thing && claim.Courses is { } other)
                        foreach (var (floor, top) in other.Runs())
                            if (floor < lowest) ground = Math.Max(ground, Math.Min(top, lowest - 1));
                if (ground < 0) continue;
                var height = lowest - ground - 1;
                heights[thing] = heights.TryGetValue(thing, out var known) ? Math.Min(known, height) : height;
            }
        }
        return heights;
    }

    /// <summary>Every thing whose height difference to the ground is at least <paramref name="blocks"/>.</summary>
    public static IReadOnlySet<StampId> AtLeast(WorldProvenance record, int blocks) =>
        OfThings(record).Where(entry => entry.Value >= blocks).Select(entry => entry.Key).ToHashSet();

    /// <summary>The claim owning a column's highest course among things standing on the ground, read over <paramref name="record"/>.</summary>
    public static Func<int, int, ColumnClaim?> TopOnGround(WorldProvenance record)
    {
        var clear = AtLeast(record, 1);
        return (x, z) => record.TopAt(x, z, claim => claim.OfTheGround || claim.Owner is not { } owner || !clear.Contains(owner));
    }

    /// <summary>Each column's span claimed by things at least <paramref name="blocks"/> over the ground.</summary>
    public static IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Spans(WorldProvenance record, int blocks)
    {
        var clear = AtLeast(record, blocks);
        var spans = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
        foreach (var (cell, claim) in record.Every)
            if (claim is { OfTheGround: false, Owner: { } owner, Span: { } span } && clear.Contains(owner))
                spans[cell] = spans.TryGetValue(cell, out var held)
                    ? (Math.Min(held.Floor, span.Floor), Math.Max(held.TopCourse, span.TopCourse)) : span;
        return spans;
    }
}
