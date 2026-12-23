using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/rules/criteria: every criterion of the catalogue with its limits, without a map.</summary>
[Operation(Area.Rules, "List every criterion with its limits")]
internal sealed class CriteriaListEndpoint : EndpointWithoutRequest<List<CriterionDto>>
{
    private static readonly string[] Names = [.. Enum.GetValues<MeasureName>().Select(name => name.Spoken())];

    public override void Configure()
    {
        Get("/rules/criteria");
        Description(b => b.AlsoText().Reads(
            new QueryWord("measure", "One measure: `distance` lists every distance kept, with its limit. Absent lists every criterion.", Names)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var measure = Query<string?>("measure", isRequired: false);
        List<Criterion> asked =
        [
            .. CriteriaCatalogue.All.Where(criterion => measure is null
                || (criterion.Limits.Count > 0 && string.Equals(CriteriaCatalogue.Measure(criterion)?.Measure.Spoken(), measure, StringComparison.OrdinalIgnoreCase))),
        ];
        if (TextAnswer.Wanted(HttpContext)) await TextAnswer.WriteAsync(HttpContext, Text(asked), ct);
        else await Send.OkAsync([.. asked.Select(criterion => CriteriaReadEndpoint.Dto(criterion, 0))], ct);
    }

    private static string Text(IReadOnlyList<Criterion> criteria) =>
        string.Concat(criteria.GroupBy(criterion => $"{criterion.Subject.Word ?? criterion.Subject.Kind.ToString().ToLowerInvariant()}", StringComparer.Ordinal)
            .OrderBy(subject => subject.Key, StringComparer.Ordinal)
            .Select(subject => $"{subject.Key}\n{string.Concat(subject.Select(Line))}"));

    private static string Line(Criterion criterion)
    {
        var limits = string.Join(", ", criterion.Limits.Select(limit => $"{limit.Words} {limit.Counts ?? limit.Unit.Spoken()}"));
        var to = criterion.Against is { } other ? $" to {other}" : "";
        var read = CriteriaCatalogue.Measure(criterion) is { } measure ? $" ({measure}{(criterion.Over is { } over ? $", over {over}" : "")})" : "";
        var verdict = criterion.Verdict switch { null => "report", Severity.Decline => "left out", Severity.Refusal => "refused", _ => "complaint" };
        return $"  {(limits.Length > 0 ? limits : "holds")}{to}{read}, {verdict}: {criterion.Name}\n";
    }
}
