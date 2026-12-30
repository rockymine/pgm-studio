using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>What a failed judgement keeps from being laid.</summary>
public enum Grain
{
    /// <summary>The whole piece.</summary>
    Piece,

    /// <summary>Only the blocks it names.</summary>
    Block,
}

/// <summary>A second reading, by which the first is divided.</summary>
/// <param name="Reads">The measure, way and value read.</param>
/// <param name="Against">The other piece it is measured to, or null.</param>
public sealed record Divisor(MeasureAsked Reads, Other? Against = null)
{
    /// <summary>What is read, with the other piece after it.</summary>
    public override string ToString() => $"{Reads}{(Against is null ? "" : $", to {Against}")}";
}

/// <summary>A rule over a map: the subject it judges, the measure it reads, its limits and its verdict.</summary>
/// <param name="Name">The criterion's name.</param>
/// <param name="Group">What it is about, a <see cref="CriteriaGroups"/> word.</param>
/// <param name="Asks">What it asks, in one sentence.</param>
/// <param name="Subject">What it judges.</param>
/// <param name="Reads">The measure, way and value read, or null.</param>
/// <param name="Verdict">The verdict where unmet, or null for a report.</param>
/// <param name="Limits">The ranges it holds the reading to.</param>
/// <param name="Against">The other piece measured to, or null.</param>
/// <param name="Grain">What a failed judgement keeps out.</param>
/// <param name="Alias">The older rule id a failing judgement cites, or null.</param>
/// <param name="Over">The reading it is divided by, or null.</param>
/// <param name="Relation">The named relation or statement asked, or null.</param>
/// <param name="Fix">Examples of a correction of a failed judgement, or null.</param>
public sealed record Criterion(
    string Name, string Group, string Asks, Subject Subject, MeasureAsked? Reads, Severity? Verdict,
    IReadOnlyList<Limit> Limits, Other? Against = null, Grain Grain = Grain.Piece, string? Alias = null, Divisor? Over = null,
    string? Relation = null, string? Fix = null)
{
    /// <summary>What a kind is measured to in place of <see cref="Against"/>, or null.</summary>
    public IReadOnlyDictionary<string, Other>? ByKind { get; init; }

    /// <summary>The ways it asks about, or null where it judges no way.</summary>
    public WayQuestion? Ways { get; init; }

    /// <summary>What a piece of <paramref name="kind"/> is measured to.</summary>
    public Other? AgainstOf(string? kind) => kind is not null && ByKind?.GetValueOrDefault(kind) is { } own ? own : Against;

    /// <summary>A complaint over <paramref name="subject"/> reading <paramref name="reads"/>.</summary>
    public static Criterion Complaint(string name, string group, string asks, Subject subject, MeasureAsked reads, params Limit[] limits) =>
        new(name, group, asks, subject, reads, Severity.Complaint, limits);

    /// <summary>A complaint over <paramref name="subject"/> asking the relation or statement called <paramref name="relation"/>.</summary>
    public static Criterion Complaint(string name, string group, string asks, Subject subject, string relation) =>
        new(name, group, asks, subject, null, Severity.Complaint, [], Relation: relation);

    /// <summary>The judgement that <paramref name="subject"/> fails this criterion at <paramref name="where"/>.</summary>
    public Judgement Fails(Subject subject, IReadOnlyList<BlockPlace> where, string? says = null) =>
        new(this, subject, false, where, says);

    /// <summary>The judgement of this criterion on <paramref name="subject"/>, met or not.</summary>
    public Judgement Judged(Subject subject, bool met, IReadOnlyList<BlockPlace> where, string? says = null) =>
        new(this, subject, met, where, says);
}

/// <summary>One criterion judged on one subject: met, where and measured.</summary>
/// <param name="Criterion">The criterion judged.</param>
/// <param name="Subject">The piece, region or map judged.</param>
/// <param name="Met">Whether the subject meets the criterion.</param>
/// <param name="Where">The blocks the judgement names, each x, y, z.</param>
/// <param name="Says">What was read, in words, or null.</param>
/// <param name="Against">What the subject was measured to, or null.</param>
/// <param name="Measured">The value measured, in the unit of the criterion's limit, or null.</param>
/// <param name="Suggestions">Changes that each meet the criterion, or null where nobody looked.</param>
/// <param name="Causes">The pieces that caused it, or null where nobody asked.</param>
/// <param name="Step">The step that brought the failure in, or null.</param>
public sealed record Judgement(
    Criterion Criterion, Subject Subject, bool Met, IReadOnlyList<BlockPlace> Where, string? Says,
    Subject? Against = null, double? Measured = null, IReadOnlyList<DocumentEdit>? Suggestions = null, IReadOnlyList<FoundCause>? Causes = null, BuildStep? Step = null)
{
    /// <summary>The line of the map that lifts the criterion from the subject, or null.</summary>
    public string? LiftedBy { get; init; }

    /// <summary>The unit of the piece judged where the criterion cites an older rule, or null.</summary>
    public string? Piece =>
        Criterion.Alias is not null && Subject.Piece is { } piece && (Subject.Word is PieceKinds.Path or PieceKinds.Flora || Array.IndexOf(PieceKinds.Placed, Subject.Word) >= 0) ? piece.Unit : null;

    /// <summary>The id a finding of it names.</summary>
    public string Named => Piece ?? Subject.ToString();

    /// <summary><paramref name="message"/> naming the line that lifts the judgement, where one does.</summary>
    public string Noted(string message) => LiftedBy is null ? message : $"{message}. Lifted by placement line '{LiftedBy}'.";

    /// <summary>The finding of a failed judgement, listing <paramref name="listed"/> blocks; a decline complains where the subject <paramref name="stands"/>.</summary>
    public Finding Raised(bool stands = true, int listed = FoundBlocks.Most) =>
        LiftedBy is not null ? Said("fails", null, listed) with { Severity = null }
        : Said("fails", stands && Criterion.Verdict == Severity.Decline ? Severity.Complaint : Criterion.Verdict, listed);

    /// <summary>The report of a met judgement, listing <paramref name="listed"/> blocks.</summary>
    public Finding Reported(int listed = FoundBlocks.Most) => Said("holds for", null, listed) with { Severity = null };

    private Finding Said(string verb, Severity? verdict, int listed)
    {
        var (places, count) = Places.Of(Where);
        var blocks = FoundBlocks.Of([.. Where], listed) is { } found ? found with { Places = places, PlaceCount = count } : null;
        return new Finding(Criterion.Alias, Sentence.Of(this, verb, blocks), verdict,
            Field: Piece is null ? null : "dressing.pieces",
            Subjects: [Named], Suggestions: Suggestions is { Count: > 0 } ? Suggestions : null,
            Measured: Measured is { } value && Criterion.Limits is [var limit, ..]
                ? new Measurement(value, limit.Low, limit.High, Criterion.Reads?.Measure, limit.Unit) : null)
        {
            Name = Criterion.Name, Group = Criterion.Group, Blocks = blocks, Stage = Step?.Stage, Step = Step?.Index + 1, Against = Against?.ToString(), Causes = Causes is { Count: > 0 } ? Causes : null,
        };
    }
}
