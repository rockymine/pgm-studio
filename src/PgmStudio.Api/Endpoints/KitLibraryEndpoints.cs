using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Build.Place;
using PgmStudio.Contracts;
using PgmStudio.Data.Theme;

namespace PgmStudio.Api.Endpoints;

[Operation(Area.Library, "List the kits")]
public sealed class KitListEndpoint(KitStore store) : EndpointWithoutRequest<List<SavedKitSummary>>
{
    public override void Configure() { Get("/kits"); }

    public override async Task HandleAsync(CancellationToken ct)
        => await Send.OkAsync((await store.ListAsync(ct)).Select(KitLibrary.ToSummary).ToList(), ct);
}

[Operation(Area.Library, "Read one kit")]
public sealed class KitGetEndpoint(KitStore store) : EndpointWithoutRequest<SavedKitDetail>
{
    public override void Configure() { Get("/kits/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "kit", ct); return; }
        await Send.OkAsync(KitLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Save a kit")]
public sealed class KitCreateEndpoint(KitStore store) : Endpoint<SavedKitSaveRequest, SavedKitDetail>
{
    public override void Configure() { Post("/kits"); Description(b => b.Refuses(400, 409)); }

    public override async Task HandleAsync(SavedKitSaveRequest req, CancellationToken ct)
    {
        if (await Refusals.StopAsync(HttpContext, 400, "invalid kit", KitText.Check(req.KitJson), ct)) return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var row = KitLibrary.RowOf(req);
        row.Id = await store.CreateAsync(row, ct);
        await Send.OkAsync(KitLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Update a kit")]
public sealed class KitUpdateEndpoint(KitStore store) : Endpoint<SavedKitSaveRequest, SavedKitDetail>
{
    public override void Configure() { Put("/kits/{id}"); Description(b => b.Refuses(400, 404, 409)); }

    public override async Task HandleAsync(SavedKitSaveRequest req, CancellationToken ct)
    {
        var id = Route<long>("id");
        if (await SeededRows.RefusedAsync(HttpContext, await store.GetAsync(id, ct), "kit", ct)) return;
        if (await Refusals.StopAsync(HttpContext, 400, "invalid kit", KitText.Check(req.KitJson), ct)) return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, id,
            (await store.ListAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var row = KitLibrary.RowOf(req);
        if (!await store.UpdateAsync(id, row, ct)) { await Refusals.NotFoundAsync(HttpContext, "kit", ct); return; }
        row.Id = id;
        await Send.OkAsync(KitLibrary.ToDetail(row), ct);
    }
}

[OwnedRow]
[Operation(Area.Library, "Delete a kit")]
public sealed class KitDeleteEndpoint(KitStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/kits/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, await store.GetAsync(Route<long>("id"), ct), "kit", ct)) return;
        await store.DeleteAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}
