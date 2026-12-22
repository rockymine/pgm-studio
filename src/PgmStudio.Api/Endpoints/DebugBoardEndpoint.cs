using PgmStudio.Import;
using FastEndpoints;
using Microsoft.AspNetCore.WebUtilities;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Vocabulary;
using PgmStudio.Geom.Render;
using PgmStudio.Render.Debug;
using PgmStudio.Build.Render;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/render/debug: the one picture rules and findings are judged on, as an SVG that scales, a PNG or text.</summary>
[Queued]
[Operation(Area.World, "Draw the debug board: heights, roofs, goals, regions, shapes, cuts and a walk")]
internal sealed class DebugBoardEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/render/debug");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/debug"));
        Description(b => b.Svg().AlsoPicture().AlsoText().Refuses(404, 422).Reads(DebugAsks.Words));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var drawn = await DebugMosaicEndpoint.DrawAsync(map, reader, artifacts, word => Query<string?>(word, isRequired: false), ct);
        if (drawn.Refused is { } refusal)
        {
            await Refusals.WriteAsync(HttpContext, refusal, ct);
            return;
        }
        if (TextAnswer.Wanted(HttpContext))
            await TextAnswer.WriteAsync(HttpContext, DebugBoardText.Render(drawn.Board!, drawn.View), ct);
        else if (PngAnswer.Wanted(HttpContext))
            await Send.BytesAsync(DebugBoardPng.Render(drawn.Board!, drawn.View), contentType: "image/png", cancellation: ct);
        else await Send.StringAsync(DebugBoardSvg.Render(drawn.Board!, drawn.View),
            contentType: "image/svg+xml; charset=utf-8", cancellation: ct);
    }
}

/// <summary>POST /api/render/debug/mosaic: many maps' debug boards in one numbered picture with one legend.</summary>
[Queued]
[CostlyRead]
[Operation(Area.World, "Draw several debug boards as one numbered mosaic")]
internal sealed class DebugMosaicEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : Endpoint<DebugMosaicRequest>
{
    private const int MostTiles = 48;

    public override void Configure()
    {
        Post("/render/debug/mosaic");
        Description(b => b.SvgOrPng().Refuses(400, 404, 422));
    }

    public override async Task HandleAsync(DebugMosaicRequest request, CancellationToken ct)
    {
        if (request.Tiles is not { Count: > 0 and <= MostTiles } asked)
        {
            await Refusals.WriteAsync(HttpContext, 400, "unreadable tiles",
                [new Vocabulary.Finding(RequestRules.Unreadable, $"`tiles` holds 1 to {MostTiles} pictures", Field: "tiles")], ct);
            return;
        }

        var tiles = new List<DebugTile>();
        for (var index = 0; index < asked.Count; index++)
        {
            var tile = asked[index];
            if (await repo.GetBySlugAsync(tile.Map, ct) is not { } map)
            {
                await Refusals.WriteAsync(HttpContext, 404, "no such map",
                    [new Vocabulary.Finding(RequestRules.NoSuchSubject, $"no map `{tile.Map}`", Field: $"tiles[{index}].map")], ct);
                return;
            }
            var words = QueryHelpers.ParseQuery(tile.Query.StartsWith('?') ? tile.Query : "?" + tile.Query);
            var drawn = await DrawAsync(map, reader, artifacts, word => words.TryGetValue(word, out var value) ? value.ToString() : null, ct);
            if (drawn.Refused is { } refusal)
            {
                await Refusals.WriteAsync(HttpContext, refusal.Status, refusal.Error,
                    refusal.Findings.Select(finding => finding with { Field = $"tiles[{index}].{finding.Field}" }), ct);
                return;
            }
            tiles.Add(new DebugTile(drawn.Board!, drawn.View, tile.Caption));
        }

        int columns = Math.Clamp(request.Columns, 1, 12), tileWidth = Math.Clamp(request.TileWidth, 120, 1200);
        if (request.Format == DebugMosaicFormats.Png)
            await Send.BytesAsync(DebugMosaic.Png(tiles, columns, tileWidth, request.Title, request.Footnote),
                contentType: "image/png", cancellation: ct);
        else await Send.StringAsync(DebugMosaic.Render(tiles, columns, tileWidth, request.Title, request.Footnote),
            contentType: "image/svg+xml; charset=utf-8", cancellation: ct);
    }

    /// <summary>One map's debug board as the words ask for it, or the refusal that stops it.</summary>
    internal static async Task<(DebugBoard? Board, DebugView View, Vocabulary.Refusal? Refused)> DrawAsync(
        MapRow map, MapReader reader, MapArtifactStore artifacts, Func<string, string?> word, CancellationToken ct)
    {
        if (await WorldReads.DocumentsAsync(map, reader, artifacts, ct) is not { } documents)
            return (null, default, new Vocabulary.Refusal(404, "no world to draw",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored, "the map has no stored sketch layout")]));

        var stage = word("stage");
        if (WorldReads.NoSuchStage(documents, stage) is { } noStage) return (null, default, noStage);
        var (read, noLayer) = WorldReads.OnLayer(WorldReads.Build(map, documents, stage is { Length: > 0 } ? stage : null), word("layer"));
        if (noLayer is not null) return (null, default, noLayer);
        if (read.Built.Surface.Count == 0)
            return (null, default, new Vocabulary.Refusal(422, "nothing to draw",
                [new Vocabulary.Finding(RequestRules.NothingToRead, "the world has no ground column")]));

        var refused = DebugAsks.Ask(read, documents.LayoutJson, word, out var board, out var view);
        return refused is null ? (board, view, null) : (null, default, refused);
    }
}
