using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Houses;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Row ↔ wire-DTO mapping for the house-part library, <see cref="RoomStyleMapping"/>'s sibling
/// one level down.</summary>
internal static class HousePartMapping
{
    public static RoofStyleDetail ToDetail(RoofStyleRow row, IReadOnlyList<RoofStyleBandRow> bands) =>
        new(row.Id, row.Name, row.Form, row.Pitch, row.Overhang, row.RoofHole, row.RidgeCap,
            [.. bands.Select(c => new RoomBandDto(c.Part, c.Ordinal, c.StyleId ?? 0, Slots.BlockOf(c.BlockId, c.BlockData, c.BlockLaid), c.Thickness))],
            row.RoofSlab, row.RoofSlabData, row.RoofStair, row.RoofWear, row.SeedKey is not null);

    /// <summary>What a saved roof comes back as — read off the <em>row</em> it composes to rather than off the
    /// request, so the clamps the row applies are the numbers the editor is handed back.</summary>
    public static RoofStyleDetail ToDetail(long id, RoofStyleSaveRequest req)
    {
        var row = HousePartLibrary.RowOf(req);
        row.Id = id;
        return ToDetail(row, [.. HousePartLibrary.RoofBandRowsOf(req)]);
    }

    public static StoreyStyleDetail ToDetail(StoreyStyleRow row, IReadOnlyList<StoreyStyleBandRow> bands) =>
        new(row.Id, row.Name, row.Clear, row.BorderWidth, row.InlayInset,
            new RoomWindowDto(row.WindowForm, row.WindowBlock, row.WindowData, row.WindowSill,
                row.WindowWidth, row.WindowHeight, row.WindowSpacing,
                row.WindowHostBlock, row.WindowHostData),
            [.. bands.Select(c => new RoomBandDto(c.Part, c.Ordinal, c.StyleId ?? 0, Slots.BlockOf(c.BlockId, c.BlockData, c.BlockLaid), c.Thickness))],
            row.SeedKey is not null);

    public static StoreyStyleDetail ToDetail(long id, StoreyStyleSaveRequest req)
    {
        var row = HousePartLibrary.RowOf(req);
        row.Id = id;
        return ToDetail(row, [.. HousePartLibrary.StoreyBandRowsOf(req)]);
    }

    public static PorchStyleDetail ToDetail(PorchStyleRow row) =>
        new(row.Id, row.Name, row.Depth, row.Inset, row.Edge, row.RoofForm, row.RailBlock, row.SeedKey is not null);

    public static PorchStyleDetail ToDetail(long id, PorchStyleSaveRequest req)
    {
        var row = HousePartLibrary.RowOf(req);
        row.Id = id;
        return ToDetail(row);
    }
}

