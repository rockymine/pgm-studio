using PgmStudio.Build.Reading;
using System.Text.Json;
using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;
using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Minecraft;
using PgmStudio.Build.Houses;

namespace PgmStudio.Api.Endpoints;

/// <summary>The <c>?format=png&amp;view=…</c> half the two room-style previews share, over
/// <see cref="PngAnswer"/> — written once because both endpoints answer the same picture from a style they
/// reached two different ways.</summary>
internal static class StylePngAnswer
{
    /// <summary>Answer the request as a PNG if one was asked for, and say whether it did. A view name the
    /// preview cannot raster is a 400 naming the ones it can, the same contract the terrain previews keep.
    /// </summary>
    public static async Task<bool> SendStylePngAsync<TEndpoint>(
        this TEndpoint endpoint, HouseStyle style, CancellationToken ct)
        where TEndpoint : IEndpoint
    {
        var footprint = endpoint.HttpContext.Footprint();
        var part = endpoint.HttpContext.Part();
        return await PngAnswer.AnsweredAsync(endpoint.HttpContext, RoomStylePreview.PngViews,
            (view, scale) => RoomStylePreview.Png(style, view, scale, footprint, part), ct);
    }
}

/// <summary>The sample footprint a house preview is drawn on, off the request. A style states nothing about
/// the rectangle it is stamped over and a ridge follows that rectangle, so the proportion is the caller's to
/// pick; a word outside the set folds onto the default rather than refusing, since a picture is how a style
/// is looked at rather than part of the question.</summary>
internal static class FootprintQuery
{
    public static string Footprint(this HttpContext http)
        => HouseFootprints.Canonical(http.Request.Query["footprint"].FirstOrDefault());

    /// <summary>Which part of the building the views are cut to, or an empty string for the whole of it — what
    /// an editor sends so the picture follows the row the author has open. A word outside the set is the whole
    /// building, for the reason a bad <c>footprint</c> draws the default: a cut is how the answer is looked at
    /// rather than part of the question.</summary>
    public static string Part(this HttpContext http)
        => RoomParts.Canonical(http.Request.Query["part"].FirstOrDefault());
}

/// <summary>Row ↔ wire-DTO mapping for the room-style library (G34b), the sibling of
/// <see cref="ThemeLibraryMapping"/>.</summary>
internal static class RoomStyleMapping
{
    public static RoomStyleDetail ToDetail(
        RoomStyleRow row, IReadOnlyList<RoomStyleBandRow> bands,
        IReadOnlyList<RoomStyleStoreyRow>? stack = null) =>
        new(row.Id, row.Name, row.FloorDepth, row.WallHeight,
            row.RoofForm, row.Pitch, row.Overhang, row.RoofHole, row.RidgeCap,
            row.BorderWidth, row.InlayInset, row.StoreyCount, row.StoreyClear,
            new RoomWindowDto(row.WindowForm, row.WindowBlock, row.WindowData, row.WindowSill,
                row.WindowWidth, row.WindowHeight, row.WindowSpacing,
                row.WindowHostBlock, row.WindowHostData),
            // A depth of nothing is the row's way of saying no porch, so it comes back as an absent one rather
            // than as a porch nought blocks deep — the editor reads the absence, not the number.
            row.PorchDepth <= 0
                ? null
                : new RoomPorchDto(row.PorchDepth, row.PorchInset, row.PorchEdge, row.PorchRoof, row.PorchRailBlock),
            row.Door, row.DoorHeight,
            row.RoofStyleId, row.PorchStyleId,
            [.. (stack ?? []).OrderBy(s => s.Ordinal)
                .Select(s => new RoomStoreyDto(s.StoreyStyleId, s.Clear))],
            bands.Select(c => new RoomBandDto(c.Part, c.Ordinal, c.StyleId ?? 0, Slots.BlockOf(c.BlockId, c.BlockData, c.BlockLaid), c.Thickness)).ToList(),
            // Each of the four below reads its absence off the row the way the porch does, because each has a
            // stored value that MEANS absent: no block to cut a beam from, a gable told to carry no windows, a
            // doorway with a square top. A save maps the absence back to that same value, so the pair round
            // trips.
            row.BeamBlock < 0 ? null : new RoomBeamDto(row.BeamBlock, row.BeamData, row.BeamReach),
            row.RoofSlab, row.RoofSlabData,
            row.GableWindowForm == WindowForms.None
                ? null
                // A gable's openings have no spacing column, because a gable is a triangle and the run they
                // would space along is a different length on every course. The composed window takes
                // WindowStyle's own 3, so that is the number answered back rather than a nought that would
                // read as "touching".
                : new RoomWindowDto(row.GableWindowForm, row.GableWindowBlock, row.GableWindowData,
                    row.GableWindowSill, row.GableWindowWidth, row.GableWindowHeight, Spacing: 3),
            row.DoorHeadForm == DoorHeadForms.None
                ? null
                : new RoomDoorHeadDto(row.DoorHeadForm, row.DoorHeadBlock, row.DoorHeadFill,
                    row.DoorHeadFillBlock, row.DoorHeadFillData),
            row.DoorWidth, row.RoofStair, PorchEdges.Canonical(row.Front),
            HouseFootprints.Canonical(row.Footprint), row.SeedKey is not null,
            row.Paint is { } paint ? JsonSerializer.Deserialize<JsonElement>(paint) : null,
            RoomStyleLibrary.PaintOf(row.Paint) is { } rules ? [.. rules.OfType<PaintRuleJson>().Select(StylePaintFields.PaintsOf)] : null);

