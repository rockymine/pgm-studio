using System.Text.Json;
using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Minecraft;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Row to answer for the library's patterns, and their cards.</summary>
internal static class ThemeLibraryMapping
{
    public static StyleDto ToDto(StyleRow row, PictureSprites sprites)
        => new(row.Id, row.Name, row.Kind, row.Params, LibraryCards.Offer(CardOf(row, sprites)), row.SeedKey is not null);

    /// <summary>A style's card, named by its kind and params. Params that do not form a material this build can
    /// draw list the row without a picture (<see cref="LibraryCards"/>), which is visibly the one to go and fix.</summary>
    public static LibraryCard CardOf(StyleRow row, PictureSprites sprites)
        => new(Drawings.Name($"card/style/{row.Kind}/{sprites.Identity}", row.Params), LibraryCard.Sprites,
            () => StylePreview.Card(row.Kind, TerrainThemeJson.DeserializeMaterial(row.Params), sprites.Set));

}

// ── styles ────────────────────────────────────────────────────────────────────

/// <summary>GET /api/styles[?kind=voronoi|noise|…] — the style library, newest first, optionally one kind
/// (the "show every voronoi" browse).</summary>
[Operation(Area.Library, "List the terrain styles, newest first")]
public sealed class StyleListEndpoint(ThemeStore store, BlockTextureStore textures) : EndpointWithoutRequest<List<StyleDto>>
{
    public override void Configure()
    {
        Get("/styles");
        Description(b => b.Reads(new QueryWord("kind", "Only the styles of one kind, a material's `kind`. Absent "
            + "lists them all.", [.. Words.Of(typeof(MaterialKind))])));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var kind = Query<string?>("kind", isRequired: false);
        var rows = await store.ListStylesAsync(string.IsNullOrWhiteSpace(kind) ? null : kind, ct);
        var sprites = await textures.ForPicturesAsync(ct);
        await Send.OkAsync(rows.Select(row => ThemeLibraryMapping.ToDto(row, sprites)).ToList(), ct);
    }
}

/// <summary>GET /api/styles/{id} — one style.</summary>
[Operation(Area.Library, "Read one terrain style")]
public sealed class StyleGetEndpoint(ThemeStore store, BlockTextureStore textures) : EndpointWithoutRequest<StyleDto>
{
    public override void Configure() { Get("/styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetStyleAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "pattern", ct); return; }
        await Send.OkAsync(ThemeLibraryMapping.ToDto(row, await textures.ForPicturesAsync(ct)), ct);
    }
}

/// <summary>POST /api/styles — save a new pattern. 400 (<c>LB1</c>) for one that lays a single block, which a
/// slot holds directly; 409 (<c>LB3</c>) for one the library already holds, naming the row that does.</summary>
[Operation(Area.Library, "Save a terrain style")]
public sealed class StyleCreateEndpoint(ThemeStore store, BlockTextureStore textures) : Endpoint<StyleSaveRequest, StyleDto>
{
    public override void Configure() { Post("/styles"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(StyleSaveRequest req, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListStylesAsync(ct: ct)).Select(row => (row.Id, row.Name)), ct)) return;
        if (await StyleSaving.RefusedAsync(HttpContext, store, req, self: null, ct)) return;
        var row = new StyleRow { Name = req.Name, Kind = req.Kind, Params = req.Params };
        row.Id = await store.CreateStyleAsync(row, ct);
        await Send.OkAsync(ThemeLibraryMapping.ToDto(row, await textures.ForPicturesAsync(ct)), ct);
    }
}

/// <summary>What saving a pattern refuses, for a new row and an edited one alike.</summary>
internal static class StyleSaving
{
    public static async Task<bool> RefusedAsync(
        HttpContext http, ThemeStore store, StyleSaveRequest req, long? self, CancellationToken ct)
    {
        if (await Refusals.StopAsync(http, 400, "not a pattern", LibraryGate.Pattern(req.Kind, req.Params), ct))
            return true;
        var content = ThemeLibrary.ContentOf(req.Params);
        var held = (await store.ListStylesAsync(ct: ct))
            .FirstOrDefault(style => style.Id != self && ThemeLibrary.ContentOf(style.Params) == content);
        if (held is null) return false;
        await Refusals.WriteAsync(http, 409, "pattern held",
            [new Finding(LibraryRules.PatternHeld,
                $"the request's pattern has the same material as library entry '{held.Name}', id {held.Id}",
                Field: "params", Subjects: [held.Name])], ct);
        return true;
    }
}

/// <summary>PUT /api/styles/{id}: replaces a style, refused as <see cref="StyleCreateEndpoint"/> refuses it.</summary>
[Operation(Area.Library, "Update a terrain style")]
public sealed class StyleUpdateEndpoint(ThemeStore store, BlockTextureStore textures) : Endpoint<StyleSaveRequest, StyleDto>
{
    public override void Configure() { Put("/styles/{id}"); Description(b => b.Refuses(404, 409)); }

