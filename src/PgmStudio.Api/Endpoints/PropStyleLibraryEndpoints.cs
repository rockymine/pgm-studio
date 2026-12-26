using PgmStudio.Build.Reading;
using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

// ── trees ─────────────────────────────────────────────────────────────────────────────────────────────
/// <summary>GET /api/tree-styles — the tree library, newest first, each drawn through the grower the export
/// runs. A tree is picked by what it looks like: seven woods differ in colour and seven species in shape, and
/// neither reads off a number.</summary>
[Operation(Area.Library, "List the tree styles, newest first")]
public sealed class TreeStyleListEndpoint(PropStyleLibrary library, BlockTextureStore textures) : EndpointWithoutRequest<List<TreeStyleSummary>>
{
    public override void Configure() { Get("/tree-styles"); }

    public override async Task HandleAsync(CancellationToken ct)
        => await Send.OkAsync((await library.ListTreesAsync(await textures.ForPicturesAsync(ct), ct))
            .Select(entry => Summary(entry.Row, LibraryCards.Offer(entry.Card))).ToList(), ct);

    private static TreeStyleSummary Summary(TreeStyleRow row, string card)
    {
        return PropStyleLibrary.TreeOf(row) switch
        {
            RecipeStyle copied => new(row.Id, row.Name, card, TreeForms.Copied, null, copied.Courses, copied.Builder),
            var species => new(row.Id, row.Name, card, TreeForms.Template, ((TreeStyle)species).Species, ((TreeStyle)species).Height, null),
        };
    }
}

[Operation(Area.Library, "Read one tree style")]
public sealed class TreeStyleGetEndpoint(PropStyleStore store) : EndpointWithoutRequest<TreeStyleDetail>
{
    public override void Configure() { Get("/tree-styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetTreeAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "tree recipe", ct); return; }
        await Send.OkAsync(PropStyleLibrary.ToDetail(row), ct);
    }
}

/// <summary>GET /api/tree-styles/{id}/json: the recipe as the decoration states it, for copies.</summary>
[Operation(Area.Library, "Read a tree style as the decoration states it")]
public sealed class TreeStyleDocumentEndpoint(PropStyleStore store) : EndpointWithoutRequest<StyleJsonDto>
{
    public override void Configure() { Get("/tree-styles/{id}/json"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetTreeAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "tree recipe", ct); return; }
        await Send.OkAsync(new StyleJsonDto(
            DressingJson.SerializeStyle(PropStyleLibrary.TreeOf(row))), ct);
    }
}

/// <summary>POST /api/tree-styles — file a tree recipe. 400 `DR-COPY` when a <c>copied</c> recipe states no
/// cut: a copied tree is one cut out of a world, and nothing but the cutter records one.</summary>
[Operation(Area.Library, "Save a tree style")]
public sealed class TreeStyleCreateEndpoint(PropStyleStore store) : Endpoint<TreeStyleSaveRequest, TreeStyleDetail>
{
    public override void Configure() { Post("/tree-styles"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(TreeStyleSaveRequest req, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListTreesAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        if (await Refusals.StopAsync(HttpContext, 400, "invalid tree style", PropStyleLibrary.Check(req), ct)) return;
        var row = PropStyleLibrary.RowOf(req);
        row.Id = await store.CreateTreeAsync(row, ct);
        await Send.OkAsync(PropStyleLibrary.ToDetail(row), ct);
    }
}

/// <summary>PUT /api/tree-styles/{id} — replace a tree recipe. Refuses the way
/// <see cref="TreeStyleCreateEndpoint"/> does, so a re-save of a copied recipe carries the cut its GET
/// answered.</summary>
[Operation(Area.Library, "Update a tree style")]
public sealed class TreeStyleUpdateEndpoint(PropStyleStore store) : Endpoint<TreeStyleSaveRequest, TreeStyleDetail>
{
    public override void Configure() { Put("/tree-styles/{id}"); Description(b => b.Refuses(404, 409)); }

    public override async Task HandleAsync(TreeStyleSaveRequest req, CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetTreeAsync(Route<long>("id"), ct)), "tree", ct))
            return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, Route<long>("id"),
            (await store.ListTreesAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        if (await Refusals.StopAsync(HttpContext, 400, "invalid tree style", PropStyleLibrary.Check(req), ct)) return;
        var id = Route<long>("id");
        var row = PropStyleLibrary.RowOf(req);
        if (!await store.UpdateTreeAsync(id, row, ct))
        { await Refusals.NotFoundAsync(HttpContext, "tree recipe", ct); return; }
        row.Id = id;
        await Send.OkAsync(PropStyleLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Preview a draft tree style without saving it")]
public sealed class TreeStyleDraftPreviewEndpoint(BlockTextureStore textures)
    : PropDraftPreviewEndpoint<TreeStyleSaveRequest>(textures, PropStyleLibrary.CardOf)
{
    public override void Configure() { Post("/tree-styles/preview"); }
}

/// <summary>Answers the card of a prop style as posted, storing nothing.</summary>
/// <param name="textures">Where the sprites come from.</param>
/// <param name="card">What draws the card of a draft.</param>
/// <param name="check">What a draft is refused for; absent, nothing.</param>
public abstract class PropDraftPreviewEndpoint<TDraft>(
    BlockTextureStore textures, Func<TDraft, PictureSprites, string> card, Func<TDraft, Findings>? check = null)
    : Endpoint<TDraft, StyleCardDto> where TDraft : notnull
{
    public override async Task HandleAsync(TDraft req, CancellationToken ct)
    {
        if (await Refusals.StopAsync(HttpContext, 400, "invalid draft", check?.Invoke(req) ?? Findings.None, ct)) return;
        await Send.OkAsync(new StyleCardDto(card(req, await textures.ForPicturesAsync(ct))), ct);
    }
}

/// <summary>DELETE /api/tree-styles/{id}. No question is asked, because nothing binds a recipe: a placement
/// names a key in its own document's registry, which the pull copied, so a map keeps its trees when the row
/// they were pulled from goes.</summary>
[OwnedRow]
[Operation(Area.Library, "Delete a tree style")]
public sealed class TreeStyleDeleteEndpoint(PropStyleStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/tree-styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetTreeAsync(Route<long>("id"), ct)), "tree", ct))
            return;
        await store.DeleteTreeAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}

