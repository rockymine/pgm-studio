using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Composition.Evaluate;

/// <summary>Small factories for the <see cref="TermScore"/> a term returns — so a term states its outcome
/// (clean / hard-violated / soft-distance) without restating its own id and kind each time.</summary>
public static class TermScores
{
    /// <summary>The term is satisfied: zero distance, no violation.</summary>
    public static TermScore Clean(ILayoutTerm term) => new(term.Id, term.Kind, 0.0, null);

    /// <summary>A hard term fired: a violation at distance 0, whose finding takes the term's verdict.</summary>
    public static TermScore Violated(
        ILayoutTerm term, string message, IReadOnlyList<string> subjects, IReadOnlyList<Evidence>? evidence = null,
        Measurement? measured = null) =>
        Violated(term, new Finding(term.RuleId, message, term.Verdict, Subjects: subjects, Measured: measured), evidence);

    private static TermScore Violated(ILayoutTerm term, Finding finding, IReadOnlyList<Evidence>? evidence = null) =>
        new(term.Id, term.Kind, 0.0, new Violation(term.Id, finding, evidence));

    /// <summary>A soft term's distance outside its band, with a violation where the distance is not zero.</summary>
    public static TermScore Soft(
        ILayoutTerm term, double distance, string message, IReadOnlyList<string> subjects,
        IReadOnlyList<Evidence>? evidence = null, Measurement? measured = null) =>
        distance <= 0.0
            ? Clean(term)
            : new(term.Id, term.Kind, distance,
                new Violation(term.Id,
                    new Finding(term.RuleId, message, term.Verdict, Subjects: subjects, Measured: measured), evidence));

    /// <summary>A hard term read off the finding the board's own check raised under its rule.</summary>
    public static TermScore Raised(ILayoutTerm term, EvalContext ctx) =>
        ctx.Findings.FirstOrDefault(finding => finding.Rule == term.RuleId) is { } raised
            ? Violated(term, raised)
            : Clean(term);
}
