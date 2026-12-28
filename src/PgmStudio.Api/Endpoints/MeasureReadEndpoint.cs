using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Data.Map;
using PgmStudio.Import;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/measure: one measure taken of the pieces named, without a rule.</summary>
[Queued]
[Operation(Area.World, "Measure one thing on the built map")]
internal sealed class MeasureReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts) : EndpointWithoutRequest<List<Finding>>
{
    private const int Within = 16, Farthest = 64;

    public override void Configure()
    {
        Get("/map/{slug}/measure");
        Description(b => b.Refuses(400, 404).AlsoText().Reads([
            StepWords.Words.First(word => word.Name == "piece") with { Required = true },
            new QueryWord("measure", "What is measured, in the words `GET /map/{slug}/criteria?format=text` prints in brackets behind a rule.", [.. Question.Asked.Keys], Required: true),
            new QueryWord("against", "What it is measured to: a kind, the use of a house, a region as `goal`, or an id."),
            new QueryWord("within", $"How many blocks a distance looks. Absent looks {Within}.", Min: 1, Max: Farthest)]));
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
        var (words, against) = (FindingQuery.Stated(HttpContext, "measure"), FindingQuery.Stated(HttpContext, "against"));
        if (words is null || !Question.Asked.ContainsKey(words))
        {
            var first = words?.Split(',')[0];
            var near = Question.Asked.Keys.Where(key => key.Split(',')[0] == first).ToList();
            var rule = words is null ? null : CriteriaCatalogue.All.FirstOrDefault(criterion => criterion.Reads?.ToString() == words);
            await Refusals.UnreadableAsync(HttpContext, "no such measure", rule is not null
                ? $"`{words}` is not measured from one thing to another, and `GET /map/{{slug}}/criteria?met=1` gives it under `{rule.Name}`"
                : $"{(words is null ? "the request names no `measure`; it" : $"`measure={words}`")} is {(words is null ? "" : "not ")}one of {string.Join(" / ", near.Count > 0 ? near : Question.Asked.Keys)}", ct, field: "measure");
            return;
        }
        if (against is null && Question.NeedsOther(words))
        {
            await Refusals.UnreadableAsync(HttpContext, "nothing to measure to", $"`{words}` is measured to another thing and the request names no `against`, such as "
                + string.Join(" / ", Question.Others(words)), ct, field: "against");
            return;
        }
        var within = Query<int?>("within", isRequired: false) ?? Within;
        if (within is < 1 or > Farthest)
        {
            await Refusals.UnreadableAsync(HttpContext, "distance out of reach", $"`within={within}` is not 1 to {Farthest} blocks", ct, field: "within");
            return;
        }
        var read = WorldReads.Build(HttpContext, map, documents);
        var record = read.Built.Provenance;
        if (await StepWords.ReadAsync(HttpContext, () => Task.FromResult(documents.Intent), record, new(() => new Dictionary<string, int>()), [], documents.LayoutJson, refusesUnknown: true, ct) is not { } asked) return;
        if (asked.Pieces is not { } named) { await Refusals.UnreadableAsync(HttpContext, "no piece named", "state the thing measured as `piece`", ct, field: "piece"); return; }
        var space = PgmStudio.Export.MapWalk.Built(read.Built, read.Doc, new MapDocuments(documents.Intent, documents.LayoutJson, null)).Space!;
        if (against is not null && !Question.SideFits(words, against))
        {
            await Refusals.UnreadableAsync(HttpContext, "side of the other thing", Question.Sided(words)
                ? $"`against={against}` names no side, and `{words}` is measured to {string.Join(" / ", Question.Others(words))}"
                : $"`against={against}` names a side, and `{words}` reads no `own` or `enemy`", ct, field: "against");
            return;
        }
        Other? other = null;
        if (against is not null && (other = Question.Called(space, words, against, out var unnamed)) is null)
        {
            await Refusals.UnreadableAsync(HttpContext, "nothing named", $"`against` names '{unnamed}', which is no kind, no id of the map and none of "
                + string.Join(" / ", Question.Others(words)), ct, field: "against");
            return;
        }
        var answers = space.Pieces.Where(piece => named.Means(piece, record))
            .Select(piece => Question.Of(space, space.Whole(piece), words, other, within)
                ?? new Finding(null, $"{piece.Stated}: `{words}` is no measure of it", null, Subjects: [piece.ToString()]) { Name = words }).ToList();
        if (answers.Count == 0)
        {
            await Refusals.UnreadableAsync(HttpContext, "nothing to measure", $"the map holds no piece of `piece={FindingQuery.Stated(HttpContext, "piece")}`", ct, field: "piece");
            return;
        }
        if (TextAnswer.Wanted(HttpContext)) await TextAnswer.WriteAsync(HttpContext, string.Concat(answers.Select(answer => $"{answer.Message}\n")), ct);
        else await Send.OkAsync(answers, ct);
    }
}
