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
        MeasureCatalogue.Taking(criterion.Reads) is not { } take ? []
        : space.Named(criterion.Subject with { Piece = only }).SelectMany(subject => Settled(
            take(space, subject, criterion.Against, criterion.Limits.FirstOrDefault()?.Broken ?? 0) is not { } readings ? []
            : readings.Select(reading => Held(space, criterion, subject, reading)).DefaultIfEmpty(criterion.Judged(subject, true, []))));

    private static IEnumerable<Judgement> Settled(IEnumerable<Judgement> judged)
    {
        var all = judged.ToList();
        var failed = all.Where(judgement => !judgement.Met).ToList();
        return failed.Count > 0 ? failed : all.DistinctBy(judgement => judgement.Subject);
    }

    private static Judgement Held(Space space, Criterion criterion, Subject asked, Reading reading)
    {
        var subject = reading.Subject ?? asked;
        var broken = reading.Value is { } value ? criterion.Limits.FirstOrDefault(limit => limit.Outside(value) > 0) : null;
        if (reading.Holds && broken is null) return criterion.Judged(subject, true, []);
        return criterion.Judged(subject, false, reading.Where ?? Own(space, subject), broken is null ? reading.Says : $"{reading.Says}, {broken.Words}") with
        {
            Against = reading.Against, Measured = reading.Value, Step = reading.Step, Edit = Clearing.Move(space, criterion, subject),
        };
    }

    private static IReadOnlyList<(int X, int Y, int Z)> Own(Space space, Subject subject) =>
        [.. subject.BlocksIn(space.Record).SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))];
}
