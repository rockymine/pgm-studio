using FastEndpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Api.Services;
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
            new QueryWord("failing", "`1` answers only the judgements that are not met. Absent answers every one.", ["0", "1"]),
            new QueryWord("limit", $"The most blocks listed for one block criterion. Absent lists {Listed}.", Min: 0, Max: 1_000_000)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.LoadAsync(map, reader, artifacts, ct) is not { } read)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored, "the map has no stored sketch layout")], ct);
            return;
        }

        var failing = Query<string?>("failing", isRequired: false) is "1" or "true";
        var limit = Query<int?>("limit", isRequired: false) is { } asked ? Math.Max(0, asked) : Listed;
        var record = read.Built.Provenance;
        var onFoot = PgmStudio.Export.BuiltWalk.Ground(read.Built, read.Doc);
        var statements = ZoneStatements.Of(read.Built.ResolvedIntent);
        var reached = OnFoot.Reached(statements.Spawns ?? [], onFoot);
        var walked = reached.Where(place => place.Value == 0).Select(place => place.Key).ToHashSet();
        var (zones, reading) = BuildZoneCriteria.Judge(read.Built.World, record, statements, onFoot);
        var judged = RecordCriteria.Judge(record)
            .Concat(BlockCriteria.Judge(read.Built.World, record))
            .Concat(PieceCriteria.Judge(read.Built.World, record))
            .Concat(HouseCriteria.Judge(read.Built.World, record, onFoot, reached.Keys.ToHashSet()))
            .Concat(ObserverCriteria.Judge(record))
            .Concat(EnclosureCriteria.Judge(record))
            .Concat(ChestCriteria.Judge(read.Built.World))
            .Concat(SymmetryCriteria.Judge(read.Built.World, record, read.LaidTo))
            .Concat(PathCriteria.Judge(record, read.Built.Dressing.Routes))
            .Concat(WoolRoomCriteria.Judge(read.Built.World, record, statements.Floor, reached.Keys.ToHashSet(), onFoot))
            .Concat(SpawnCriteria.Judge(record, read.Built.ResolvedIntent, onFoot))
            .Concat(WallCriteria.Judge(record, onFoot))
            .Concat(NeckCriteria.Judge(read.Built.World, record, read.Built.ResolvedIntent, statements.Zone, onFoot))
            .Concat(GroundCriteria.Judge(read.Built.Surface, record))
            .Concat(PlacementCriteria.Judge(record))
            .Concat(PieceCriteria.Unreached(record, onFoot, walked))
            .Concat(zones)
            .Concat(StatementCriteria.Judge(read.Built.ResolvedIntent))
            .Concat(SpacingCriteria.Judge(read.Built.World, record, read.Built.ResolvedIntent, onFoot, read.Built.Dressing.Routes))
            .Concat(AlignmentCriteria.Judge(record, read.Built.ResolvedIntent))
            .Concat(GoalSightCriteria.Judge(read.Built.World, record, read.Built.ResolvedIntent, onFoot))
            .Where(judgement => !failing || !judgement.Met)
            .Select(judgement => Dto(judgement, limit))
            .ToList();
        var front = reading is null ? null
            : $"front {BuildZoneFit.Where(reading, reading.Front)}, zone {BuildZoneFit.Where(reading, reading.Zone)} "
              + $"in {reading.Pieces} pieces covering {reading.Share:P0}, ends inset {reading.Ends.Low} and {reading.Ends.High}"
              + (reading.Halves is { } halves ? $", halves shifted {halves.Low} and {halves.High}" : "")
              + (reading.Diagonal ? ", read across the slanted line between the teams" : "") + (reading.Joined ? ", halves joined by ground" : "");
        var criteria = CriteriaCatalogue.All
            .Select(criterion => new CriterionDto(criterion.Name, criterion.Asks, criterion.Kind, criterion.Part, criterion.Reads,
                CriteriaCatalogue.Measure(criterion), [.. criterion.Holds.Select(held => new LimitDto(held.Name, held.Value, held.Unit))],
                criterion.Verdict))
            .ToList();

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, Text(criteria, judged, front), ct);
            return;
        }
        await Send.OkAsync(new CriteriaReadDto(criteria, judged, front), ct);
    }

    private static JudgementDto Dto(Judgement judgement, int limit) =>
        new(judgement.Criterion.Name, judgement.Subject, judgement.Met, judgement.Blocks.Count,
            judgement.Blocks.Count == 0 ? null
                : [judgement.Blocks.Min(block => block.X), judgement.Blocks.Min(block => block.Y), judgement.Blocks.Min(block => block.Z)],
            judgement.Blocks.Count == 0 ? null
                : [judgement.Blocks.Max(block => block.X), judgement.Blocks.Max(block => block.Y), judgement.Blocks.Max(block => block.Z)],
            [.. judgement.Blocks.Take(limit).Select(block => new[] { block.X, block.Y, block.Z })], judgement.Says, judgement.Step);

    private static string Text(IReadOnlyList<CriterionDto> criteria, IReadOnlyList<JudgementDto> judged, string? front)
    {
        var lines = new List<string>
        {
            $"{judged.Count(judgement => !judgement.Met)} of {judged.Count} judgements fail over {criteria.Count} criteria",
        };
        var byName = judged.ToLookup(judgement => judgement.Criterion);
        foreach (var criterion in criteria)
        {
            var own = byName[criterion.Name].ToList();
            if (own.Count == 0) continue;
            var limits = criterion.Limits.Count == 0 ? "" : ", " + string.Join(", ", criterion.Limits.Select(held => $"{held.Name} {held.Value} {held.Unit}"));
            lines.Add($"{criterion.Name} ({criterion.Reads ?? "statement"}{limits}): {own.Count(judgement => judgement.Met)} met, "
                      + $"{own.Count(judgement => !judgement.Met)} {(criterion.Verdict is null ? "reported" : "fail")}");
            lines.AddRange(own.Where(judgement => !judgement.Met).Select(judgement =>
                $"  {(criterion.Verdict is null ? "REPORT" : "FAILS")} {judgement.Subject}"
                + (judgement.Count > 0 ? $", {judgement.Count} blocks {string.Join(',', judgement.Min!)}..{string.Join(',', judgement.Max!)}" : "")
                + (judgement.Step is { } step ? $", laid by {step}" : "")
                + (judgement.Says is { } says ? $": {says}" : "")));
        }
        if (front is not null) lines.Add($"middle build zone: {front}");
        return string.Join('\n', lines) + "\n";
    }
}
