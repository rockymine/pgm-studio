using FastEndpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Criteria;
using PgmStudio.Data.Map;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/criteria: every record, block, piece and build zone criterion judged on the built map.</summary>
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
        var things = RecordCriteria.Judge(record)
            .Where(judgement => !failing || !judgement.Met)
            .Select(judgement => new ThingVerdictDto(judgement.Criterion.Name, judgement.Criterion.Relation,
                judgement.Subject.Thing.ToString(), judgement.Subject.Thing.Kind, judgement.Subject.Part,
                judgement.Met, judgement.Criterion.Verdict))
            .ToList();
        var blocks = BlockCriteria.Judge(read.Built.World, record)
            .Where(judgement => !failing || judgement.Blocks.Count > 0)
            .Select(judgement => new BlockVerdictDto(judgement.Criterion, judgement.Blocks.Count,
                [.. judgement.Blocks.Take(limit).Select(block => new[] { block.X, block.Y, block.Z })]))
            .ToList();
        var onFoot = PgmStudio.Export.BuiltWalk.Ground(read.Built, read.Doc);
        var statements = ZoneStatements.Of(read.Built.ResolvedIntent);
        var reached = OnFoot.Reached(statements.Spawns ?? [], onFoot);
        var walked = reached.Where(place => place.Value == 0).Select(place => place.Key).ToHashSet();
        var pieces = Pieces(PieceCriteria.Judge(read.Built.World, record)
            .Concat(HouseCriteria.Judge(read.Built.World, record, onFoot, reached.Keys.ToHashSet()))
            .Concat(ObserverCriteria.Judge(record))
            .Concat(EnclosureCriteria.Judge(record))
            .Concat(ChestCriteria.Judge(read.Built.World))
            .Concat(SymmetryCriteria.Judge(read.Built.World, record, read.LaidTo))
            .Concat(PathCriteria.Judge(record, read.Built.Dressing.Routes))
            .Concat(WoolRoomCriteria.Judge(record, reached.Keys.ToHashSet(), onFoot))
            .Concat(SpawnCriteria.Judge(record, read.Built.ResolvedIntent, onFoot))
            .Concat(WallCriteria.Judge(record, onFoot))
            .Concat(NeckCriteria.Judge(read.Built.World, record, read.Built.ResolvedIntent, statements.Zone, onFoot))
            .Concat(GroundCriteria.Judge(read.Built.Surface, record))
            .Concat(SpacingCriteria.Judge(read.Built.World, record, read.Built.ResolvedIntent, onFoot, read.Built.Dressing.Routes))
            .Concat(AlignmentCriteria.Judge(record, read.Built.ResolvedIntent, onFoot))
            .Concat(GoalSightCriteria.Judge(read.Built.World, record, read.Built.ResolvedIntent, onFoot)));
        var reports = Pieces(PieceCriteria.Unreached(record, onFoot, walked));

        var (judged, reading) = BuildZoneCriteria.Judge(read.Built.World, statements, onFoot);
        var zones = judged.Where(judgement => !failing || !judgement.Met)
            .Select(judgement => new ZoneVerdictDto(judgement.Criterion, judgement.At.X, judgement.At.Z, judgement.Met, judgement.Says))
            .ToList();
        var front = reading is null ? null
            : $"front {BuildZoneFit.Where(reading, reading.Front)}, zone {BuildZoneFit.Where(reading, reading.Zone)} "
              + $"in {reading.Pieces} pieces covering {reading.Share:P0}, ends inset {reading.Ends.Low} and {reading.Ends.High}"
              + (reading.Halves is { } halves ? $", halves shifted {halves.Low} and {halves.High}" : "")
              + (reading.Diagonal ? ", read across the slanted line between the teams" : "") + (reading.Joined ? ", halves joined by ground" : "");

        var stated = StatementCriteria.Judge(read.Built.ResolvedIntent)
            .Select(statement => new StatementVerdictDto(statement.Criterion, statement.Subject, statement.Says)).ToList();

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, Text(things, blocks, pieces, reports, zones, front, stated), ct);
            return;
        }
        await Send.OkAsync(new CriteriaReadDto(things, blocks, pieces, reports, zones, front, stated), ct);
    }

    private static List<PieceVerdictDto> Pieces(IEnumerable<PieceJudgement> judged) =>
    [
        .. judged.Select(piece => new PieceVerdictDto(piece.Criterion, piece.Owner, piece.Step, piece.Blocks.Count,
            [piece.Blocks.Min(block => block.X), piece.Blocks.Min(block => block.Y), piece.Blocks.Min(block => block.Z)],
            [piece.Blocks.Max(block => block.X), piece.Blocks.Max(block => block.Y), piece.Blocks.Max(block => block.Z)], piece.Says)),
    ];

    private static string Text(IReadOnlyList<ThingVerdictDto> things, IReadOnlyList<BlockVerdictDto> blocks,
        IReadOnlyList<PieceVerdictDto> pieces, IReadOnlyList<PieceVerdictDto> reports, IReadOnlyList<ZoneVerdictDto> zones, string? front,
        IReadOnlyList<StatementVerdictDto> stated)
    {
        var lines = new List<string>
        {
            $"{things.Count(thing => !thing.Met)} of {things.Count} thing judgements fail; "
            + $"{blocks.Count(block => block.Count > 0)} of {blocks.Count} block criteria find blocks",
        };
        foreach (var group in things.GroupBy(thing => thing.Criterion))
        {
            lines.Add($"{group.Key} ({group.First().Relation}): {group.Count(thing => thing.Met)} met, {group.Count(thing => !thing.Met)} fail");
            lines.AddRange(group.Where(thing => !thing.Met)
                .Select(thing => $"  FAILS {thing.Thing}{(thing.Part is { } part ? $" part {part}" : "")}"));
        }
        foreach (var block in blocks)
        {
            lines.Add($"{block.Criterion}: {block.Count} blocks at fault");
            if (block.Blocks.Count > 0)
                lines.Add("  " + string.Join("; ", block.Blocks.Select(at => $"{at[0]},{at[1]},{at[2]}"))
                    + (block.Count > block.Blocks.Count ? $"; and {block.Count - block.Blocks.Count} more" : ""));
        }
        lines.Add($"{pieces.Count} pieces at fault");
        lines.AddRange(pieces.Select(piece => $"  {piece.Criterion} FAILS {piece.Owner}, {piece.Count} blocks "
            + $"{string.Join(',', piece.Min)}..{string.Join(',', piece.Max)}" + (piece.Step is { } step ? $", laid by {step}" : "")
            + (piece.Says is { } says ? $": {says}" : "")));
        lines.Add($"{reports.Count} tops no spawn walks onto, reported for the author to judge");
        lines.AddRange(reports.Select(top => $"  {top.Criterion} {top.Owner}, {top.Count} blocks "
            + $"{string.Join(',', top.Min)}..{string.Join(',', top.Max)}"));
        if (front is not null) lines.Add($"middle build zone: {front}");
        foreach (var zone in zones)
            lines.Add($"{zone.Criterion} at {zone.X},{zone.Z}: {(zone.Met ? "met" : "FAILS")}, {zone.Says}");
        lines.AddRange(stated.Select(statement => $"{statement.Criterion} FAILS {statement.Subject}: {statement.Says}"));
        return string.Join('\n', lines) + "\n";
    }
}
