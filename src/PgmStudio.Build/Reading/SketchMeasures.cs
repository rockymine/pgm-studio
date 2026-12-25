using PgmStudio.Criteria;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The criteria on the regions, widths and walks of a drawn board.</summary>
public static class SketchMeasures
{
    /// <summary>The criteria asked of a drawn board; unused ground is judged on the built one alone.</summary>
    public static readonly IReadOnlyList<Criterion> Asked =
        [.. LayoutCriteria.All.Except(SketchBoardCheck.Asked).Except([LayoutCriteria.GroundOffWays]), .. SpacingCriteria.Walks];

    /// <summary>The finding of each criterion the board of <paramref name="layoutJson"/> and <paramref name="intent"/> fails.</summary>
    public static Findings Check(string layoutJson, MapIntent intent) =>
        BoardReading.Space(layoutJson, intent) is { } space ? new([.. Failed(space, Asked).Select(judgement => judgement.Raised())]) : Findings.None;

    /// <summary>For each criterion <paramref name="space"/> fails, the judgement farthest outside its limit.</summary>
    public static IReadOnlyList<Judgement> Failed(Space space, IReadOnlyList<Criterion> criteria) =>
    [
        .. criteria.Select(criterion => Judge.Ask(space, criterion).Where(judgement => !judgement.Met).MaxBy(Outside)).OfType<Judgement>(),
    ];

    private static double Outside(Judgement judgement) =>
        judgement is { Measured: { } measured, Criterion.Limits: [var limit, ..] } ? limit.Outside(measured) : 0;
}
