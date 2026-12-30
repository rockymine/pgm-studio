using PgmStudio.Import;
using FastEndpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Api.Services;
using PgmStudio.Build.Reading;
using PgmStudio.Contracts;
using PgmStudio.Criteria;
using PgmStudio.Data.Map;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/criteria: every criterion of the catalogue judged on the built map.</summary>
[Queued]
[Operation(Area.World, "Judge every criterion on the built map")]
internal sealed class CriteriaReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<CriteriaReadDto>
{
    private const int Listed = 100;

    public override void Configure()
    {
        Get("/map/{slug}/criteria");
        Description(b => b.Refuses(400, 404).AlsoText().Reads([
            new QueryWord("met", "`1` answers under `met` a report for each judgement that is met. Absent answers the failed ones alone.", ["0", "1"]),
            new QueryWord("limit", $"The most blocks listed for one finding. Absent lists {Listed}.", Min: 0, Max: 1_000_000),
            .. FindingQuery.Words]));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.DocumentsAsync(map, reader, artifacts, ct) is not { } documents)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Finding(PgmStudio.Vocabulary.SketchRules.NothingStored, "the map has no stored sketch layout")], ct);
            return;
        }

        var listsMet = Query<string?>("met", isRequired: false) is "1" or "true";
        var limit = Query<int?>("limit", isRequired: false) is { } asked ? Math.Max(0, asked) : Listed;
        var read = WorldReads.Build(HttpContext, map, documents);
        if (await FindingQuery.ReadAsync(HttpContext, () => Task.FromResult(documents.Intent), () => Task.FromResult<PgmStudio.Build.Builder.BuiltWorld?>(read.Built),
                () => Task.FromResult<string?>(documents.LayoutJson), ct) is not { } filter) return;
        var space = PgmStudio.Export.MapWalk.Built(read.Built, read.Doc, new MapDocuments(documents.Intent, documents.LayoutJson, null)).Space!;
        var reading = PgmStudio.Measures.BuildZones.Front(space);
        var judged = read.Built.Ended?.Judgements ?? CriteriaCatalogue.Judge(space);
        var met = judged.Where(judgement => judgement.Met).CountBy(judgement => judgement.Criterion.Name).ToDictionary();
        var front = reading is null ? null
            : $"front {reading.Words(reading.Front)}, zone {reading.Words(reading.Zone)} "
              + $"in {reading.Pieces} pieces covering {reading.Share:P0}, ends inset {reading.Ends.Low} and {reading.Ends.High}"
              + (reading.Halves is { } halves ? $", halves shifted {halves.Low} and {halves.High}" : "")
              + (reading.Diagonal ? ", read across the slanted line between the teams" : "") + (reading.Joined ? ", halves joined by ground" : "");
        var failed = filter.Of(judged.Where(judgement => !judgement.Met).Select(judgement => judgement.Raised(listed: limit)));
        var unjudged = read.Built.Ended is null ? NothingToJudge(judged) : new HashSet<Criterion>();
        var criteria = Listing(judged)
            .Select(criterion => new CriterionMetDto(criterion.Name, met.GetValueOrDefault(criterion.Name), unjudged.Contains(criterion)))
            .ToList();

        var reports = listsMet ? filter.Of(judged.Where(judgement => judgement.Met).Select(judgement => judgement.Reported(limit))) : null;
        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, Text(judged, failed, reports, unjudged, filter.Narrows, front), ct);
            return;
        }
        await Send.OkAsync(new CriteriaReadDto(criteria, failed, front, reports), ct);
    }

    private static IReadOnlyList<Criterion> Listing(IReadOnlyList<Judgement> judged)
    {
        var known = CriteriaCatalogue.All.Select(criterion => criterion.Name).ToHashSet();
        return [.. CriteriaCatalogue.All, .. judged.Select(judgement => judgement.Criterion).Where(criterion => !known.Contains(criterion.Name)).DistinctBy(criterion => criterion.Name)];
    }

    private static bool Fails(Judgement judgement) => !judgement.Met && judgement.LiftedBy is null;

    private static IReadOnlySet<Criterion> NothingToJudge(IReadOnlyList<Judgement> judged)
    {
        var answered = judged.Select(judgement => judgement.Criterion.Name).ToHashSet();
        return CriteriaCatalogue.All.Where(criterion => !answered.Contains(criterion.Name)).ToHashSet();
    }

    private static string Text(IReadOnlyList<Judgement> judged, IReadOnlyList<Finding> listed, IReadOnlyList<Finding>? reports,
        IReadOnlySet<Criterion> unjudged, bool narrowed, string? front)
    {
        var lines = new List<string>
        {
            $"{judged.Count(Fails)} of {judged.Count} judgements fail over {Listing(judged).Count} criteria" + (narrowed ? $", {listed.Count} of them asked for" : ""),
        };
        lines.AddRange(listed.Select(finding => $"  {finding.Line}"));
        lines.AddRange((reports ?? []).Select(report => $"  met {report.Name}: {report.Message}"));
        if (narrowed) return string.Join('\n', lines) + "\n";
        var asked = judged.ToLookup(judgement => judgement.Criterion.Name);
        foreach (var criterion in Listing(judged).Where(rule => asked.Contains(rule.Name)))
        {
            var failed = asked[criterion.Name].Where(Fails).ToList();
            var lifted = asked[criterion.Name].Count(judgement => judgement.LiftedBy is not null);
            var limits = criterion.Limits.Count == 0 ? "" : ", " + string.Join(", ", criterion.Limits.Select(held => $"{held.Name} {held.Spoken}"));
            lines.Add($"{criterion.Name} ({criterion.Relation ?? $"{criterion.Reads}"}{(criterion.Against is { } other ? $", to {other}" : "")}{(criterion.Over is { } over ? $", over {over}" : "")}{limits}): "
                      + $"{asked[criterion.Name].Count() - failed.Count - lifted} met, {failed.Count} {(criterion.Verdict is null ? "reported" : "fail")}"
                      + (lifted > 0 ? $", {lifted} lifted" : ""));
        }
        lines.AddRange(CriteriaCatalogue.All.Where(unjudged.Contains).Select(criterion => $"{criterion.Name}: nothing to judge"));
        if (front is not null) lines.Add($"middle build zone: {front}");
        return string.Join('\n', lines) + "\n";
    }
}
