using System.Text.Json;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Build.Reading;
using PgmStudio.Export.Authors;

namespace PgmStudio.Api.Endpoints;

// ── the dressing, one placement at a time ───────────────────────────────────────────
//
// The finish's half of what the objectives already have: a piece is a resource with an id, so a caller adds,
// edits or removes one without holding the board it stands on. Every route answers the placement's own type,
// which is what puts the six piece kinds and their knobs in the published schema — a shape an agent reads off
// the document rather than out of prose.

/// <summary>GET /api/map/{slug}/sketch/pieces — every placement the map carries, with the recipes they name.
///
/// <para>The recipes ride with the placements because a placement referencing a key nobody can resolve is not
/// readable on its own: a tree states <c>recipe</c> and the registry states what that key is made of.</para></summary>
[Operation(Area.Sketch, "List every piece placement")]
public sealed class SketchPieceListEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<DressingDoc>
{
    public override void Configure()
    {
        Get("/map/{slug}/sketch/pieces");
        Description(b => b.Produces<DressingDoc>(200, "application/json").Refuses(400, 404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var layoutJson = await SketchPartWrite.LayoutOf(artifacts, map.Id, ct);
        DressingDoc doc;
        try { doc = SketchDressingWrite.Read(layoutJson); }
        catch (Exception fault) when (fault is JsonException or DressingParseException)
        {
            await Refusals.UnreadableAsync(HttpContext, "unreadable decoration", fault, ct);
            return;
        }
        if (await artifacts.RevisionAsync(map.Id, ArtifactKind.SketchLayoutJson, ct) is { } revision)
            Revisions.Answer(HttpContext, revision);
        await Send.OkAsync(doc, ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/pieces — place one piece, answering the id it was given.
///
/// <para>A body stating a free id keeps it; one stating none, or one already taken, is minted
/// <c>{kind}-{n}</c>. The placement goes on the end, because the pass runs in the order pieces were placed
/// and an addition has not been placed before anything.</para></summary>
[Operation(Area.Sketch, "Place a piece")]
public sealed class SketchPieceCreateEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PieceWrittenDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/pieces");
        Description(b => b.Accepts<PlacedPiece>("application/json")
                          .Produces<PieceWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SketchPieceWrite.PieceBodyAsync(HttpContext, ct) is not { } body) return;
        var outcome = await SketchPieceWrite.RunAsync(repo, artifacts, HttpContext, ct,
            doc => DressingEdit.Add(doc, SketchDressingWrite.Stated(body, doc)));
        if (outcome.IsAnswered) return;
        await Send.OkAsync(new PieceWrittenDto(outcome.Id), ct);
    }
}

/// <summary>PATCH /api/map/{slug}/sketch/pieces/{pieceId} — replace one placement, keeping its position in the
/// pass's order. 404 where the id names no placement.</summary>
[Operation(Area.Sketch, "Replace a piece placement")]
public sealed class SketchPieceUpdateEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PieceWrittenDto>
{
    public override void Configure()
    {
        Patch("/map/{slug}/sketch/pieces/{pieceId}");
        Description(b => b.Accepts<PlacedPiece>("application/json")
                          .Produces<PieceWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SketchPieceWrite.PieceBodyAsync(HttpContext, ct) is not { } body) return;
        var outcome = await SketchPieceWrite.RunAsync(repo, artifacts, HttpContext, ct,
            doc => DressingEdit.Replace(doc, Route<string>("pieceId")!, SketchDressingWrite.Stated(body, doc)));
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "piece", ct, Route<string>("pieceId")); return; }
        await Send.OkAsync(new PieceWrittenDto(outcome.Id), ct);
    }
}

/// <summary>DELETE /api/map/{slug}/sketch/pieces/{pieceId} — take one placement off the board. The recipe it
/// named stays in the registry, since a key is shared by every placement wearing it.</summary>
[Operation(Area.Sketch, "Delete a piece placement")]
public sealed class SketchPieceDeleteEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PieceWrittenDto>
{
    public override void Configure()
    {
        Delete("/map/{slug}/sketch/pieces/{pieceId}");
        Description(b => b.Produces<PieceWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var outcome = await SketchPieceWrite.RunAsync(repo, artifacts, HttpContext, ct,
            doc => DressingEdit.Remove(doc, Route<string>("pieceId")!));
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "piece", ct, Route<string>("pieceId")); return; }
        await Send.OkAsync(new PieceWrittenDto(outcome.Id), ct);
    }
}
