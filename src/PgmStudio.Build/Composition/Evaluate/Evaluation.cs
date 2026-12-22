using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Evaluate;

/// <summary>Whether a term refuses a board outright or scores how far a measured value lies outside its limit.</summary>
public enum TermKind { Hard, Soft }

/// <summary>One term that fired: the finding it states and the cells that draw it.</summary>
public sealed record Violation(string TermId, Finding Finding, IReadOnlyList<Evidence>? Evidence = null)
{
    /// <summary>What the term measured, where it measured one number.</summary>
    public double? Value => Finding.Measured?.Value;

    public string RuleId => Finding.Rule;
    public string Message => Finding.Message;
    public IReadOnlyList<string> Subjects => Finding.SubjectIds;
}

/// <summary>One term's part of the score: how far outside its limit, 0 for a hard term, and the violation where it fired.</summary>
public sealed record TermScore(string TermId, TermKind Kind, double Distance, Violation? Violation);

/// <summary>The full result of scoring a plan: the summed <see cref="Score"/> (lower is better; 0 is perfect)
/// and every term's contribution. Valid means no hard term fired.</summary>
public sealed record Evaluation(double Score, IReadOnlyList<TermScore> Terms)
{
    /// <summary>The result for a plan there is nothing to score — no terms fired because none could run.
    /// Distinct from a perfect plan only in that it has no terms at all.</summary>
    public static readonly Evaluation Empty = new(0, []);

    public bool IsValid => Terms.All(t => t.Kind != TermKind.Hard || t.Violation is null);

    public IEnumerable<Violation> Violations => Terms.Where(t => t.Violation is not null).Select(t => t.Violation!);
}
