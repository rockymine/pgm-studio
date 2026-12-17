using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Tests;

/// <summary>Claims a test states by column and course span, each owned by a named thing.</summary>
internal static class RecordFixtures
{
    /// <summary>The ground shape a test's ground claims name as their owner.</summary>
    public static readonly StampId Ground = new("shape", "ground", 0);

    /// <summary>The house a test's built claims name as their owner.</summary>
    public static readonly StampId Built = new("house", "built", 0);

    /// <summary>The same span of courses at every cell.</summary>
    public static Dictionary<(int X, int Z), CourseSet> Courses(IEnumerable<(int X, int Z)> cells, int floor, int top) =>
        cells.Distinct().ToDictionary(cell => cell, _ => CourseSet.Span(floor, top));

    /// <summary>The courses a step sets, from one floor to top span per column.</summary>
    public static Dictionary<(int X, int Z), CourseSet> Sets(this IEnumerable<KeyValuePair<(int, int), (int, int)>> spans) =>
        spans.ToDictionary(span => span.Key, span => CourseSet.Span(span.Value.Item1, span.Value.Item2));

    /// <summary>Claim each column's ground from course 0 up to under its first air course.</summary>
    public static WorldProvenance Grounded(this WorldProvenance record, IReadOnlyDictionary<(int X, int Z), int> firstAir)
    {
        foreach (var (cell, air) in firstAir) record.Claim(cell.X, cell.Z, 0, air - 1, ProvenancePass.Ground);
        return record;
    }

    /// <summary>Claim courses <paramref name="floor"/> to <paramref name="top"/> of one column.</summary>
    public static void Claim(this WorldProvenance record, int x, int z, int floor, int top, StampId? owner = null) =>
        record.Claim([(x, z)], Courses([(x, z)], floor, top), owner ?? Ground);

    /// <summary>Claim courses <paramref name="floor"/> to <paramref name="top"/> of every column in a set.</summary>
    public static void Claim(this WorldProvenance record, IEnumerable<(int X, int Z)> cells, int floor, int top, StampId? owner = null)
    {
        var courses = Courses(cells, floor, top);
        record.Claim(courses.Keys, courses, owner ?? Ground);
    }

    /// <summary>Claim courses <paramref name="floor"/> to <paramref name="top"/> of every column in an inclusive rectangle.</summary>
    public static void ClaimRect(this WorldProvenance record, int minX, int minZ, int maxX, int maxZ, int floor, int top,
                                 StampId? owner = null) =>
        record.Claim([.. Enumerable.Range(minZ, maxZ - minZ + 1).SelectMany(z => Enumerable.Range(minX, maxX - minX + 1).Select(x => (x, z)))],
                     floor, top, owner);
}
