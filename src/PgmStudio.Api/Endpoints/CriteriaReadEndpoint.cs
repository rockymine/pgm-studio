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
        Description(b => b.Refuses(404).AlsoText().Reads(
            new QueryWord("met", "`1` answers under `met` a report for each judgement that is met. Absent answers the failed ones alone.", ["0", "1"]),
            new QueryWord("limit", $"The most blocks listed for one finding. Absent lists {Listed}.", Min: 0, Max: 1_000_000)));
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
        var space = PgmStudio.Export.MapWalk.Built(read.Built, read.Doc).Space! with { Board = BoardReading.Of(documents.LayoutJson, documents.Intent) };
        var reading = PgmStudio.Measures.BuildZones.Front(space);
        var judged = read.Built.Ended?.Judgements ?? CriteriaCatalogue.Judge(space);
        var met = judged.Where(judgement => judgement.Met).CountBy(judgement => judgement.Criterion).ToDictionary();
        var front = reading is null ? null
            : $"front {reading.Words(reading.Front)}, zone {reading.Words(reading.Zone)} "
              + $"in {reading.Pieces} pieces covering {reading.Share:P0}, ends inset {reading.Ends.Low} and {reading.Ends.High}"
              + (reading.Halves is { } halves ? $", halves shifted {halves.Low} and {halves.High}" : "")
              + (reading.Diagonal ? ", read across the slanted line between the teams" : "") + (reading.Joined ? ", halves joined by ground" : "");
        var criteria = CriteriaCatalogue.All
            .Select(criterion => Dto(criterion, met.GetValueOrDefault(criterion)))
            .ToList();

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, Text(judged, limit, front), ct);
            return;
        }
        await Send.OkAsync(new CriteriaReadDto(criteria, [.. judged.Where(judgement => !judgement.Met).Select(judgement => judgement.Raised(listed: limit))], front,
            listsMet ? [.. judged.Where(judgement => judgement.Met).Select(judgement => judgement.Reported(limit))] : null), ct);
    }

    internal static CriterionDto Dto(Criterion criterion, int met)
    {
        var read = CriteriaCatalogue.Measure(criterion);
        return new(criterion.Name, criterion.Group, criterion.Asks, criterion.Subject.Word, criterion.Subject.Part, criterion.Against?.Word, criterion.Against?.Whose,
            criterion.Relation, read?.Measure, read?.Way, read?.Value, read?.Found,
            [.. criterion.Limits.Select(held => new LimitDto(held.Name, held.Low, held.High, held.Unit, held.Counts, held.Spoken))], criterion.Verdict, met, criterion.Over?.ToString(), criterion.Alias);
    }

    private static string Text(IReadOnlyList<Judgement> judged, int limit, string? front)
    {
        var lines = new List<string>
        {
            $"{judged.Count(judgement => !judgement.Met)} of {judged.Count} judgements fail over {CriteriaCatalogue.All.Count} criteria",
        };
        var asked = judged.ToLookup(judgement => judgement.Criterion);
        foreach (var criterion in CriteriaCatalogue.All.Where(asked.Contains))
        {
            var failed = asked[criterion].Where(judgement => !judgement.Met).ToList();
            var limits = criterion.Limits.Count == 0 ? "" : ", " + string.Join(", ", criterion.Limits.Select(held => $"{held.Name} {held.Spoken}"));
            lines.Add($"{criterion.Name} ({criterion.Relation ?? $"{criterion.Reads}"}{(criterion.Against is { } other ? $", to {other}" : "")}{(criterion.Over is { } over ? $", over {over}" : "")}{limits}): "
                      + $"{asked[criterion].Count() - failed.Count} met, {failed.Count} {(criterion.Verdict is null ? "reported" : "fail")}");
            lines.AddRange(failed.Select(judgement => $"  {judgement.Raised(listed: limit).Line}"));
        }
        if (front is not null) lines.Add($"middle build zone: {front}");
        return string.Join('\n', lines) + "\n";
    }
}
