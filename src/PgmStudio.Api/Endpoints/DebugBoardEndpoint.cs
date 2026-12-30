using PgmStudio.Import;
using FastEndpoints;
using Microsoft.AspNetCore.WebUtilities;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Vocabulary;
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
        var drawn = await DebugMosaicEndpoint.DrawAsync(HttpContext, map, reader, artifacts, word => Query<string?>(word, isRequired: false), ct);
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

/// <summary>POST /api/render/debug/mosaic: many maps' debug boards and eye scenes in one numbered picture with one legend.</summary>
[Queued]
[CostlyRead]
[Operation(Area.World, "Draw several debug boards and eye scenes as one numbered mosaic")]
internal sealed class DebugMosaicEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts,
                                          BlockTextureStore textures)
    : Endpoint<DebugMosaicRequest>
{
    private const int MostTiles = 48, MostEyeScenes = 12;

    public override void Configure()
    {
        Post("/render/debug/mosaic");
        Description(b => b.SvgOrPng().Refuses(400, 404, 422, 503));
    }

    public override async Task HandleAsync(DebugMosaicRequest request, CancellationToken ct)
    {
        if (request.Tiles is not { Count: > 0 and <= MostTiles } asked)
        {
            await Refusals.WriteAsync(HttpContext, 400, "unreadable tiles",
                [new Vocabulary.Finding(RequestRules.Unreadable, $"`tiles` holds 1 to {MostTiles} pictures", Field: "tiles")], ct);
            return;
        }

        foreach (var (index, tile) in asked.Index())
            if (tile.Picture is not (DebugTilePictures.Debug or DebugTilePictures.Eye))
            {
                await Refusals.WriteAsync(HttpContext, 400, "unreadable tiles",
                    [new Vocabulary.Finding(RequestRules.Unreadable, $"`picture` is {DebugTilePictures.Debug} or {DebugTilePictures.Eye}",
                        Field: $"tiles[{index}].picture")], ct);
                return;
            }
        if (asked.Count(tile => tile.Picture == DebugTilePictures.Eye) is > MostEyeScenes and var scenes)
        {
            await Refusals.WriteAsync(HttpContext, 400, "unreadable tiles",
                [new Vocabulary.Finding(RequestRules.Unreadable, $"`tiles` holds {scenes} eye scenes, and at most {MostEyeScenes} are drawn in one mosaic", Field: "tiles")], ct);
            return;
        }

        int columns = Math.Clamp(request.Columns, 1, 12), tileWidth = Math.Clamp(request.TileWidth, 120, 1200);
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
            string? Word(string word) => words.TryGetValue(word, out var value) ? value.ToString() : null;
            var (drawn, refused) = tile.Picture == DebugTilePictures.Eye
                ? await SceneAsync(map, tile.Caption, tileWidth, Word, ct)
                : await BoardAsync(map, tile.Caption, Word, ct);
            if (refused is { } refusal)
            {
                await Refusals.WriteAsync(HttpContext, refusal.Status, refusal.Error,
                    refusal.Findings.Select(finding => finding with { Field = $"tiles[{index}].{finding.Field}" }), ct);
                return;
            }
            tiles.Add(drawn!);
        }

        if (request.Format == DebugMosaicFormats.Png)
            await Send.BytesAsync(DebugMosaic.Png(tiles, columns, tileWidth, request.Title, request.Footnote),
                contentType: "image/png", cancellation: ct);
        else await Send.StringAsync(DebugMosaic.Render(tiles, columns, tileWidth, request.Title, request.Footnote),
            contentType: "image/svg+xml; charset=utf-8", cancellation: ct);
    }

    private async Task<(DebugTile? Tile, Vocabulary.Refusal? Refused)> BoardAsync(
        MapRow map, string caption, Func<string, string?> word, CancellationToken ct)
    {
        var drawn = await DrawAsync(HttpContext, map, reader, artifacts, word, ct);
        return drawn.Refused is { } refused ? (null, refused) : (new DebugBoardTile(drawn.Board!, drawn.View, caption), null);
    }

    private async Task<(DebugTile? Tile, Vocabulary.Refusal? Refused)> SceneAsync(
        MapRow map, string caption, int tileWidth, Func<string, string?> word, CancellationToken ct)
    {
        var (set, reason) = await textures.GetAsync(ct);
        if (set is null)
            return (null, new Vocabulary.Refusal(503, "no block textures",
                [new Vocabulary.Finding(RequestRules.TexturesUnavailable, reason ?? "the studio has no block textures", Field: "picture")]));
        var (read, _, refused) = await ReadAsync(HttpContext, map, reader, artifacts, word, ct);
        if (refused is not null) return (null, refused);

        try
        {
            var aim = EyeAim.Read(name => word(name) ?? name switch
            {
                "width" => $"{tileWidth}",
                "height" => $"{tileWidth * 9 / 16}",
                _ => null,
            });
            await textures.FetchHeadsAsync(set, read!.Built.World, ct);
            using var turn = await EyeRenders.TurnAsync(ct);
            return EyeReadEndpoint.Shot(read!.Built, set, aim) is { } shot
                ? (new DebugImageTile(shot.Png, caption), null)
                : (null, new Vocabulary.Refusal(422, "nothing to draw",
                    [new Vocabulary.Finding(RequestRules.NothingToRead, aim.Empty, Field: "query")]));
        }
        catch (ArgumentException fault)
        {
            return (null, new Vocabulary.Refusal(400, "unreadable query",
                [new Vocabulary.Finding(RequestRules.Unreadable, fault.Message, Field: "query")]));
        }
    }

    /// <summary>One map's debug board as the words ask for it, or the refusal that stops it.</summary>
    internal static async Task<(DebugBoard? Board, DebugView View, Vocabulary.Refusal? Refused)> DrawAsync(
        HttpContext http, MapRow map, MapReader reader, MapArtifactStore artifacts, Func<string, string?> word, CancellationToken ct)
    {
        var (read, layoutJson, unread) = await ReadAsync(http, map, reader, artifacts, word, ct);
        if (unread is not null) return (null, default, unread);
        var refused = DebugAsks.Ask(read!, layoutJson, word, out var board, out var view);
        return refused is null ? (board, view, null) : (null, default, refused);
    }

    private static async Task<(BuiltRead? Read, string LayoutJson, Vocabulary.Refusal? Refused)> ReadAsync(
        HttpContext http, MapRow map, MapReader reader, MapArtifactStore artifacts, Func<string, string?> word, CancellationToken ct)
    {
        if (await WorldReads.DocumentsAsync(map, reader, artifacts, ct) is not { } documents)
            return (null, "", new Vocabulary.Refusal(404, "no world to draw",
                [new Vocabulary.Finding(PgmStudio.Vocabulary.SketchRules.NothingStored, "the map has no stored sketch layout")]));

        var stage = word("stage");
        if (WorldReads.NoSuchStage(documents, stage) is { } noStage) return (null, "", noStage);
        var (whole, notReached) = WorldReads.AtStage(http, map, documents, stage);
        if (whole is null) return (null, "", notReached);
        var (read, noLayer) = WorldReads.OnLayer(whole, word("layer"));
        if (noLayer is not null) return (null, "", noLayer);
        if (read.Built.Surface.Count == 0)
            return (null, "", new Vocabulary.Refusal(422, "nothing to draw",
                [new Vocabulary.Finding(RequestRules.NothingToRead, "the world has no ground column")]));
        return (read, documents.LayoutJson, null);
    }
}