// ── roofs ─────────────────────────────────────────────────────────────────────────────────────────────
/// <summary>GET /api/roof-styles — the roof library, newest first, each on the sample building it tops.</summary>
[Operation(Area.Library, "List the roof styles, newest first")]
public sealed class RoofStyleListEndpoint(HousePartLibrary library, BlockTextureStore textures) : EndpointWithoutRequest<List<RoofStyleSummary>>
{
    public override void Configure() { Get("/roof-styles"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var sprites = await textures.ForPicturesAsync(ct);
        await Send.OkAsync((await library.ComposeRoofsAsync(ct))
            .Select(entry => new RoofStyleSummary(
                entry.Row.Id, entry.Row.Name, LibraryCards.Offer(RoomStylePreview.CardOf(entry.Style, sprites, RoomParts.Roof))))
            .ToList(), ct);
    }
}

/// <summary>GET /api/roof-styles/{id} — one roof with its per-part bands.</summary>
[Operation(Area.Library, "Read one roof style")]
public sealed class RoofStyleGetEndpoint(HousePartStore store) : EndpointWithoutRequest<RoofStyleDetail>
{
    public override void Configure() { Get("/roof-styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<long>("id");
        var row = await store.GetRoofAsync(id, ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "roof part", ct); return; }
        await Send.OkAsync(HousePartMapping.ToDetail(row, await store.GetRoofBandsAsync(id, ct)), ct);
    }
}

/// <summary>POST /api/roof-styles. 400 `{error, findings}` on anything
/// <see cref="HouseStyleValidation.CheckRoof"/> names — a roof or a verge that is a log or a ground material,
/// a slab block that is not a slab, and a slab named as a whole-block roof. The whole roof gate rather than
/// half of it: a roof part states its own <c>roofSlab</c>, so the slab/pitch pairing has both numbers here
/// and a roof saved on its own is held to what a roof bound onto a house is held to.</summary>
[Operation(Area.Library, "Save a roof style")]
public sealed class RoofStyleCreateEndpoint(HousePartStore store, HousePartLibrary library)
    : Endpoint<RoofStyleSaveRequest, RoofStyleDetail>
{
    public override void Configure() { Post("/roof-styles"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(RoofStyleSaveRequest req, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListRoofsAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var composed = await library.ComposeRoofDraftAsync(req, ct);
        var findings = LibraryGate.Bands(req.Bands).And(RoofPartFields.Of(HouseStyleValidation.CheckRoof(composed.Roof)));
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        var id = await store.CreateRoofAsync(
            HousePartLibrary.RowOf(req), HousePartLibrary.RoofBandRowsOf(req), ct);
        await Send.OkAsync(HousePartMapping.ToDetail(id, req), ct);
    }
}

/// <summary>PUT /api/roof-styles/{id}. Refuses the same way <see cref="RoofStyleCreateEndpoint"/> does.</summary>
[Operation(Area.Library, "Update a roof style")]
public sealed class RoofStyleUpdateEndpoint(HousePartStore store, HousePartLibrary library)
    : Endpoint<RoofStyleSaveRequest, RoofStyleDetail>
{
    public override void Configure() { Put("/roof-styles/{id}"); Description(b => b.Refuses(404, 409)); }

    public override async Task HandleAsync(RoofStyleSaveRequest req, CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetRoofAsync(Route<long>("id"), ct)), "roof", ct))
            return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, Route<long>("id"),
            (await store.ListRoofsAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var composed = await library.ComposeRoofDraftAsync(req, ct);
        var findings = LibraryGate.Bands(req.Bands).And(RoofPartFields.Of(HouseStyleValidation.CheckRoof(composed.Roof)));
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        var id = Route<long>("id");
        var updated = await store.UpdateRoofAsync(
            id, HousePartLibrary.RowOf(req), HousePartLibrary.RoofBandRowsOf(req), ct);
        if (!updated) { await Refusals.NotFoundAsync(HttpContext, "roof part", ct); return; }
        await Send.OkAsync(HousePartMapping.ToDetail(id, req), ct);
    }
}

/// <summary>POST /api/roof-styles/preview — the building a draft roof tops, previewed without saving it.</summary>
[Operation(Area.Library, "Preview a draft roof style without saving it")]
public sealed class RoofStyleDraftPreviewEndpoint(HousePartLibrary library)
    : Endpoint<RoofStyleSaveRequest, RoomStylePreviewDto>
{
    public override void Configure() { Post("/roof-styles/preview"); }

    public override async Task HandleAsync(RoofStyleSaveRequest req, CancellationToken ct)
        => await Send.OkAsync(
            RoomStylePreview.Views(await library.ComposeRoofDraftAsync(req, ct),
                                   footprint: HttpContext.Footprint(), part: RoomParts.Roof), ct);
}

/// <summary>DELETE /api/roof-styles/{id} — forget a roof, unless a house still wears it. A part bound by a
/// building is one the library must refuse to forget, the answer a style already gives a theme.</summary>
[OwnedRow]
[Operation(Area.Library, "Delete a roof style no house wears")]
public sealed class RoofStyleDeleteEndpoint(HousePartStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/roof-styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetRoofAsync(Route<long>("id"), ct)), "roof", ct))
            return;
        var id = Route<long>("id");
        var used = await store.UsingRoofAsync(id, ct);
        if (used.Count > 0)
        {
            await Refusals.InUseAsync(HttpContext, "roof style in use",
                $"the roof part is still bound by {Wording.Count(used.Count, "house")}", ct,
                holding: [.. used.Select(name => name.ToString()!)]);
            return;
        }
        await store.DeleteRoofAsync(id, ct);
        await Send.NoContentAsync(ct);
    }
}

