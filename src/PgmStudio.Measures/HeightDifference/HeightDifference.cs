using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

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
                var ground = Highest(stack, lowest, claim => claim.Owner != thing);
                if (ground < 0) continue;
                var height = lowest - ground - 1;
                heights[thing] = heights.TryGetValue(thing, out var known) ? Math.Min(known, height) : height;
            }
        }
        return heights;
    }

    /// <summary>A subject's height difference to the blocks under it in each column of its footprint that has any.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int> Local(WorldProvenance record, Subject subject)
    {
        var heights = new Dictionary<(int X, int Z), int>();
        var own = subject.BlocksIn(record);
        foreach (var (cell, courses) in own)
        {
            var under = Subject.Others(record, cell, own).Intersect(CourseSet.Span(0, courses.Lowest - 1));
            if (!under.IsEmpty) heights[cell] = courses.Lowest - under.Highest - 1;
        }
        return heights;
    }

    /// <summary>For each column beside a subject's footprint, how far the highest other block there lies below the subject's top.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int?> Beside(WorldProvenance record, Subject subject)
    {
        var own = subject.BlocksIn(record);
        var beside = new Dictionary<(int X, int Z), int?>();
        if (own.Count == 0) return beside;
        var top = own.Values.Max(courses => courses.Highest);
        foreach (var (x, z) in own.Keys)
            foreach (var cell in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
            {
                if (own.ContainsKey(cell) || beside.ContainsKey(cell)) continue;
                var under = Subject.Others(record, cell, own).Intersect(CourseSet.Span(0, top));
                beside[cell] = under.IsEmpty ? null : top - under.Highest;
            }
        return beside;
    }

    /// <summary>At each station of a line, the ground <paramref name="reach"/> blocks to its left less the ground as far right.</summary>
    public static IReadOnlyList<int?> Across(WorldProvenance record, IReadOnlyList<(int X, int Z)> line, int reach)
    {
        var across = new List<int?>(line.Count);
        for (var i = 0; i < line.Count; i++)
        {
            var (back, ahead) = (line[Math.Max(0, i - Heading)], line[Math.Min(line.Count - 1, i + Heading)]);
            var (dx, dz) = (ahead.X - back.X, ahead.Z - back.Z);
            var length = Math.Sqrt(dx * dx + dz * dz);
            if (length == 0) { across.Add(null); continue; }
            var left = Side(record, line[i], -dz / length * reach, dx / length * reach);
            var right = Side(record, line[i], dz / length * reach, -dx / length * reach);
            across.Add(left is { } high && right is { } low ? high - low : null);
        }
        return across;
    }

    /// <summary>Along a line, each station's top less the one before: the subject's own top, else the ground's.</summary>
    public static IReadOnlyList<int?> Along(WorldProvenance record, Subject subject, IReadOnlyList<(int X, int Z)> line)
    {
        var own = subject.BlocksIn(record);
        int? Top((int X, int Z) cell) => own.TryGetValue(cell, out var courses) ? courses.Highest + 1 : GroundAt(record, cell.X, cell.Z);
        var along = new List<int?>(line.Count);
        for (var i = 0; i < line.Count; i++)
            along.Add(i > 0 && Top(line[i]) is { } here && Top(line[i - 1]) is { } before ? here - before : null);
        return along;
    }

    private const int Heading = 2;

    private static int? Side(WorldProvenance record, (int X, int Z) cell, double dx, double dz) =>
        new Column(cell.X, cell.Z).Centre is var centre && Column.Holding(centre[0] + dx, centre[1] + dz) is var side
            ? GroundAt(record, side.X, side.Z) : null;

    /// <summary>The first air course over the highest ground course of a column under <paramref name="below"/>, or null.</summary>
    public static int? GroundAt(WorldProvenance record, int x, int z, int below = int.MaxValue) =>
        Highest(record.StackAt(x, z), below, claim => claim.OfTheGround) is >= 0 and var top ? top + 1 : null;

    private static int Highest(IReadOnlyList<ColumnClaim> stack, int below, Func<ColumnClaim, bool> counts)
    {
        var highest = -1;
        foreach (var claim in stack)
            if (counts(claim) && claim.Courses is { } courses)
                foreach (var (floor, top) in courses.Runs())
                    if (floor < below) highest = Math.Max(highest, Math.Min(top, below - 1));
        return highest;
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
