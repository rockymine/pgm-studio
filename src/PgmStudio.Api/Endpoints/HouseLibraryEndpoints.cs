using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Contracts;
using PgmStudio.Data.Theme;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>How a house preview is looked at.</summary>
internal static class HouseViewQuery
{
    /// <summary>The sample shell the caller named, or the default.</summary>
    public static string Footprint(this HttpContext http) => HouseFootprints.Canonical(http.Request.Query["footprint"].FirstOrDefault());

    /// <summary>The part the picture is cut to, or an empty string for the whole house.</summary>
    public static string Part(this HttpContext http) => RoomParts.Canonical(http.Request.Query["part"].FirstOrDefault());
}

[Operation(Area.Library, "List the house forms, newest first")]
public sealed class HouseStyleListEndpoint(HouseStore houses, BlockTextureStore textures) : EndpointWithoutRequest<List<HouseStyleSummary>>
{
    public override void Configure() { Get("/house-styles"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var sprites = await textures.ForPicturesAsync(ct);
        await Send.OkAsync((await houses.ListStylesAsync(ct))
            .Select(row => new HouseStyleSummary(row.Id, row.Name, LibraryCards.Offer(HouseLibrary.CardOf(row, sprites)), row.Form)).ToList(), ct);
    }
}

[Operation(Area.Library, "List the doors a house may take")]
public sealed class HouseDoorListEndpoint : EndpointWithoutRequest<List<DoorOptionDto>>
{
    public override void Configure() { Get("/house-styles/doors"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(DoorMaterials.All.Select(door => new DoorOptionDto(door.Slug, door.Label)).ToList(), ct);
}

[Operation(Area.Library, "List the words a house's name is made from")]
public sealed class HouseNameWordsEndpoint : EndpointWithoutRequest<HouseNameWordsDto>
{
    public override void Configure() { Get("/house-styles/name-words"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(new HouseNameWordsDto([.. HouseNames.Describing], [.. HouseNames.Buildings]), ct);
}

[Operation(Area.Library, "Read one house form")]
public sealed class HouseStyleGetEndpoint(HouseStore houses) : EndpointWithoutRequest<HouseStyleDetail>
{
    public override void Configure() { Get("/house-styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await houses.GetStyleAsync(Route<long>("id"), ct) is not { } row) { await Refusals.NotFoundAsync(HttpContext, "house form", ct); return; }
        await Send.OkAsync(HouseLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Save a house form")]
public sealed class HouseStyleCreateEndpoint(HouseStore houses) : Endpoint<HouseStyleSaveRequest, HouseStyleDetail>
{
    public override void Configure() { Post("/house-styles"); Description(b => b.Refuses(400, 409)); }

    public override async Task HandleAsync(HouseStyleSaveRequest req, CancellationToken ct)
    {
        if (await HouseSaves.ReadAsync(HttpContext, houses, req, null, ct) is not { } row) return;
        row.Id = await houses.CreateStyleAsync(row, ct);
        await Send.OkAsync(HouseLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Update a house form")]
public sealed class HouseStyleUpdateEndpoint(HouseStore houses) : Endpoint<HouseStyleSaveRequest, HouseStyleDetail>
{
    public override void Configure() { Put("/house-styles/{id}"); Description(b => b.Refuses(400, 404, 409)); }

    public override async Task HandleAsync(HouseStyleSaveRequest req, CancellationToken ct)
    {
        var id = Route<long>("id");
        if (await SeededRows.RefusedAsync(HttpContext, await houses.GetStyleAsync(id, ct), "house form", ct)) return;
        if (await HouseSaves.ReadAsync(HttpContext, houses, req, id, ct) is not { } row) return;
        if (!await houses.UpdateStyleAsync(id, row, ct)) { await Refusals.NotFoundAsync(HttpContext, "house form", ct); return; }
        row.Id = id;
        await Send.OkAsync(HouseLibrary.ToDetail(row), ct);
    }
}

[OwnedRow]
[Operation(Area.Library, "Delete a house form")]
public sealed class HouseStyleDeleteEndpoint(HouseStore houses) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/house-styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, await houses.GetStyleAsync(Route<long>("id"), ct), "house form", ct)) return;
        await houses.DeleteStyleAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}

[Operation(Area.Library, "Preview a house without saving it")]
public sealed class HousePreviewEndpoint : Endpoint<HousePreviewRequest, TurnablePreviewDto>
{
    public override void Configure() { Post("/house-styles/preview"); Description(b => b.Refuses(400)); }

    public override async Task HandleAsync(HousePreviewRequest req, CancellationToken ct)
    {
        IReadOnlyList<string> unread = [], dropped = [];
        var (style, faults) = req.Style is { } form ? HouseLibrary.Read(form, out unread) : (HousePreview.Sample, Findings.None);
        var (paint, paintFaults) = req.Paint is { } rules ? HouseLibrary.ReadPaint(rules, out dropped) : ([], Findings.None);
        Complaints.Unread(HttpContext, [.. unread, .. dropped]);
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house", faults.And(paintFaults), ct)) return;
        await Send.OkAsync(HousePreview.Turnable(style!, paint!, HttpContext.Footprint(), HttpContext.Part()), ct);
    }
}

[Operation(Area.Library, "List the house paints, newest first")]
public sealed class HousePaintListEndpoint(HouseStore houses, BlockTextureStore textures) : EndpointWithoutRequest<List<HousePaintSummary>>
{
    public override void Configure() { Get("/house-paints"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var sprites = await textures.ForPicturesAsync(ct);
        var forms = await houses.ListStylesAsync(ct);
        await Send.OkAsync((await houses.ListPaintsAsync(ct))
            .Select(row => new HousePaintSummary(row.Id, row.Name, LibraryCards.Offer(HouseLibrary.CardOf(row, forms, sprites)), row.Rules)).ToList(), ct);
    }
}

[Operation(Area.Library, "Read one house paint")]
public sealed class HousePaintGetEndpoint(HouseStore houses) : EndpointWithoutRequest<HousePaintDetail>
{
    public override void Configure() { Get("/house-paints/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await houses.GetPaintAsync(Route<long>("id"), ct) is not { } row) { await Refusals.NotFoundAsync(HttpContext, "house paint", ct); return; }
        await Send.OkAsync(HouseLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Save a house paint")]
public sealed class HousePaintCreateEndpoint(HouseStore houses) : Endpoint<HousePaintSaveRequest, HousePaintDetail>
{
    public override void Configure() { Post("/house-paints"); Description(b => b.Refuses(400, 409)); }

    public override async Task HandleAsync(HousePaintSaveRequest req, CancellationToken ct)
    {
        if (await HouseSaves.ReadAsync(HttpContext, houses, req, null, ct) is not { } row) return;
        row.Id = await houses.CreatePaintAsync(row, ct);
        await Send.OkAsync(HouseLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Update a house paint")]
public sealed class HousePaintUpdateEndpoint(HouseStore houses) : Endpoint<HousePaintSaveRequest, HousePaintDetail>
{
    public override void Configure() { Put("/house-paints/{id}"); Description(b => b.Refuses(400, 404, 409)); }

    public override async Task HandleAsync(HousePaintSaveRequest req, CancellationToken ct)
    {
        var id = Route<long>("id");
        if (await SeededRows.RefusedAsync(HttpContext, await houses.GetPaintAsync(id, ct), "house paint", ct)) return;
        if (await HouseSaves.ReadAsync(HttpContext, houses, req, id, ct) is not { } row) return;
        if (!await houses.UpdatePaintAsync(id, row, ct)) { await Refusals.NotFoundAsync(HttpContext, "house paint", ct); return; }
        row.Id = id;
        await Send.OkAsync(HouseLibrary.ToDetail(row), ct);
    }
}

[OwnedRow]
[Operation(Area.Library, "Delete a house paint")]
public sealed class HousePaintDeleteEndpoint(HouseStore houses) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/house-paints/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, await houses.GetPaintAsync(Route<long>("id"), ct), "house paint", ct)) return;
        await houses.DeletePaintAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}

/// <summary>Reads a save of a form or a paint, and answers its refusal.</summary>
internal static class HouseSaves
{
    /// <summary>The row a form's save stores, or null once its refusal is written.</summary>
    /// <param name="http">The request.</param>
    /// <param name="houses">The library.</param>
    /// <param name="req">What is saved.</param>
    /// <param name="self">The row it replaces, or null for a new one.</param>
    /// <param name="ct">Stops the reads.</param>
    public static async Task<Data.Schema.HouseStyleRow?> ReadAsync(HttpContext http, HouseStore houses, HouseStyleSaveRequest req, long? self, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(http, req.Name, self, (await houses.ListStylesAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return null;
        var (style, faults) = HouseLibrary.Read(req.Style, out var unread);
        return await StoppedAsync(http, req.Name, faults, unread, ct) ? null : HouseLibrary.RowOf(req, style!);
    }

    /// <summary>The row a paint's save stores, or null once its refusal is written.</summary>
    /// <param name="http">The request.</param>
    /// <param name="houses">The library.</param>
    /// <param name="req">What is saved.</param>
    /// <param name="self">The row it replaces, or null for a new one.</param>
    /// <param name="ct">Stops the reads.</param>
    public static async Task<Data.Schema.HousePaintRow?> ReadAsync(HttpContext http, HouseStore houses, HousePaintSaveRequest req, long? self, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(http, req.Name, self, (await houses.ListPaintsAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return null;
        var (paint, faults) = HouseLibrary.ReadPaint(req.Paint, out var unread);
        return await StoppedAsync(http, null, faults, unread, ct) ? null : HouseLibrary.RowOf(req.Name, paint!);
    }

    private static async Task<bool> StoppedAsync(HttpContext http, string? name, Findings faults, IReadOnlyList<string> unread, CancellationToken ct)
    {
        Complaints.Unread(http, unread);
        return await Refusals.StopAsync(http, 400, "invalid house", name is null ? faults : faults.And(FieldCheck.Of(HouseStyleFields.Name, name)), ct);
    }
}