// ── storeys ───────────────────────────────────────────────────────────────────────────────────────────
/// <summary>GET /api/storey-styles — the storey library, newest first, each as the one-storey building it
/// makes.</summary>
[Operation(Area.Library, "List the storey styles, newest first")]
public sealed class StoreyStyleListEndpoint(HousePartLibrary library, BlockTextureStore textures)
    : EndpointWithoutRequest<List<StoreyStyleSummary>>
{
    public override void Configure() { Get("/storey-styles"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var sprites = await textures.ForPicturesAsync(ct);
        await Send.OkAsync((await library.ComposeStoreysAsync(ct))
            .Select(entry => new StoreyStyleSummary(
                entry.Row.Id, entry.Row.Name, entry.Row.Clear,
                LibraryCards.Offer(RoomStylePreview.CardOf(entry.Style, sprites, RoomParts.Wall))))
            .ToList(), ct);
    }
}

[Operation(Area.Library, "Read one storey style")]
public sealed class StoreyStyleGetEndpoint(HousePartStore store) : EndpointWithoutRequest<StoreyStyleDetail>
{
    public override void Configure() { Get("/storey-styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<long>("id");
        var row = await store.GetStoreyAsync(id, ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "storey part", ct); return; }
        await Send.OkAsync(HousePartMapping.ToDetail(row, await store.GetStoreyBandsAsync(id, ct)), ct);
    }
}

/// <summary>POST /api/storey-styles. 400 `{error, findings}` when the storey's window names a block that is not
/// the kind its form needs — a stair lattice or an arched window whose block is not a stair, or a slab band
/// whose block is not a single slab.</summary>
[Operation(Area.Library, "Save a storey style")]
public sealed class StoreyStyleCreateEndpoint(HousePartStore store)
    : Endpoint<StoreyStyleSaveRequest, StoreyStyleDetail>
{
    public override void Configure() { Post("/storey-styles"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(StoreyStyleSaveRequest req, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListStoreysAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var findings = LibraryGate.Bands(req.Bands)
            .And(HouseStyleValidation.CheckWindow("windows", HousePartLibrary.WindowOf(HousePartLibrary.RowOf(req))));
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        var id = await store.CreateStoreyAsync(
            HousePartLibrary.RowOf(req), HousePartLibrary.StoreyBandRowsOf(req), ct);
        await Send.OkAsync(HousePartMapping.ToDetail(id, req), ct);
    }
}

/// <summary>PUT /api/storey-styles/{id}. Refuses the same way <see cref="StoreyStyleCreateEndpoint"/> does.</summary>
[Operation(Area.Library, "Update a storey style")]
public sealed class StoreyStyleUpdateEndpoint(HousePartStore store)
    : Endpoint<StoreyStyleSaveRequest, StoreyStyleDetail>
{
    public override void Configure() { Put("/storey-styles/{id}"); Description(b => b.Refuses(404, 409)); }

    public override async Task HandleAsync(StoreyStyleSaveRequest req, CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetStoreyAsync(Route<long>("id"), ct)), "storey", ct))
            return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, Route<long>("id"),
            (await store.ListStoreysAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var findings = LibraryGate.Bands(req.Bands)
            .And(HouseStyleValidation.CheckWindow("windows", HousePartLibrary.WindowOf(HousePartLibrary.RowOf(req))));
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        var id = Route<long>("id");
        var updated = await store.UpdateStoreyAsync(
            id, HousePartLibrary.RowOf(req), HousePartLibrary.StoreyBandRowsOf(req), ct);
        if (!updated) { await Refusals.NotFoundAsync(HttpContext, "storey part", ct); return; }
        await Send.OkAsync(HousePartMapping.ToDetail(id, req), ct);
    }
}

[Operation(Area.Library, "Preview a draft storey style without saving it")]
public sealed class StoreyStyleDraftPreviewEndpoint(HousePartLibrary library)
    : Endpoint<StoreyStyleSaveRequest, RoomStylePreviewDto>
{
    public override void Configure() { Post("/storey-styles/preview"); }

    public override async Task HandleAsync(StoreyStyleSaveRequest req, CancellationToken ct)
        => await Send.OkAsync(
            RoomStylePreview.Views(await library.ComposeStoreyDraftAsync(req, ct),
                                   footprint: HttpContext.Footprint(), part: RoomParts.Wall), ct);
}

[OwnedRow]
[Operation(Area.Library, "Delete a storey style")]
public sealed class StoreyStyleDeleteEndpoint(HousePartStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/storey-styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetStoreyAsync(Route<long>("id"), ct)), "storey", ct))
            return;
        var id = Route<long>("id");
        var used = await store.UsingStoreyAsync(id, ct);
        if (used.Count > 0)
        {
            await Refusals.InUseAsync(HttpContext, "storey style in use",
                $"the storey part is still bound by {Wording.Count(used.Count, "house")}", ct,
                holding: [.. used.Select(name => name.ToString()!)]);
            return;
        }
        await store.DeleteStoreyAsync(id, ct);
        await Send.NoContentAsync(ct);
    }
}

