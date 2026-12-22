using PgmStudio.Build.Brushes;
using System.Numerics;
using System.Text.Json;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Minecraft;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Library;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Composition.Boards;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/blocks: every block of the game's version, with its numbers, both names, colour, groupings and what its data means.</summary>
[Operation(Area.Library, "List every block of the game's version")]
public sealed class BlockListEndpoint : EndpointWithoutRequest<List<BlockDto>>
{
    public override void Configure() { Get("/blocks"); }

    public override Task HandleAsync(CancellationToken ct) => Send.OkAsync(Listed, ct);

    private static readonly List<BlockDto> Listed =
    [
        .. Blocks.All.Select(block => new BlockDto(block.Id, block.Data, block.Name, block.Material, block.Hex,
            [.. Enum.GetValues<BlockTag>().Where(tag => BitOperations.IsPow2((int)tag) && block.Tags.HasFlag(tag)).Select(Word)],
            Word(block.Meaning))),
    ];

    private static string Word<T>(T value) where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}

/// <summary>GET /api/terrain/blocks — the blocks a terrain-paint material may be built from
/// (<see cref="TerrainPalette"/>), each with its id/data pair, display name, picker group and swatch colour.
/// The block picker reads it, so the colour a picker shows is the colour the export places.
///
/// <para><b>And what each one looks like</b>, per face (<see cref="BlockLook"/>): the sprite it wears, how
/// much that sprite varies, how many colours it is drawn from and how it is constructed. The swatch is one
/// number and says what a pixel of the block is worth; a caller choosing two blocks to put beside each other
/// is asking something the swatch cannot answer, and this is that answer. The two faces are given apart
/// because a theme paints two — the surface and rim buckets write the top, the wall and fill the side — so
/// blocks interchangeable in one bucket can be quite distinct in the other.</para></summary>
[Operation(Area.Library, "List the blocks a terrain material may use")]
public sealed class TerrainBlocksEndpoint : EndpointWithoutRequest<List<PaintBlockDto>>
{
    public override void Configure() { Get("/terrain/blocks"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(TerrainPalette.Paintable
            .Select(b => new PaintBlockDto(b.Id, b.Data, b.Name, b.Group, b.Hex, b.InFamily,
                                           Look(BlockLook.Top(b.Id, b.Data)),
                                           Look(BlockLook.Side(b.Id, b.Data)))).ToList(), ct);

    private static FaceLookDto? Look(FaceLook? face)
        => face is { } f ? new FaceLookDto(f.Texture, f.Contrast, f.Colours, f.Construction) : null;
}

/// <summary>GET /api/terrain/looks — the construction words a block's <c>construction</c> is drawn from,
/// each with what it means. Served rather than restated by every caller, for the same reason the block
/// palette is: a second copy on the far side of the wire is a vocabulary free to drift from the one the
/// table was measured under.</summary>
[Operation(Area.Library, "List the construction words a block is drawn from")]
public sealed class TerrainLooksEndpoint : EndpointWithoutRequest<List<LookFlagDto>>
{
    public override void Configure() { Get("/terrain/looks"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(BlockLook.Flags.Select(f => new LookFlagDto(f.Key, f.Value)).ToList(), ct);
}

/// <summary>GET /api/terrain/biomes — every biome 1.8 stores, each with the grass, foliage and water colours
/// it tints with and the biomes it is the same colour as. Served
/// rather than restated in the client for the reason the block palette is: the ids and their colours live in
/// <see cref="Biome"/>, and a second copy on the far side of the wire is a picker free to offer what the
/// export does not write.</summary>
[Operation(Area.Library, "List every biome with its colours")]
public sealed class TerrainBiomesEndpoint : EndpointWithoutRequest<List<BiomeOptionDto>>
{
    public override void Configure() { Get("/terrain/biomes"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(Biome.All
            .Select(entry => new BiomeOptionDto(entry.Id, entry.Name,
                $"#{BiomeTint.Of(entry.Id, TintChannel.Grass, 0, 0):x6}", $"#{entry.Foliage:x6}", $"#{entry.Water:x6}",
                [.. Biome.SharingTint(entry.Id).Select(other => other.Name)]))
            .ToList(), ct);
}

/// <summary>
/// GET /api/terrain/patterns — every material kind a theme may be built from, with what it does, the facts
/// about a cell it varies with, and its fields with their types and defaults
/// (<see cref="MaterialVocabulary"/>).
///
/// <para>Served for the reason <c>GET /api/objectives/vocabulary</c> is: the authoritative list is a set of
/// records in <c>PgmStudio.Minecraft</c>, which neither the Blazor client nor an agent can reach, and a copy
/// on the far side of the wire is exactly the drift it would exist to prevent. The fourteen kinds otherwise
/// appear only inside a refusal message, from which a caller learns that <c>turbulence</c> is a word the parser
/// accepts and never what it takes or what it draws.</para>
///
/// <para><b><c>reads</c> is the field worth reading first.</b> It says which fact about a cell a kind varies
/// with, and therefore where it is legible at all: a <c>wallRun</c> varies along the perimeter arc and is one
/// flat colour in the middle of a plateau; a <c>banded</c> stack pointed inward draws rings and answers its
/// fallback off a footprint; a <c>voronoi</c> reads position alone and works anywhere.</para>
///
/// <para>Map-independent and anonymous, like the block list beside it — choosing a pattern happens before
/// there is a map to choose it for.</para>
/// </summary>
[Operation(Area.Library, "List every material kind a theme may use")]
public sealed class TerrainPatternsEndpoint : EndpointWithoutRequest<List<MaterialKindDto>>
{
    public override void Configure() { Get("/terrain/patterns"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync([.. MaterialVocabulary.All.Select(kind => new MaterialKindDto(
            kind.Kind, kind.Name, kind.Summary,
            [.. kind.Reads.Select(fact => char.ToLowerInvariant(fact.ToString()[0]) + fact.ToString()[1..])],
            [.. kind.Fields.Select(f => new MaterialFieldDto(f.Name, f.Type, f.Required, f.Default, f.Choices))]))],
            ct);
}

/// <summary>The <c>?format=png&amp;view=…</c> half every preview endpoint shares: SVG-in-JSON is the default
/// the client renders inline, and <c>format=png</c> answers one named view as <c>image/png</c> bytes instead —
/// the form an agent saves and looks at. The view names are each endpoint's own; a name it does not have is a
/// 400 naming the ones it does.</summary>
internal static class PngAnswer
{
    /// <summary>The three query words this surface reads. Named here because the processor that publishes
    /// them and the reader that acts on them must spell them the same way.</summary>
    internal const string Format = "format", View_ = "view", Scale = "scale";

    /// <summary>The largest magnification a caller may ask for. A scale is pixels, not detail, and a picture
    /// nobody can open is the same as no picture.</summary>
    internal const int MaxScale = 8;

    public static bool Wanted(HttpContext http) =>
        string.Equals(http.Request.Query[Format], "png", StringComparison.OrdinalIgnoreCase);

    public static string View(HttpContext http, string fallback) =>
        http.Request.Query[View_].FirstOrDefault() ?? fallback;

    /// <summary>How many times its own size the picture is drawn at, 1 where none was asked for. Anything
    /// that is not a number in range reads as 1 rather than refusing: a magnification is a way of looking at
    /// the answer, not part of the question, so a bad one costs a bigger picture and not the picture.</summary>
    public static int ScaleOf(HttpContext http) =>
        int.TryParse(http.Request.Query[Scale].FirstOrDefault(), out var asked)
            ? Math.Clamp(asked, 1, MaxScale)
            : 1;

    /// <summary>
    /// Answer this request as a PNG if one was asked for, and say whether it did.
    ///
    /// <para><paramref name="draw"/> maps a view name and a scale to bytes, and answers null for a name it
    /// does not have — the only refusal this surface has. It is written here rather than by each caller
    /// because the caller that resolves the name is this one: a view outside the closed set the endpoint
    /// draws is <c>RQ1</c> like any other parameter fault.</para>
    ///
    /// <para><paramref name="views"/> is that closed set, first being the one drawn unasked. It is the same
    /// array the schema publishes as the <c>view</c> parameter's enum, so what the refusal names and what the
    /// document names cannot drift apart.</para>
    /// </summary>
    public static async Task<bool> AnsweredAsync(
        HttpContext http, string[] views, Func<string, int, byte[]?> draw, CancellationToken ct)
    {
        if (!Wanted(http)) return false;

        var view = View(http, views[0]);
        if (draw(view, ScaleOf(http)) is { } png)
        {
            http.Response.ContentType = "image/png";
            await http.Response.Body.WriteAsync(png, ct);
            return true;
        }

        await Refusals.UnreadableAsync(http, "no such view",
            $"view '{view}' is not one of {string.Join(", ", views)}",
            ct, field: View_);
        return true;
    }
}

/// <summary>POST /api/terrain/material-preview — body is one serialized <c>TerrainMaterial</c>; returns both
/// views of it (top-down and cut open). What a style editor re-renders on every edit — see
/// <see cref="StylePreview"/> for why one material needs two views. <c>?format=png&amp;view=plan|section</c>
/// answers that one view as PNG bytes instead.</summary>
[Operation(Area.Library, "Preview a terrain material")]
public sealed class MaterialPreviewEndpoint(BlockTextureStore textures) : EndpointWithoutRequest<MaterialPreviewDto>
{
    public override void Configure()
    {
        Post("/terrain/material-preview");
        Description(b => b.Accepts<TerrainMaterial>("application/json").AlsoPng(StylePreview.MaterialPngViews));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var json = await RawBody.ReadAsync(HttpContext, ct);
        try
        {
            var material = TerrainThemeJson.DeserializeMaterial(json, out var unread);
            Complaints.Unread(HttpContext, unread);
            if (await PngAnswer.AnsweredAsync(HttpContext, StylePreview.MaterialPngViews,
                    (view, scale) => StylePreview.MaterialPng(material, view, scale), ct)) return;
            await Send.OkAsync(StylePreview.Views(material, (await textures.ForPicturesAsync(ct)).Set), ct);
        }
        catch (JsonException ex) { await Refusals.UnreadableAsync(HttpContext, "invalid material JSON", ex, ct); }
    }
}

/// <summary>POST /api/terrain/theme-preview — body is a serialized terrain-paint theme (a <c>TerrainTheme</c>
/// JSON); returns the sample plateau painted with it and cut open, plus a top-down swatch per themeable bucket,
/// so a theme editor previews the whole finish and each brush as it is edited.</summary>
[Operation(Area.Library, "Preview a terrain theme")]
public sealed class ThemePreviewEndpoint(BlockTextureStore textures) : EndpointWithoutRequest<ThemePreviewDto>
{
    public override void Configure()
    {
        Post("/terrain/theme-preview");
        Description(b => b.Accepts<TerrainTheme>("application/json").AlsoPng(StylePreview.ThemePngViews));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var json = await RawBody.ReadAsync(HttpContext, ct);
        try
        {
            var theme = TerrainThemeJson.Deserialize(json, out var unread);
            if (await PngAnswer.AnsweredAsync(HttpContext, StylePreview.ThemePngViews,
                    (view, scale) => StylePreview.ThemePng(theme, view, scale), ct)) return;
            await Send.OkAsync(StylePreview.ThemeViews(theme, (await textures.ForPicturesAsync(ct)).Set), ct);
        }
        catch (JsonException ex) { await Refusals.UnreadableAsync(HttpContext, "invalid theme JSON", ex, ct); }
    }
}

/// <summary>POST /api/terrain/prop-preview — one placed prop and the terrain finish it stands on; returns a
/// sample patch the pass actually dressed, from above and cut open. The theme is part of the request because
/// what the paint leaves on top is what decides whether flora grows at all and what a path may repaint.</summary>
[Operation(Area.Library, "Preview a prop on the ground it stands on")]
public sealed class PropPreviewEndpoint : Endpoint<PropPreviewRequest, DressingPreviewDto>
{
    public override void Configure()
    {
        Post("/terrain/prop-preview");
        Description(b => b.AlsoPng(DressingPreview.PngViews));
    }

    public override async Task HandleAsync(PropPreviewRequest req, CancellationToken ct)
    {
        PlacedProp prop;
        try { prop = DressingJson.DeserializeProp(req.PropJson); }
        // The reader's own finding, which names the rule and the field — the same one the sketch preview and
        // the export answer for a prop document, so the three cannot disagree about what a malformed one is.
        catch (DressingParseException fault)
        {
            await Refusals.WriteAsync(HttpContext, 400, "prop document invalid", [fault.Finding], ct);
            return;
        }

        TerrainTheme theme;
        try { theme = PropOptionEndpoints.ThemeOf(req.ThemeJson); }
        catch (JsonException fault)
        {
            await Refusals.UnreadableAsync(HttpContext, "malformed theme JSON", fault, ct, member: "themeJson");
            return;
        }

        // A building whose wings make no building is refused here with the same HJ/HP findings the build
        // acts on — a preview that draws what the dressing pass then silently drops would certify exactly
        // the prop most in need of the warning.
        if (prop is HouseProp house && house.Check() is { Refuses: true } faults)
        {
            await Refusals.WriteAsync(HttpContext, 400, "prop is no building", faults.Refusals, ct);
            return;
        }

        if (await PngAnswer.AnsweredAsync(HttpContext, DressingPreview.PngViews,
                (view, scale) => DressingPreview.Png(prop, theme, view, scale), ct)) return;
        await Send.OkAsync(DressingPreview.Views(prop, theme), ct);
    }
}

/// <summary>The three pickers a prop inspector offers, each drawn by the pass rather than described: GET
/// /api/terrain/stroke-styles, /api/terrain/boulder-forms, /api/terrain/species. Every card is the real
/// algorithm at card size, so a picker can never offer a look the export does not produce.
/// <para>Each takes the theme as a query parameter for the same reason the preview takes it in its body — a
/// gravel path on grass and the same path on sand are different pictures.</para></summary>
internal static class PropOptionEndpoints
{
    public static TerrainTheme ThemeOf(string? json)
        => string.IsNullOrWhiteSpace(json) ? TerrainTheme.Default : TerrainThemeJson.Deserialize(json);

    /// <summary>The material the author already chose for the prop, so a card shows <em>their</em> road or rock
    /// rather than a stock one. A blob that will not parse falls back rather than failing the picker: a card is
    /// a picture of a shape, and a shape is still worth showing in the wrong colour.</summary>
    public static TerrainMaterial MaterialOf(string? json, TerrainMaterial fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        try { return TerrainThemeJson.DeserializeMaterial(json); }
        catch (JsonException) { return fallback; }
    }
}

/// <summary>GET /api/terrain/stroke-styles — the five ways a stroke paves the ground it crosses, each drawn.</summary>
[Operation(Area.Library, "Draw the ways a stroke paves the ground")]
public sealed class StrokeStyleCardsEndpoint : EndpointWithoutRequest<List<PropOptionDto>>
{
    public override void Configure()
    {
        Get("/terrain/stroke-styles");
        Description(b => b.Reads(new QueryWord("pave", "The material the stroke paves with, as material JSON, so each "
            + "card is drawn in the author's own. Absent, or one that will not read, draws gravel.")));
    }

    public override Task HandleAsync(CancellationToken ct)
    {
        var pave = PropOptionEndpoints.MaterialOf(
            Query<string>("pave", isRequired: false), new SolidMaterial(Blocks.Gravel));
        var template = new StrokeProp { Radius = 3, Seed = 5, Pave = pave };
        // A seeded finish, not the bare stone default: a prop card needs legible ground to read the prop against.
        return Send.OkAsync([.. DressingPreview.StrokeStyleCards(template, SeedFolder.Meadow)], ct);
    }
}

/// <summary>GET /api/terrain/fluid-forms — the three channel forms, each an actual dug channel seen from above.</summary>
[Operation(Area.Library, "Draw the channel forms")]
public sealed class FluidFormCardsEndpoint : EndpointWithoutRequest<List<PropOptionDto>>
{
    public override void Configure() { Get("/terrain/fluid-forms"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync([.. DressingPreview.FluidFormCards(
            new FluidProp { Radius = 3, Depth = 2, Seed = 5 }, SeedFolder.Meadow)], ct);
}

/// <summary>GET /api/terrain/boulder-forms — the four rock shapes, each an actual rock.</summary>
[Operation(Area.Library, "Draw the boulder forms")]
public sealed class BoulderFormCardsEndpoint : EndpointWithoutRequest<List<PropOptionDto>>
{
    public override void Configure()
    {
        Get("/terrain/boulder-forms");
        Description(b => b.Reads(new QueryWord("rock", "The material the boulder is made of, as material JSON, so "
            + "each card is drawn in the author's own. Absent, or one that will not read, draws stone.")));
    }

    public override Task HandleAsync(CancellationToken ct)
    {
        var rock = PropOptionEndpoints.MaterialOf(
            Query<string>("rock", isRequired: false), new SolidMaterial(Blocks.Stone));
        return Send.OkAsync([.. DressingPreview.BoulderFormCards(
            new BoulderProp { Seed = 3, Style = new BoulderStyle { Size = 3, Rock = rock } }, SeedFolder.Meadow)], ct);
    }
}

/// <summary>GET /api/terrain/species — every vanilla species, each built.</summary>
[Operation(Area.Library, "Draw every tree species")]
public sealed class TreeSpeciesEndpoint : EndpointWithoutRequest<List<PropOptionDto>>
{
    public override void Configure() { Get("/terrain/species"); }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync([.. DressingPreview.SpeciesCards(SeedFolder.Meadow)], ct);
}
