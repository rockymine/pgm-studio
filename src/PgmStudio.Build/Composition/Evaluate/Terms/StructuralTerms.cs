using PgmStudio.Domain;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Composition.Boards;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>Structural well-formedness: any refusal the sketch's play check reports, so the gate that scores the
/// layout terms also blocks a board that cannot be played.
///
/// <para><see cref="Measure"/> is the score, one hard violation however many refusals fired.
/// <see cref="Each"/> is the report, one violation per refusal under the rule it was refused by.</para></summary>
public sealed class StructuralIntegrity : ILayoutTerm
{
    /// <remarks>Not a rule of its own: the id the evaluator gives the structural set when it scores as one hard
    /// term, and it is deliberately not a catalogued rule — <c>GET /api/rules</c> answers the <c>PL</c> ids the
    /// refusals themselves carry, which is what <see cref="Each"/> reports and what a reader looks up.</remarks>
    public const string Rule = "STRUCT";

    /// <summary>The term id as a constant, so a caller naming this measurement spells it once.</summary>
    public const string Term = "structural-integrity";

    public string Id => Term;
    public string RuleId => Rule;
    public TermKind Kind => TermKind.Hard;

    /// <summary>Every refusal the sketch's play check made, one violation each, carrying the check's own rule id
    /// and sentence. Empty for a board the check accepts.</summary>
    public static IEnumerable<Violation> Each(EvalContext ctx) =>
        ctx.Findings.Refusals.Select(refusal =>
            new Violation(Term, refusal, []));

    public TermScore Measure(EvalContext ctx)
    {
        var errors = ctx.Findings.Refusals.ToList();
        if (errors.Count == 0) return TermScores.Clean(this);

        var subjects = errors.SelectMany(e => e.SubjectIds).Distinct().ToList();
        var message = errors.Count == 1
            ? errors[0].Message
            : $"{errors[0].Message}, and {Wording.Count(errors.Count - 1, "other structural problem")}";
        return TermScores.Violated(this, message, subjects);
    }
}

/// <summary>A hard reject on a finding the sketch's play check raises under one rule: the composer resamples
/// rather than emit a board carrying it. One instance per rejected rule id.</summary>
public sealed class LintRejectTerm(string ruleId) : ILayoutTerm
{
    public string Id => $"lint-{ruleId.ToLowerInvariant()}";
    public string RuleId => ruleId;
    public TermKind Kind => TermKind.Hard;

    public TermScore Measure(EvalContext ctx) => TermScores.Raised(this, ctx);
}
