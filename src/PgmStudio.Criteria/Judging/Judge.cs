using PgmStudio.Measures;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Judges any criterion by the subject, the measure and the limits it states.</summary>
public static class Judge
{
    /// <summary>One judgement for each subject measured, met or not; one the space cannot answer for gives none.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="criterion">The criterion asked.</param>
    /// <param name="only">The one piece judged, or null for every one.</param>
    public static IEnumerable<Judgement> Ask(Space space, Criterion criterion, PieceId? only = null) =>
        space.Named(criterion.Subject with { Piece = only })
            .Select(subject => Take(space, criterion, subject) is { } reading ? Held(space, criterion, subject, reading) : null)
            .OfType<Judgement>();

    private static Reading? Take(Space space, Criterion criterion, Subject subject)
    {
        if (MeasureCatalogue.Named.FirstOrDefault(relation => relation.Name == criterion.Reads) is { } relation)
            return relation.Of is { } of ? of(space, subject) : relation.Between!(space, subject, Subject.Each(criterion.Against));
        var kind = MeasureCatalogue.All.First(kind => $"{kind.Measure} {kind.Kind}" == criterion.Reads);
        return kind.Read!(space, subject, criterion.Against!, criterion.Limits[0].Reach);
    }

    private static Judgement Held(Space space, Criterion criterion, Subject subject, Reading reading)
    {
        var broken = reading.Value is { } value ? criterion.Limits.FirstOrDefault(limit => limit.Outside(value) > 0) : null;
        if (reading.Holds && broken is null) return criterion.Judged(subject, true, []);
        return criterion.Judged(subject, false, reading.Where ?? Own(space, subject), broken is null ? reading.Says : $"{reading.Says}, {broken.Words}") with
        {
            Against = reading.Against, Measured = reading.Value, Edit = Clearing.Move(space, criterion, subject),
        };
    }

    private static IReadOnlyList<(int X, int Y, int Z)> Own(Space space, Subject subject) =>
        [.. subject.BlocksIn(space.Record).SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))];
}
