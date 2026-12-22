using PgmStudio.World;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>A rule over a built map: the kind it judges, the measure it reads, its limits and its verdict.</summary>
/// <param name="Name">The criterion's name.</param>
/// <param name="Asks">What it asks, in one sentence.</param>
/// <param name="Kind">The kind judged, or null for every thing but the ground.</param>
/// <param name="Reads">The relation or measure kind read, or null for a statement.</param>
/// <param name="Verdict">The verdict where unmet, or null for a report.</param>
/// <param name="Limits">The ranges it holds the reading to.</param>
/// <param name="Part">The part it judges, or null for the whole thing.</param>
/// <param name="Must">What a named relation must answer.</param>
/// <param name="Alias">The older rule id a failing judgement cites, or null.</param>
/// <param name="Against">The kind, part, stage or region word measured to, or null.</param>
public sealed record Criterion(
    string Name, string Asks, string? Kind, string? Reads, Severity? Verdict,
    IReadOnlyList<Limit> Limits, string? Part = null, bool Must = true, string? Alias = null, string? Against = null)
{
    /// <summary>A complaint over <paramref name="kind"/> reading <paramref name="reads"/>.</summary>
    public static Criterion Complaint(string name, string asks, string? kind, string? reads, params Limit[] limits) =>
        new(name, asks, kind, reads, Severity.Complaint, limits);

    /// <summary>The judgement that <paramref name="subject"/> fails this criterion at <paramref name="blocks"/>.</summary>
    public Judgement Fails(string subject, IReadOnlyList<(int X, int Y, int Z)> blocks, string? says = null, string? step = null) =>
        new(this, subject, false, blocks, says, step);

    /// <summary>The judgement of this criterion on <paramref name="subject"/>, met or not.</summary>
    public Judgement Judged(string subject, bool met, IReadOnlyList<(int X, int Y, int Z)> blocks, string? says = null) =>
        new(this, subject, met, blocks, says, null);
}

/// <summary>One criterion judged on one subject: whether it is met, the blocks it names, and what was read.</summary>
/// <param name="Criterion">The criterion judged.</param>
/// <param name="Subject">The thing judged, or the whole map.</param>
/// <param name="Met">Whether the subject meets the criterion.</param>
/// <param name="Blocks">The blocks the judgement names, each x, y, z.</param>
/// <param name="Says">What was read, in words, or null.</param>
/// <param name="Step">The build step that laid most of the blocks, or null.</param>
/// <param name="Piece">The piece judged, or null where the subject is none.</param>
/// <param name="Measured">The value measured, in the unit of the criterion's limit, or null.</param>
/// <param name="Edit">The change that meets the criterion, or null where none is known.</param>
public sealed record Judgement(
    Criterion Criterion, string Subject, bool Met, IReadOnlyList<(int X, int Y, int Z)> Blocks, string? Says, string? Step,
    PieceId? Piece = null, double? Measured = null, DocumentEdit? Edit = null)
{
    /// <summary>The finding a failed judgement raises, citing its criterion's alias or <see cref="CriteriaRules.Unmet"/>.</summary>
    /// <param name="stands">Whether the subject stands, which makes a decline a complaint.</param>
    public Finding Raised(bool stands = true)
    {
        var where = Blocks.Count == 0 ? ""
            : $", {Blocks.Count} blocks from ({Blocks.Min(block => block.X)}, {Blocks.Min(block => block.Y)}, {Blocks.Min(block => block.Z)})"
              + $" to ({Blocks.Max(block => block.X)}, {Blocks.Max(block => block.Y)}, {Blocks.Max(block => block.Z)})";
        var verdict = Criterion.Verdict ?? Severity.Complaint;
        return new Finding(Criterion.Alias ?? CriteriaRules.Unmet,
            $"{Criterion.Name} fails {Subject}{where}" + (Step is { } step ? $", laid by {step}" : "") + (Says is { } says ? $": {says}" : ""),
            stands && verdict == Severity.Decline ? Severity.Complaint : verdict,
            Field: Piece is { } prop && Array.IndexOf(PieceKinds.Props, prop.Kind) >= 0 ? "dressing.props" : null,
            Subjects: [Piece?.Unit ?? Subject], Edit: Edit,
            Measured: Measured is { } value && Criterion.Limits is [var limit, ..] ? new Measurement(value, limit.Low, limit.High) : null);
    }
}
