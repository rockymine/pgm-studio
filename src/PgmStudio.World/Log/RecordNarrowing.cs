using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>Narrows a build record to the steps and blocks a question asks for.</summary>
public static class RecordNarrowing
{
    /// <summary>The steps of <paramref name="record"/> cut to what is asked, each keeping its place in the record.</summary>
    /// <param name="record">The build record.</param>
    /// <param name="piece">Which pieces to keep, or null for all.</param>
    /// <param name="did">The <see cref="StepBlocks"/> words to keep, or null.</param>
    /// <param name="box">The volume whose blocks are kept, or null.</param>
    /// <param name="after">How many steps are dropped at the start.</param>
    /// <param name="through">The last step's number, or null for the end.</param>
    /// <returns>The steps cut down, a removed block counted only where one stood.</returns>
    public static IReadOnlyList<BuildStep> Narrow(WorldProvenance record, Func<PieceId, bool>? piece = null,
        IReadOnlySet<string>? did = null, BlockCuboid? box = null, int after = 0, int? through = null)
    {
        var inside = box is { Height: > 0 } within ? CourseSet.Span(within.MinY, within.LastY) : default;
        // Which of a column's courses count: every condition on a block is asked here.
        CourseSet Counts(Column cell, CourseSet courses) =>
            box is not { } volume ? courses : volume.Footprint.Contains(cell) ? courses.Intersect(inside) : default;

        var stood = new Dictionary<Column, CourseSet>();
        var kept = new List<BuildStep>();
        foreach (var step in record.Steps.Take(through ?? record.Steps.Count))
        {
            var removed = Standing(step.Removed, stood);
            foreach (var (cell, courses) in step.Removed.SelectMany(part => part.Columns))
                stood[cell] = stood.GetValueOrDefault(cell).Except(courses);
            foreach (var (cell, courses) in step.Laid.SelectMany(part => part.Columns))
                stood[cell] = stood.GetValueOrDefault(cell).Union(courses);

            if (step.Index < after || piece?.Invoke(step.Piece) == false) continue;
            var cut = step with
            {
                Laid = Asked(did, StepBlocks.Laid) ? Cut(step.Laid, Counts) : [],
                Coloured = Asked(did, StepBlocks.Painted) ? Cut(step.Coloured, Counts) : [],
                Removed = Asked(did, StepBlocks.Removed) ? Cut(removed, Counts) : [],
            };
            if ((did is not null || box is not null) && cut.Laid.Count + cut.Coloured.Count + cut.Removed.Count == 0) continue;
            kept.Add(cut);
        }
        return kept;
    }

    private static bool Asked(IReadOnlySet<string>? did, string word) => did is null || did.Contains(word);

    private static IReadOnlyList<StepPart> Standing(IReadOnlyList<StepPart> removed, Dictionary<Column, CourseSet> stood) =>
        Cut(removed, (cell, courses) => courses.Intersect(stood.GetValueOrDefault(cell)));

    private static IReadOnlyList<StepPart> Cut(IReadOnlyList<StepPart> parts, Func<Column, CourseSet, CourseSet> keep) =>
    [
        .. parts.Select(part => part with
            {
                Columns = part.Columns.Select(column => (column.Key, Courses: keep(column.Key, column.Value)))
                    .Where(column => !column.Courses.IsEmpty).ToDictionary(column => column.Key, column => column.Courses),
            })
            .Where(part => part.Columns.Count > 0),
    ];
}