// ── porches ───────────────────────────────────────────────────────────────────────────────────────────
/// <summary>GET /api/porch-styles — the porch library, newest first, each fronting the sample building.</summary>
[Operation(Area.Library, "List the porch styles, newest first")]
public sealed class PorchStyleListEndpoint(HousePartLibrary library, BlockTextureStore textures)
    : EndpointWithoutRequest<List<PorchStyleSummary>>
{
    public override void Configure() { Get("/porch-styles"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var sprites = await textures.ForPicturesAsync(ct);
        await Send.OkAsync((await library.ComposePorchesAsync(ct))
            .Select(entry => new PorchStyleSummary(entry.Row.Id, entry.Row.Name, LibraryCards.Offer(RoomStylePreview.CardOf(entry.Style, sprites))))
            .ToList(), ct);
    }
}

[Operation(Area.Library, "Read one porch style")]
public sealed class PorchStyleGetEndpoint(HousePartStore store) : EndpointWithoutRequest<PorchStyleDetail>
{
    public override void Configure() { Get("/porch-styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetPorchAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "porch part", ct); return; }
        await Send.OkAsync(HousePartMapping.ToDetail(row), ct);
    }
}

/// <summary>POST /api/porch-styles. A shed canopy is complained of (<c>HS14</c>): a porch saved on its own is
/// held to what a porch on a house is held to.</summary>
[Operation(Area.Library, "Save a porch style")]
public sealed class PorchStyleCreateEndpoint(HousePartStore store) : Endpoint<PorchStyleSaveRequest, PorchStyleDetail>
{
    public override void Configure() { Post("/porch-styles"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(PorchStyleSaveRequest req, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListPorchesAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var row = HousePartLibrary.RowOf(req);
        var findings = HouseStyleValidation.CheckRoofForm(HousePartLibrary.PorchOf(row).Roof, "roof");
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        await Send.OkAsync(HousePartMapping.ToDetail(await store.CreatePorchAsync(row, ct), req), ct);
    }
}

/// <summary>PUT /api/porch-styles/{id}. Checks the canopy the way <see cref="PorchStyleCreateEndpoint"/> does.</summary>
[Operation(Area.Library, "Update a porch style")]
public sealed class PorchStyleUpdateEndpoint(HousePartStore store) : Endpoint<PorchStyleSaveRequest, PorchStyleDetail>
{
    public override void Configure() { Put("/porch-styles/{id}"); Description(b => b.Refuses(404, 409)); }

    public override async Task HandleAsync(PorchStyleSaveRequest req, CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetPorchAsync(Route<long>("id"), ct)), "porch", ct))
            return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, Route<long>("id"),
            (await store.ListPorchesAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var row = HousePartLibrary.RowOf(req);
        var findings = HouseStyleValidation.CheckRoofForm(HousePartLibrary.PorchOf(row).Roof, "roof");
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        var id = Route<long>("id");
        if (!await store.UpdatePorchAsync(id, row, ct))
        { await Refusals.NotFoundAsync(HttpContext, "porch part", ct); return; }
        await Send.OkAsync(HousePartMapping.ToDetail(id, req), ct);
    }
}

[Operation(Area.Library, "Preview a draft porch style without saving it")]
public sealed class PorchStyleDraftPreviewEndpoint : Endpoint<PorchStyleSaveRequest, RoomStylePreviewDto>
{
    public override void Configure() { Post("/porch-styles/preview"); }

    public override async Task HandleAsync(PorchStyleSaveRequest req, CancellationToken ct)
        => await Send.OkAsync(
            RoomStylePreview.Views(HousePartLibrary.ComposePorchDraft(req), footprint: HttpContext.Footprint()), ct);
}

[OwnedRow]
[Operation(Area.Library, "Delete a porch style")]
public sealed class PorchStyleDeleteEndpoint(HousePartStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/porch-styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetPorchAsync(Route<long>("id"), ct)), "porch", ct))
            return;
        var id = Route<long>("id");
        var used = await store.UsingPorchAsync(id, ct);
        if (used.Count > 0)
        {
            await Refusals.InUseAsync(HttpContext, "porch style in use",
                $"the porch part is still bound by {Wording.Count(used.Count, "house")}", ct,
                holding: [.. used.Select(name => name.ToString()!)]);
            return;
        }
        await store.DeletePorchAsync(id, ct);
        await Send.NoContentAsync(ct);
    }
}

/// <summary>The roof checks name a house style's fields; a roof part's request states the same things under its
/// own names, the slab and stair at its top and the body, verge and gable as its bands.</summary>
internal static class RoofPartFields
{
    public static Findings Of(Findings findings) => new(findings.Select(finding => finding with
    {
        Field = finding.Field switch
        {
            "roof.slab" => "roofSlab",
            "roof.stair" => "roofStair",
            "roof.form" => "form",
            "roof.body" or "roof.verge" or "roof.gable" => "bands",
            var other => other,
        },
    }));
}