    /// <summary>What a saved request comes back as — read off the <em>row</em> it composes to rather than off
    /// the request, so the clamps the row applies are the numbers the editor is handed back.</summary>
    public static RoomStyleDetail ToDetail(long id, RoomStyleSaveRequest req)
    {
        var row = RoomStyleLibrary.RowOf(req);
        row.Id = id;
        return ToDetail(row, [.. RoomStyleLibrary.BandRowsOf(req)], RoomStyleLibrary.StoreyRowsOf(req));
    }
}

/// <summary>GET /api/room-styles — the room-style library, newest first, each with the shell it stamps.</summary>
[Operation(Area.Library, "List the room styles, newest first")]
public sealed class RoomStyleListEndpoint(RoomStyleLibrary library, BlockTextureStore textures) : EndpointWithoutRequest<List<RoomStyleSummary>>
{
    public override void Configure() { Get("/room-styles"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var sprites = await textures.ForPicturesAsync(ct);
        await Send.OkAsync((await library.ComposeAllAsync(ct))
            .Select(entry => new RoomStyleSummary(
                entry.Row.Id, entry.Row.Name, LibraryCards.Offer(RoomStylePreview.CardOf(entry.Style, sprites, footprint: entry.Row.Footprint)),
                HouseStyleJson.Serialize(entry.Style)))
            .ToList(), ct);
    }
}

/// <summary>GET /api/room-styles/doors — the doors a room may be stamped with. Served rather than restated in
/// the client: the authoritative list is the same <see cref="DoorMaterials"/> table the wool-room block filter
/// is built from, so a door offered here is always one an attacker can pass: broken, or opened by hand.</summary>
[Operation(Area.Library, "List the doors a room may be stamped with")]
public sealed class RoomDoorListEndpoint : EndpointWithoutRequest<List<DoorOptionDto>>
{
    public override void Configure() { Get("/room-styles/doors"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(DoorMaterials.All.Select(c => new DoorOptionDto(c.Slug, c.Label)).ToList(), ct);
}

/// <summary>GET /api/room-styles/block-kinds — what kind of block each house-style field takes, and the ids
/// of each kind.
///
/// <para>Served for the reason the door list is: the authoritative statement is
/// <see cref="HouseBlockKinds"/> in <c>PgmStudio.Minecraft</c>, which neither the client nor an agent can
/// reach, and it is the very table <c>HS1</c> refuses from — so a block offered here is a block the gate
/// accepts, and the sentence a field carries is the sentence the refusal names it with. Without it the only
/// way to learn that <c>doorway.head.block</c> wants a stair is to be refused one.</para></summary>
[Operation(Area.Library, "List what kind of block each house field takes")]
public sealed class HouseBlockKindsEndpoint : EndpointWithoutRequest<HouseBlockKindsDto>
{
    public override void Configure() { Get("/room-styles/block-kinds"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(new HouseBlockKindsDto(
            [.. HouseBlockKinds.Fields.Select(field => new HouseBlockFieldDto(
                field.Field, field.Kind, field.When, field.Means, field.AlsoAt))],
            [.. BlockKinds.All.Select(kind => new HouseBlockKindDto(kind,
                [.. HouseBlockKinds.BlocksOf(kind).Select(block => new HouseBlockOptionDto(
                    block.Id, block.Data, block.Name, block.Material, block.Hex))]))]), ct);
}

/// <summary>GET /api/room-styles/name-words — the two lists a library style's name is made from, which are the
/// lists <c>HS19</c> reads a name against (<see cref="HouseNames"/>).</summary>
[Operation(Area.Library, "List the words a style's name is made from")]
public sealed class HouseNameWordsEndpoint : EndpointWithoutRequest<HouseNameWordsDto>
{
    public override void Configure() { Get("/room-styles/name-words"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(new HouseNameWordsDto([.. HouseNames.Describing], [.. HouseNames.Buildings]), ct);
}

/// <summary>GET /api/room-styles/{id} — one room style with its per-part bands.</summary>
[Operation(Area.Library, "Read one room style")]
public sealed class RoomStyleGetEndpoint(RoomStyleStore store) : EndpointWithoutRequest<RoomStyleDetail>
{
    public override void Configure() { Get("/room-styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<long>("id");
        var row = await store.GetAsync(id, ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "house", ct); return; }
        await Send.OkAsync(RoomStyleMapping.ToDetail(
            row, await store.GetBandsAsync(id, ct), await store.GetStoreysAsync(id, ct)), ct);
    }
}

/// <summary>POST /api/room-styles — compose a room style from existing styles. 400 `{error, findings}` when the
/// composed shell fails <see cref="HouseStyleValidation.Check"/> — a block named for a geometric role that is
/// not that kind of block, a doorway that does not clear the least height a door may, or a roof whose own
/// materials are wrong for its pitch or its family. Nothing is corrected silently; the request is refused and
/// the findings say what was wrong. The verdicts on how a house looks, its name's included (<c>HS19</c>), are
/// complaints and ride on the 200.</summary>
[Operation(Area.Library, "Save a room style")]
public sealed class RoomStyleCreateEndpoint(RoomStyleStore store, RoomStyleLibrary library)
    : Endpoint<RoomStyleSaveRequest, RoomStyleDetail>
{
    public override void Configure() { Post("/room-styles"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(RoomStyleSaveRequest req, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var findings = LibraryGate.Bands(req.Bands)
            .And(RoomStyleLibrary.PaintFaults(req.Paint, out var unread))
            .And(HouseStyleValidation.Check(await library.ComposeDraftAsync(req, ct)))
            .And(FieldCheck.Of(HouseStyleFields.Name, req.Name ?? ""));
        Complaints.Unread(HttpContext, unread);
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        var id = await store.CreateAsync(
            RoomStyleLibrary.RowOf(req), RoomStyleLibrary.BandRowsOf(req),
            RoomStyleLibrary.StoreyRowsOf(req), ct);
        await Send.OkAsync(RoomStyleMapping.ToDetail(id, req), ct);
    }
}

/// <summary>PUT /api/room-styles/{id} — replace a room style's knobs and its whole set of bands. Refuses the
/// same way <see cref="RoomStyleCreateEndpoint"/> does.</summary>
[Operation(Area.Library, "Update a room style")]
public sealed class RoomStyleUpdateEndpoint(RoomStyleStore store, RoomStyleLibrary library)
    : Endpoint<RoomStyleSaveRequest, RoomStyleDetail>
{
    public override void Configure() { Put("/room-styles/{id}"); Description(b => b.Refuses(404, 409)); }

    public override async Task HandleAsync(RoomStyleSaveRequest req, CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetAsync(Route<long>("id"), ct)), "house", ct))
            return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, Route<long>("id"),
            (await store.ListAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var findings = LibraryGate.Bands(req.Bands)
            .And(RoomStyleLibrary.PaintFaults(req.Paint, out var unread))
            .And(HouseStyleValidation.Check(await library.ComposeDraftAsync(req, ct)))
            .And(FieldCheck.Of(HouseStyleFields.Name, req.Name ?? ""));
        Complaints.Unread(HttpContext, unread);
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        var id = Route<long>("id");
        var updated = await store.UpdateAsync(
            id, RoomStyleLibrary.RowOf(req), RoomStyleLibrary.BandRowsOf(req),
            RoomStyleLibrary.StoreyRowsOf(req), ct);
        if (!updated) { await Refusals.NotFoundAsync(HttpContext, "house", ct); return; }
        await Send.OkAsync(RoomStyleMapping.ToDetail(id, req), ct);
    }
}

/// <summary>POST /api/room-styles/preview — the shell a set of bands composes to, previewed without saving
/// any of it. What the editor re-renders as bands are bound and knobs are turned.</summary>
[Operation(Area.Library, "Preview a draft room style without saving it")]
public sealed class RoomStyleDraftPreviewEndpoint(RoomStyleLibrary library)
    : Endpoint<RoomStyleSaveRequest, RoomStylePreviewDto>
{
    public override void Configure()
    {
        Post("/room-styles/preview");
        Description(b => b.AlsoPng(RoomStylePreview.PngViews));
    }

    public override async Task HandleAsync(RoomStyleSaveRequest req, CancellationToken ct)
    {
        var style = await library.ComposeDraftAsync(req, ct);
        var findings = RoomStyleLibrary.PaintFaults(req.Paint, out var unread).And(StylePaintFields.Check(style));
        Complaints.Unread(HttpContext, unread);
        if (await Refusals.StopAsync(HttpContext, 400, "invalid house style", findings, ct)) return;
        if (await this.SendStylePngAsync(style, ct)) return;
        await Send.OkAsync(RoomStylePreview.Views(style, footprint: HttpContext.Footprint(), part: HttpContext.Part()), ct);
    }
}

/// <summary>GET /api/room-styles/{id}/json — the room style assembled into the stamper's own JSON: the form
/// the export consumes and the form a map snapshots when it binds one.</summary>
[Operation(Area.Library, "Read a room style as the stamper reads it")]
public sealed class RoomStyleJsonEndpoint(RoomStyleLibrary library) : EndpointWithoutRequest<StyleJsonDto>
{
    public override void Configure() { Get("/room-styles/{id}/json"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var style = await library.ComposeAsync(Route<long>("id"), ct);
        if (style is null) { await Refusals.NotFoundAsync(HttpContext, "house", ct); return; }
        await Send.OkAsync(new StyleJsonDto(HouseStyleJson.Serialize(style)), ct);
    }
}

/// <summary>POST /api/room-styles/preview-snapshot — body is a serialized <c>HouseStyle</c>; returns the shell
/// it stamps. What a map's <b>bound</b> style is previewed through: the binding is a snapshot rather than a
/// library id, so the picture has to come from the snapshot too — reading the library row
/// would show what that row looks like now, which is exactly the drift the snapshot exists to prevent.</summary>
[Operation(Area.Library, "Preview a house style snapshot")]
public sealed class RoomStyleSnapshotPreviewEndpoint : EndpointWithoutRequest<RoomStylePreviewDto>
{
    public override void Configure()
    {
        Post("/room-styles/preview-snapshot");
        Description(b => b.Accepts<HouseStyle>("application/json").AlsoPng(RoomStylePreview.PngViews));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var json = await RawBody.ReadAsync(HttpContext, ct);
        try
        {
            var style = HouseStyleJson.Deserialize(json, out var unread);
            Complaints.Unread(HttpContext, unread);
            if (await this.SendStylePngAsync(style, ct)) return;
            await Send.OkAsync(RoomStylePreview.Views(style, footprint: HttpContext.Footprint(), part: HttpContext.Part()), ct);
        }
        catch (JsonException ex) { await Refusals.UnreadableAsync(HttpContext, "invalid room style JSON", ex, ct); }
    }
}

/// <summary>DELETE /api/room-styles/{id} — forget a room style (its bands cascade; the styles stay).</summary>
[OwnedRow]
[Operation(Area.Library, "Delete a room style")]
public sealed class RoomStyleDeleteEndpoint(RoomStyleStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/room-styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetAsync(Route<long>("id"), ct)), "house", ct))
            return;
        await store.DeleteAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}
