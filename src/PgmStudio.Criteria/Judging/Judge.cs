using System.Globalization;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>Judges any criterion by the subject, the measure and the limits it states.</summary>
public static class Judge
{
    /// <summary>One judgement for each reading, one met for an empty list, and none for null.</summary>
    public static IEnumerable<Judgement> Ask(Space space, Criterion criterion, PieceId? only = null) => Ask(space, criterion, only, found: []);

    /// <summary>The same judgements with neither causes nor suggestions.</summary>
    internal static IEnumerable<Judgement> Plainly(Space space, Criterion criterion, PieceId? only) => Ask(space, criterion, only, found: null);

    private static IEnumerable<Judgement> Ask(Space space, Criterion criterion, PieceId? only, Dictionary<(Subject, PieceId?, int?), IReadOnlyList<DocumentEdit>>? found) =>
        Taking(criterion) is not { } take ? []
        : space.Named(criterion.Subject with { Piece = only }).SelectMany(subject => Settled(Taken(space, criterion, subject, take, found)));

    private static IEnumerable<Judgement> Taken(Space space, Criterion criterion, Subject subject, TakesReading take, Dictionary<(Subject, PieceId?, int?), IReadOnlyList<DocumentEdit>>? found)
    {
        var line = space.Rules?.LastOrDefault(rule => rule.Name == criterion.Name && rule.Covers(space.Record, subject.Piece));
        var held = line is null ? criterion : Ruled(criterion, line);
        if (take(space, subject, held.AgainstOf(subject.Piece?.Kind ?? subject.Word), held.Limits.FirstOrDefault()?.Broken ?? 0) is not { } readings) return [];
        var judged = readings.Select(reading => Held(space, held, subject, reading, found)).DefaultIfEmpty(held.Judged(subject, true, []));
        return line is not { Lifts: true } ? judged : judged.Where(judgement => !judgement.Met).Select(judgement => judgement with { LiftedBy = line.Name });
    }

    /// <summary><paramref name="criterion"/> as <paramref name="rules"/> state it for a kind of piece, or null where they lift it.</summary>
    public static Criterion? ForKind(Criterion criterion, IReadOnlyList<StatedRule>? rules, string kind) =>
        rules?.LastOrDefault(rule => rule.Name == criterion.Name && rule.Covers(kind, null, null, null)) is not { } line ? criterion
        : line.Lifts ? null : Ruled(criterion, line);

    private static Criterion Ruled(Criterion criterion, StatedRule line) => criterion with
    {
        Limits = criterion.Limits is [var limit] && (line.Least ?? line.Most) is not null
            ? [limit with { Low = line.Least ?? limit.Low, High = line.Most ?? limit.High }] : criterion.Limits,
        Verdict = line.Verdict switch { Verdicts.Complaint => Severity.Complaint, Verdicts.Report => null, _ => criterion.Verdict },
    };

    private static TakesReading? Taking(Criterion criterion)
    {
        if (criterion.Ways is { } ways) return ways.Takes(criterion.Reads!);
        var first = criterion.Relation is { } relation ? MeasureCatalogue.Taking(relation) : MeasureCatalogue.Row(criterion.Reads)?.Read;
        if (first is null || criterion.Over is not { } over) return first;
        return MeasureCatalogue.Row(over.Reads)?.Read is not { } second ? null : (space, subject, against, broken) =>
            first(space, subject, against, broken) is { } readings && second(space, subject, over.Against, broken) is { } divisors
            && readings.Zip(divisors, Ratio).OfType<Reading>().ToList() is { Count: > 0 } ratios ? ratios : null;
    }

    private static Reading? Ratio(Reading reading, Reading over) =>
        reading.Value is { } value && over.Value is { } divisor and not 0
            ? reading with
            {
                Value = value / divisor,
                Says = string.Create(CultureInfo.InvariantCulture, $"{value / divisor:0.##} times: {reading.Says}, over {over.Says}"),
            }
            : null;

    private static IEnumerable<Judgement> Settled(IEnumerable<Judgement> judged)
    {
        var all = judged.ToList();
        return all.Where((judgement, index) => !judgement.Met || !all.Where((other, at) => (at < index || !other.Met) && Covers(other, judgement)).Any());
    }

    private static bool Covers(Judgement other, Judgement met) =>
        other.Subject == met.Subject && (met.Where.Count == 0 || (other.Where.Count > 0 && other.Where[0] == met.Where[0]));

    private static Judgement Held(Space space, Criterion criterion, Subject asked, Reading reading, Dictionary<(Subject, PieceId?, int?), IReadOnlyList<DocumentEdit>>? found)
    {
        var subject = reading.Subject ?? asked;
        var broken = reading.Value is { } value ? criterion.Limits.FirstOrDefault(limit => limit.Outside(value) > 0) : null;
        if (reading.Holds && broken is null)
            return (reading.Subject is null ? criterion.Judged(subject, true, []) : criterion.Judged(subject, true, reading.Where ?? [], reading.Says))
                with { Measured = reading.Value };
        var where = reading.Where ?? Own(space, subject);
        return criterion.Judged(subject, false, where, broken is null ? reading.Says : $"{reading.Says}, {broken.Words}") with
        {
            Against = reading.Against, Measured = reading.Value,
            Suggestions = found is null ? null : Suggested(space, criterion, subject, reading, found),
            Causes = found is not null ? Causes.Of(space, criterion, subject, reading, where) : null,
            Step = found is not null ? Introduced.By(space, subject, reading.Against, where) : null,
        };
    }

    private static IReadOnlyList<DocumentEdit> Suggested(Space space, Criterion criterion, Subject subject, Reading reading, Dictionary<(Subject, PieceId?, int?), IReadOnlyList<DocumentEdit>> found)
    {
        if (reading.InTheWay is null && found.TryGetValue((subject, reading.Against?.Piece, reading.Air), out var known)) return known;
        var moves = Moves.Of(space, criterion, subject, reading);
        if (reading.InTheWay is null) found[(subject, reading.Against?.Piece, reading.Air)] = moves;
        return moves;
    }

    private static IReadOnlyList<BlockPlace> Own(Space space, Subject subject) =>
        [.. subject.BlocksIn(space.Record).SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))];
}