// ── boulders ──────────────────────────────────────────────────────────────────────────────────────────
[Operation(Area.Library, "List the boulder styles, newest first")]
public sealed class BoulderStyleListEndpoint(PropStyleLibrary library, BlockTextureStore textures)
    : EndpointWithoutRequest<List<BoulderStyleSummary>>
{
    public override void Configure() { Get("/boulder-styles"); }

    public override async Task HandleAsync(CancellationToken ct)
        => await Send.OkAsync((await library.ListBouldersAsync(await textures.ForPicturesAsync(ct), ct))
            .Select(entry => new BoulderStyleSummary(entry.Row.Id, entry.Row.Name, LibraryCards.Offer(entry.Card))).ToList(), ct);
}

[Operation(Area.Library, "Read one boulder style")]
public sealed class BoulderStyleGetEndpoint(PropStyleStore store) : EndpointWithoutRequest<BoulderStyleDetail>
{
    public override void Configure() { Get("/boulder-styles/{id}"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetBoulderAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "boulder recipe", ct); return; }
        await Send.OkAsync(PropStyleLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Read a boulder style as the decoration states it")]
public sealed class BoulderStyleDocumentEndpoint(PropStyleStore store) : EndpointWithoutRequest<StyleJsonDto>
{
    public override void Configure() { Get("/boulder-styles/{id}/json"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var row = await store.GetBoulderAsync(Route<long>("id"), ct);
        if (row is null) { await Refusals.NotFoundAsync(HttpContext, "boulder recipe", ct); return; }
        await Send.OkAsync(new StyleJsonDto(
            DressingJson.SerializeStyle(PropStyleLibrary.BoulderOf(row))), ct);
    }
}

[Operation(Area.Library, "Save a boulder style")]
public sealed class BoulderStyleCreateEndpoint(PropStyleStore store)
    : Endpoint<BoulderStyleSaveRequest, BoulderStyleDetail>
{
    public override void Configure() { Post("/boulder-styles"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(BoulderStyleSaveRequest req, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, null,
            (await store.ListBouldersAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        if (await Refusals.StopAsync(HttpContext, 400, "invalid boulder style", PropStyleLibrary.Check(req), ct)) return;
        var row = PropStyleLibrary.RowOf(req);
        row.Id = await store.CreateBoulderAsync(row, ct);
        await Send.OkAsync(PropStyleLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Update a boulder style")]
public sealed class BoulderStyleUpdateEndpoint(PropStyleStore store)
    : Endpoint<BoulderStyleSaveRequest, BoulderStyleDetail>
{
    public override void Configure() { Put("/boulder-styles/{id}"); Description(b => b.Refuses(404, 409)); }

    public override async Task HandleAsync(BoulderStyleSaveRequest req, CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetBoulderAsync(Route<long>("id"), ct)), "boulder", ct))
            return;
        if (await LibraryNaming.RefusedAsync(HttpContext, req.Name, Route<long>("id"),
            (await store.ListBouldersAsync(ct)).Select(row => (row.Id, row.Name)), ct)) return;
        if (await Refusals.StopAsync(HttpContext, 400, "invalid boulder style", PropStyleLibrary.Check(req), ct)) return;
        var id = Route<long>("id");
        var row = PropStyleLibrary.RowOf(req);
        if (!await store.UpdateBoulderAsync(id, row, ct))
        { await Refusals.NotFoundAsync(HttpContext, "boulder recipe", ct); return; }
        row.Id = id;
        await Send.OkAsync(PropStyleLibrary.ToDetail(row), ct);
    }
}

[Operation(Area.Library, "Preview a draft boulder style without saving it")]
public sealed class BoulderStyleDraftPreviewEndpoint(BlockTextureStore textures)
    : PropDraftPreviewEndpoint<BoulderStyleSaveRequest>(textures, PropStyleLibrary.CardOf, PropStyleLibrary.Check)
{
    public override void Configure() { Post("/boulder-styles/preview"); }
}

[OwnedRow]
[Operation(Area.Library, "Delete a boulder style")]
public sealed class BoulderStyleDeleteEndpoint(PropStyleStore store) : EndpointWithoutRequest
{
    public override void Configure() { Delete("/boulder-styles/{id}"); Description(b => b.Refuses(409)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SeededRows.RefusedAsync(HttpContext, (await store.GetBoulderAsync(Route<long>("id"), ct)), "boulder", ct))
            return;
        await store.DeleteBoulderAsync(Route<long>("id"), ct);
        await Send.NoContentAsync(ct);
    }
}
