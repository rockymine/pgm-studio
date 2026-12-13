using FastEndpoints;
using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Contracts;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Pgm;

namespace PgmStudio.Api.Endpoints;

using PgmStudio.Analysis.Suggest;

/// <summary>
/// GET /api/map/{slug}/monument-suggestions?box=x0,y0,z0,x1,y1,z1[&amp;style=pedestal,label,cap] — score the
/// pre-gathered <c>monument_candidate</c> rows inside the author's box for the declared style (F9). No
/// world access: loads the candidates and runs <c>MonumentSuggester.Score</c>. <c>box</c> is required (the
/// author marks the monument area); <c>style</c> defaults to <c>Any,Any,Any</c>.
/// </summary>
[Operation(Area.Configure, "Score the monument candidates inside a box")]
public sealed class MonumentSuggestionsEndpoint(MapRepository repo, PgmDb db)
    : EndpointWithoutRequest<List<MonumentSuggestionDto>>
{
    public override void Configure()
    {
        Get("/map/{slug}/monument-suggestions");
        Description(b => b.Refuses(404).Reads(
            new QueryWord("box", "The volume to search, as `x0,y0,z0,x1,y1,z1`, the far corner one past the last block.", Required: true),
            new QueryWord("style", "The monument style the author declared, as `pedestal,label,cap`, which ranks the "
                + $"candidates that match it first. The pedestal is one of {Named<PedestalKind>()}, the label one of "
                + $"{Named<LabelKind>()} and the cap one of {Named<CapKind>()}, each read regardless of case; an "
                + "absent or unreadable part is `any`.")));
    }

    private static string Named<TKind>() where TKind : struct, Enum =>
        string.Join(", ", Enum.GetNames<TKind>().Select(name => $"`{char.ToLowerInvariant(name[0])}{name[1..]}`"));

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        if (!BlockCuboid.TryParse(HttpContext.Request.Query["box"].ToString(), out var box))
        {
            await Refusals.UnreadableAsync(HttpContext, "no box given",
                "the request's `box` is not six whole numbers x0,y0,z0,x1,y1,z1", ct, field: "box");
            return;
        }
        var style = ParseStyle(HttpContext.Request.Query["style"].ToString());

        var candidates = await MonumentCandidateStore.ReadAsync(db, map.Id, ct);
        var suggestions = MonumentSuggester.Score(candidates, box, style);

        await Send.OkAsync(suggestions.Select(s => new MonumentSuggestionDto(
            s.X, s.Y, s.Z, s.Color, s.Confidence, s.Source, s.PedestalId, s.PedestalData,
            s.SignX is null ? null : new SignPositionDto(s.SignX.Value, s.SignY!.Value, s.SignZ!.Value),
            s.Evidence)).ToList(), ct);
    }

    private static MonumentStyle ParseStyle(string s)
    {
        var p = s.Split(',', StringSplitOptions.TrimEntries);
        var ped = p.Length > 0 && Enum.TryParse<PedestalKind>(p[0], true, out var pk) ? pk : PedestalKind.Any;
        var lab = p.Length > 1 && Enum.TryParse<LabelKind>(p[1], true, out var lk) ? lk : LabelKind.Any;
        var cap = p.Length > 2 && Enum.TryParse<CapKind>(p[2], true, out var ck) ? ck : CapKind.Any;
        return new MonumentStyle(ped, lab, cap);
    }
}
