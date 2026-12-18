using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What a measure is taken of: every block a thing owns, or only the blocks of one of its parts.</summary>
/// <param name="Thing">The thing measured.</param>
/// <param name="Part">The part measured, or null for the whole thing.</param>
public readonly record struct Subject(StampId Thing, string? Part = null)
{
    /// <summary>The whole of <paramref name="thing"/> as a subject.</summary>
    public static implicit operator Subject(StampId thing) => new(thing);

    /// <summary>The blocks the subject owns, column by column.</summary>
    public IReadOnlyDictionary<(int X, int Z), CourseSet> BlocksIn(WorldProvenance record)
    {
        var owned = record.BlocksOf(Thing);
        if (Part is null) return owned;
        var blocks = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var (cell, courses) in record.PartOf(Thing, Part))
            if (owned.TryGetValue(cell, out var kept) && kept.Intersect(courses) is { IsEmpty: false } held)
                blocks[cell] = held;
        return blocks;
    }

    /// <summary>The blocks of a column owned by anything outside the subject, given the subject's own blocks.</summary>
    public static CourseSet Others(WorldProvenance record, (int X, int Z) cell, IReadOnlyDictionary<(int X, int Z), CourseSet> own)
    {
        var others = default(CourseSet);
        foreach (var claim in record.StackAt(cell.X, cell.Z))
            if (claim.Courses is { } held) others = others.Union(held);
        return others.Except(own.GetValueOrDefault(cell));
    }
}