    public override async Task HandleAsync(StyleSaveRequest req, CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetStyleAsync(Route<long>("id"), ct)), "pattern", ct))
            return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, Route<long>("id"),
            (await store.ListStylesAsync(ct: ct)).Select(row => (row.Id, row.Name)), ct)) return;
        var id = Route<long>("id");
        if (await StyleSaving.RefusedAsync(HttpContext, store, req, self: id, ct)) return;
        if (await store.UpdateStyleAsync(id, req.Name, req.Kind, req.Params, ct) == 0)
        { await Refusals.NotFoundAsync(HttpContext, "pattern", ct); return; }
        await Send.OkAsync(ThemeLibraryMapping.ToDto(
            new StyleRow { Id = id, Name = req.Name, Kind = req.Kind, Params = req.Params },
            await textures.ForPicturesAsync(ct)), ct);
    }
}

/// <summary>Forgets a pattern.</summary>
[OwnedRow]
[Operation(Area.Library, "Delete a terrain style")]
public sealed class StyleDeleteEndpoint(ThemeStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetStyleAsync(Route<long>("id"), ct)), "pattern", ct))
            return;
        await store.DeleteStyleAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}

// ── themes ────────────────────────────────────────────────────────────────────

[Operation(Area.Library, "List the themes, newest first")]
public sealed class ThemeListEndpoint(ThemeStore store, BlockTextureStore textures) : EndpointWithoutRequest<List<PaintSummary>>
{
    public override void Configure() { Get("/themes"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var sprites = await textures.ForPicturesAsync(ct);
        await Send.OkAsync((await store.ListThemesAsync(ct))
            .Select(row => new PaintSummary(row.Id, row.Name, LibraryCards.Offer(ThemeLibrary.CardOf(row, sprites)), row.Rules)).ToList(), ct);
    }
}

[Operation(Area.Library, "Read one theme")]
public sealed class ThemeGetEndpoint(ThemeStore store) : EndpointWithoutRequest<PaintDetail>
{
    public override void Configure() { Get("/themes/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await store.GetThemeAsync(Route<long>("id"), ct) is not { } row) { await Refusals.NotFoundAsync(HttpContext, "theme", ct); return; }
        await Send.OkAsync(ThemeLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Save a theme")]
public sealed class ThemeCreateEndpoint(ThemeStore store) : Endpoint<PaintSaveRequest, PaintDetail>
{
    public override void Configure() { Post("/themes"); Description(b => b.Refuses(400, 409)); }

    public override async Task HandleAsync(PaintSaveRequest req, CancellationToken ct)
    {
        if (await ReadAsync(HttpContext, store, req, null, ct) is not { } row) return;
        row.Id = await store.CreateThemeAsync(row, ct);
        await Send.OkAsync(ThemeLibrary.ToDetail(row), ct);
    }

    /// <summary>The row of a theme that is saved, or null when it is refused.</summary>
    internal static async Task<ThemeRow?> ReadAsync(HttpContext http, ThemeStore store, PaintSaveRequest req, long? self, CancellationToken ct) =>
        await PaintSaves.ReadAsync(http, req, self, (await store.ListThemesAsync(ct)).Select(row => (row.Id, row.Name)), ThemeFields.Check, ct) is { } paint
            ? ThemeLibrary.RowOf(req.Name, paint) : null;
}

[Operation(Area.Library, "Update a theme")]
public sealed class ThemeUpdateEndpoint(ThemeStore store) : Endpoint<PaintSaveRequest, PaintDetail>
{
    public override void Configure() { Put("/themes/{id}"); Description(b => b.Refuses(400, 404, 409)); }

    public override async Task HandleAsync(PaintSaveRequest req, CancellationToken ct)
    {
        var id = Route<long>("id");
        if (await SeededRows.RefusedAsync(HttpContext, await store.GetThemeAsync(id, ct), "theme", ct)) return;
        if (await ThemeCreateEndpoint.ReadAsync(HttpContext, store, req, id, ct) is not { } row) return;
        if (!await store.UpdateThemeAsync(id, row, ct)) { await Refusals.NotFoundAsync(HttpContext, "theme", ct); return; }
        row.Id = id;
        await Send.OkAsync(ThemeLibrary.ToDetail(row), ct);
    }
}

[OwnedRow]
[Operation(Area.Library, "Delete a theme")]
public sealed class ThemeDeleteEndpoint(ThemeStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/themes/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, await store.GetThemeAsync(Route<long>("id"), ct), "theme", ct)) return;
        await store.DeleteThemeAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}
