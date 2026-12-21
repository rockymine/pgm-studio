using PgmStudio.Import;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Pgm.Editing;

namespace PgmStudio.Api.Endpoints;

// ── spawns ──────────────────────────────────────────────────────────────────────────

/// <summary>POST /api/map/{slug}/spawns — link a spawn to a region.</summary>
[Operation(Area.Configure, "Link a spawn to a region")]
public sealed class SpawnCreateEndpoint(MapRepository repo, MapReader reader, MapWriter writer)
    : Endpoint<SpawnCreateRequest>
{
    public override void Configure()
    {
        Post("/map/{slug}/spawns");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(404, 409, 422));
    }
    public override async Task HandleAsync(SpawnCreateRequest req, CancellationToken ct)
    {
        var p = WriteSupport.Stated(req);
        var applied = await MapEdit.RunAsync(repo, reader, writer, Route<string>("slug")!, doc => SpawnEditor.AddSpawnLink(doc, p), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>PATCH /api/map/{slug}/spawns/{regionId} — update a spawn link.</summary>
[Operation(Area.Configure, "Update a spawn link")]
public sealed class SpawnUpdateEndpoint(MapRepository repo, MapReader reader, MapWriter writer) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Patch("/map/{slug}/spawns/{regionId}");
        Description(b => b.Accepts<SpawnUpdateRequest>("application/json").Produces<AppliedDto>(200, "application/json").Refuses(404, 409, 422));
    }
    public override async Task HandleAsync(CancellationToken ct)
    {
        var rid = Route<string>("regionId")!;
        var p = await WriteSupport.ReadPayloadAsync(HttpContext, ct);
        var applied = await MapEdit.RunAsync(repo, reader, writer, Route<string>("slug")!, doc => SpawnEditor.UpdateSpawnLink(doc, rid, p), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>DELETE /api/map/{slug}/spawns/{regionId} — remove a spawn link.</summary>
[Operation(Area.Configure, "Delete a spawn link")]
public sealed class SpawnDeleteEndpoint(MapRepository repo, MapReader reader, MapWriter writer) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/map/{slug}/spawns/{regionId}");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(404, 409, 422));
    }
    public override async Task HandleAsync(CancellationToken ct)
    {
        var rid = Route<string>("regionId")!;
        var applied = await MapEdit.RunAsync(repo, reader, writer, Route<string>("slug")!, doc => SpawnEditor.DeleteSpawnLink(doc, rid), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>PATCH /api/map/{slug}/observer-spawn — set/replace the observer spawn.</summary>
[Operation(Area.Configure, "Set the observer spawn")]
public sealed class ObserverSpawnSetEndpoint(MapRepository repo, MapReader reader, MapWriter writer)
    : Endpoint<ObserverSpawnRequest>
{
    public override void Configure()
    {
        Patch("/map/{slug}/observer-spawn");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(404, 409, 422));
    }
    public override async Task HandleAsync(ObserverSpawnRequest req, CancellationToken ct)
    {
        var p = WriteSupport.Stated(req);
        var applied = await MapEdit.RunAsync(repo, reader, writer, Route<string>("slug")!, doc => SpawnEditor.SetObserverSpawn(doc, p), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>DELETE /api/map/{slug}/observer-spawn — remove the observer spawn.</summary>
[Operation(Area.Configure, "Delete the observer spawn")]
public sealed class ObserverSpawnDeleteEndpoint(MapRepository repo, MapReader reader, MapWriter writer) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/map/{slug}/observer-spawn");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(404, 409, 422));
    }
    public override async Task HandleAsync(CancellationToken ct)
    {
        var applied = await MapEdit.RunAsync(repo, reader, writer, Route<string>("slug")!, SpawnEditor.DeleteObserverSpawn, Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}
