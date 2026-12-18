using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Theme;

namespace PgmStudio.Api.Endpoints;

[Operation(Area.Library, "List the chest loadouts")]
public sealed class LoadoutListEndpoint(LoadoutStore store) : EndpointWithoutRequest<List<LoadoutSummary>>
{
    public override void Configure() { Get("/loadouts"); }

    public override async Task HandleAsync(CancellationToken ct)
        => await Send.OkAsync((await store.ListAsync(ct)).Select(LoadoutLibrary.ToSummary).ToList(), ct);
}

[Operation(Area.Library, "Read one chest loadout")]
public sealed class LoadoutGetEndpoint(LoadoutStore store) : EndpointWithoutRequest<LoadoutDetail>
{
    public override void Configure() { Get("/loadouts/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "loadout", ct); return; }
        await Send.OkAsync(LoadoutLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Save a chest loadout")]
public sealed class LoadoutCreateEndpoint(LoadoutStore store) : Endpoint<LoadoutSaveRequest, LoadoutDetail>
{
    public override void Configure() { Post("/loadouts"); Description(b => b.Refuses(400, 409)); }

    public override async Task HandleAsync(LoadoutSaveRequest req, CancellationToken ct)
    {
        if (await Refusals.StopAsync(HttpContext, 400, "invalid loadout", LoadoutLibrary.Check(req), ct)) return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var row = LoadoutLibrary.RowOf(req);
        row.Id = await store.CreateAsync(row, ct);
        await Send.OkAsync(LoadoutLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Update a chest loadout")]
public sealed class LoadoutUpdateEndpoint(LoadoutStore store) : Endpoint<LoadoutSaveRequest, LoadoutDetail>
{
    public override void Configure() { Put("/loadouts/{id}"); Description(b => b.Refuses(400, 404, 409)); }

    public override async Task HandleAsync(LoadoutSaveRequest req, CancellationToken ct)
    {
        var id = Route<long>("id");
        if (await SeededRows.RefusedAsync(HttpContext, await store.GetAsync(id, ct), "loadout", ct)) return;
        if (await Refusals.StopAsync(HttpContext, 400, "invalid loadout", LoadoutLibrary.Check(req), ct)) return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, id,
            (await store.ListAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var row = LoadoutLibrary.RowOf(req);
        if (!await store.UpdateAsync(id, row, ct)) { await Refusals.NotFoundAsync(HttpContext, "loadout", ct); return; }
        row.Id = id;
        await Send.OkAsync(LoadoutLibrary.ToDetail(row), ct);
    }
}

[OwnedRow]
[Operation(Area.Library, "Delete a chest loadout")]
public sealed class LoadoutDeleteEndpoint(LoadoutStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/loadouts/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, await store.GetAsync(Route<long>("id"), ct), "loadout", ct)) return;
        await store.DeleteAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}
