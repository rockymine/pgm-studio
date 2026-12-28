using PgmStudio.Import;
using System.Text;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Pgm;

namespace PgmStudio.Api.Endpoints;

/// <summary>
/// GET /api/map/{slug} — the full map document (the xml_data.json shape), reconstructed from the
/// relational rows.
/// </summary>
[Operation(Area.Maps, "Read the whole map document")]
public sealed class GetMapEndpoint(MapRepository repo, MapReader reader, MapWriter writer) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}");
        // Declared rather than sent as the record: the document is the codec's encoding of the whole
        // contract, so mapping it here would be a second codec free to disagree with the first.
        // MapDocumentShapeTests holds the record to what the serializer writes instead.
        Description(b => b.Produces<MapDocumentDto>(200, "application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        // The revision this document is at, so an edit made from it can state what it was made against.
        if (await writer.RevisionAsync(map.Id, ct) is { } revision) Revisions.Answer(HttpContext, revision);
        await Send.OkAsync(await reader.ReadDocAsync(map, ct), ct);
    }
}

/// <summary>DELETE /api/map/{slug} — remove the map and everything stored under it: every row keyed on the
/// map cascades from its <c>map</c> row, and the notes on it and the changes to its documents, which name it by
/// slug, go with it. A world folder under a maps root is the source a map was scanned from rather than something
/// the map holds, so it is left where it is.</summary>
[Operation(Area.Maps, "Delete a map and everything stored under it")]
public sealed class DeleteMapEndpoint(MapRepository repo) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/map/{slug}");
        Description(b => b.Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        await repo.RemoveAsync(map, ct);
        await Send.NoContentAsync(ct);
    }
}

/// <summary>DELETE /api/map/{slug}/discard-if-empty — drop a draft "New sketch" or "New plan" created and
/// nobody worked on (<see cref="DraftDiscard"/>). Both tools call it best-effort on the way out; a map with any
/// work in it, and a slug no map is stored under, answer <c>{discarded: false}</c>.</summary>
[Operation(Area.Maps, "Delete a new draft map that nobody worked on")]
public sealed class DraftDiscardEndpoint(MapRepository repo, PgmDb db, MapArtifactStore artifacts)
    : EndpointWithoutRequest<DiscardedDto>
{
    public override void Configure() { Delete("/map/{slug}/discard-if-empty"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var discarded = await DraftDiscard.IfUntouchedAsync(repo, db, artifacts, Route<string>("slug")!, ct);
        await Send.OkAsync(new DiscardedDto(discarded), ct);
    }
}

/// <summary>GET /api/map/{slug}/findings: what the stored documents of a map get wrong, or the part of it asked for.</summary>
[Queued(OnMiss = true)]
[Operation(Area.Maps, "List everything wrong with the map")]
public sealed class MapFindingsEndpoint(MapRepository repo, MapArtifactStore artifacts, FeatureData feature, BuildQueue queue)
    : EndpointWithoutRequest<MapFindingsDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/findings");
        Description(b => b.Refuses(400, 404).Reads(FindingQuery.DrawnWords));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var entry = HttpContext.Request.Query.ContainsKey("at") ? await queue.TurnOfAsync(HttpContext) : default;
        using var turn = entry.Turn;
        if (entry.Refused is not null)
        {
            await BuildQueue.RefuseBusyAsync(HttpContext, entry);
            return;
        }
        if (await FindingQuery.ReadAsync(HttpContext, () => artifacts.LoadJsonOrEmptyAsync<PgmStudio.Intent.MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct), () => feature.ReadableAsync(map.Id, ct),
                async () => await artifacts.LoadLayoutAsync(map.Id, ct) is { } layout ? System.Text.Encoding.UTF8.GetString(layout) : null, ct, drawn: true) is not { } filter) return;
        await Send.OkAsync(await MapFindings.OfAsync(artifacts, map, ct, filter), ct);
    }
}

/// <summary>GET /api/map/{slug}/state — where this map has got to, which authoring artifacts it holds, and
/// what may be done to it from here. A tool asks about the map it has open so it can tell an origination
/// from a rebuild before offering the action rather than after performing it; the moves are the same
/// question answered outright.</summary>
[Operation(Area.Maps, "Say where the map stands and what may be done next")]
public sealed class MapStateEndpoint(MapRepository repo, MapArtifactStore artifacts, LibraryNames names)
    : EndpointWithoutRequest<MapState>
{
    public override void Configure() { Get("/map/{slug}/state"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var kinds = await artifacts.KindsAsync(map.Id, ct);
        var held = new MapArtifacts(
            kinds.Contains(ArtifactKind.SketchLayoutJson),
            kinds.Contains(ArtifactKind.SurfaceParquet),
            kinds.Contains(ArtifactKind.MapIntentJson));
        var refinement = await artifacts.LoadAsync(map.Id, ArtifactKind.RefinementJson, ct);
        await Send.OkAsync(new MapState(map.Progress, held, MapMoves.From(map.Progress, held),
            await names.BehindAsync(refinement is null ? null : Encoding.UTF8.GetString(refinement), ct)), ct);
    }
}
