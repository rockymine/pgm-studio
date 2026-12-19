using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>One number a criterion holds a measure to, with the unit it counts in.</summary>
/// <param name="Name">The limit's name, as the constant holding it is named.</param>
/// <param name="Value">The number.</param>
/// <param name="Unit">What the number counts.</param>
public sealed record Limit(string Name, double Value, string Unit);

/// <summary>A rule over a built map: the kind it judges, the measure it reads, its limits and its verdict.</summary>
/// <param name="Name">The criterion's name.</param>
/// <param name="Asks">What it asks, in one sentence.</param>
/// <param name="Kind">The kind judged, or null for every thing but the ground.</param>
/// <param name="Reads">The relation or measure kind read, or null for a statement.</param>
/// <param name="Verdict">The verdict where unmet, or null for a report.</param>
/// <param name="Limits">The numbers it holds the reading to.</param>
/// <param name="Part">The part it judges, or null for the whole thing.</param>
/// <param name="Must">What a named relation must answer.</param>
/// <param name="Rule">The rule id a failing judgement cites, or null for the criteria rule.</param>
public sealed record Criterion(
    string Name, string Asks, string? Kind, string? Reads, Severity? Verdict,
    IReadOnlyList<Limit>? Limits = null, string? Part = null, bool Must = true, string? Rule = null)
{
    /// <summary>Every limit the criterion holds, none where it states none.</summary>
    public IReadOnlyList<Limit> Holds => Limits ?? [];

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
public sealed record Judgement(
    Criterion Criterion, string Subject, bool Met, IReadOnlyList<(int X, int Y, int Z)> Blocks, string? Says, string? Step);
