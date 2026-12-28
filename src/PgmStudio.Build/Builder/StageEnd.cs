using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Builder;

/// <summary>What refused a map at the close of a stage, which ended its build.</summary>
/// <param name="Stage">The stage, a <see cref="BuildStages"/> word.</param>
/// <param name="Judgements">Every refusing judgement that failed there.</param>
public sealed record StageEnd(string Stage, IReadOnlyList<Judgement> Judgements)
{
    private static readonly IReadOnlyList<Criterion> Refusing = [.. CriteriaCatalogue.All.Where(criterion => criterion.Verdict == Severity.Refusal)];

    /// <summary>The refusal a build meets at the close of a stage, or null for none.</summary>
    /// <param name="space">The build as it stands.</param>
    /// <param name="stage">The stage that closed.</param>
    public static StageEnd? At(Space space, string stage) =>
        CriteriaCatalogue.Judge(space, Refusing).Where(judgement => !judgement.Met && judgement.Raised().Refuses).ToList() is { Count: > 0 } failed
            ? new StageEnd(stage, failed) : null;

    /// <summary>Each judgement as the finding it raises, with the stage the build ended after.</summary>
    public IReadOnlyList<Finding> Findings =>
        [.. Judgements.Select(judgement => judgement.Raised()).Select(finding => finding with { Stage = finding.Stage ?? Stage, Message = $"{finding.Message} The build ended after {Stage}." })];
}
