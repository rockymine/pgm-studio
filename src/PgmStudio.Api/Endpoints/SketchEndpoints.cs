using PgmStudio.Measures;
﻿using PgmStudio.Domain;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using FastEndpoints;
using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Api.Access;
using PgmStudio.Analysis.Footprint;
using PgmStudio.Analysis.Playability;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Geom.Relief;
using PgmStudio.Minecraft;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Houses;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Endpoints;

/// <summary>POST /api/sketch — originate a sketch: create a draft (geometry-less) map + its layout artifact.
/// Returns the slug, a fresh random id unless the body states one; the client navigates to
/// <c>/maps/{slug}/sketch</c>. Body: optional {name}, optional {slug} and an
/// optional working frame {width, depth, mode, centerX, centerZ}. When a frame is given the layout is seeded
/// with a <c>setup</c> (origin-centred bbox + symmetry centre + mode) so the editor frames the canvas on
/// open; without one the layout is empty {} and the editor falls back to its landscape default on load.</summary>
[Operation(Area.Sketch, "Start a new sketch map")]
public sealed class SketchCreateEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest<OriginatedDto>
{
    public override void Configure()
    {
        Post("/sketch");
        Description(b => b.Accepts<SketchOriginateRequest>("application/json"));
    }

    // The default footprint: 2-team landscape (120×80), origin-centred, rotational symmetry — the same
    // default the editor/bridge use, applied to any frame field the body leaves out.
    private const double DefaultWidth = 120, DefaultDepth = 80;
    private const string DefaultMode = SymmetryModes.Rot180;

    public override async Task HandleAsync(CancellationToken ct)
    {
        var name = DraftDiscard.SketchName;
        string? statedSlug = null;
        var hasFrame = false;
        double width = DefaultWidth, depth = DefaultDepth, centerX = 0, centerZ = 0;
        var mode = DefaultMode;
        try
        {
            using var doc = await JsonDocument.ParseAsync(HttpContext.Request.Body, cancellationToken: ct);
            var root = doc.RootElement;
            if (root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                && n.GetString() is { } s && !string.IsNullOrWhiteSpace(s)) name = s.Trim();
            if (root.TryGetProperty("slug", out var stated) && stated.ValueKind == JsonValueKind.String) statedSlug = stated.GetString();
            if (root.TryGetProperty("width", out var w) && w.ValueKind == JsonValueKind.Number) { width = w.GetDouble(); hasFrame = true; }
            if (root.TryGetProperty("depth", out var d) && d.ValueKind == JsonValueKind.Number) { depth = d.GetDouble(); hasFrame = true; }
            if (root.TryGetProperty("mode", out var m) && m.ValueKind == JsonValueKind.String
                && m.GetString() is { } mm && SymmetryModes.All.Contains(mm)) { mode = mm; hasFrame = true; }
            if (root.TryGetProperty("centerX", out var cx) && cx.ValueKind == JsonValueKind.Number) { centerX = cx.GetDouble(); hasFrame = true; }
            if (root.TryGetProperty("centerZ", out var cz) && cz.ValueKind == JsonValueKind.Number) { centerZ = cz.GetDouble(); hasFrame = true; }
        }
        catch { /* empty / invalid body → default name, no frame */ }

        var (mapId, slug) = await MapOrigin.UnderFreeSlugAsync(
            repo, statedSlug, name, MapProgress.Sketch, await Callers.OriginatorOfAsync(HttpContext), ct);
        var seed = Seed(hasFrame ? Math.Max(16, width) : null, Math.Max(16, depth), mode, centerX, centerZ);
        await artifacts.SaveAsync(mapId, ArtifactKind.SketchLayoutJson, seed, ct);
        await Send.OkAsync(new OriginatedDto(slug), ct);
    }

    /// <summary>The layout a fresh board starts as: its ground layer, and the working frame where one was
    /// given. A board is a stack, and a flat one is a stack of one — so the ground is written here rather
    /// than invented by whichever surface draws on the board first, which is what left an API-made board
    /// with no layer to draw on and a browser-made one with a random id for its ground.</summary>
    private static byte[] Seed(double? width, double depth, string mode, double centerX, double centerZ)
    {
        double hx = (width ?? 0) / 2, hz = depth / 2;
        return JsonSerializer.SerializeToUtf8Bytes(new SketchLayout
        {
            Setup = width is null ? null : new SketchSetup
            {
                Bbox = new SketchBbox { MinX = -hx, MaxX = hx, MinZ = -hz, MaxZ = hz },
                Center = new SketchCenter { Cx = centerX, Cz = centerZ },
                MirrorMode = mode,
            },
            Layers = [SketchLayer.Ground()],
        }, Sparse);
    }

    /// <summary>The layout reader's own options, writing only what the seed states — a fresh board carries a
    /// frame and a ground layer, and a key spelled <c>null</c> is a statement the board has not made.</summary>
    private static readonly JsonSerializerOptions Sparse = new(SketchLayout.Json)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}

/// <summary>GET /api/map/{slug}/sketch — the stored sketch layout (the JS-origin blob) with the map's play
/// rooms drawn in from its intent (<see cref="RoomShapes.Project"/>), or {} if none.</summary>
[Operation(Area.Sketch, "Read the sketch layout")]
public sealed class SketchGetEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/sketch");
        // Declared rather than sent as the record: the blob is answered exactly as it was stored, and
        // re-serialising it through SketchLayout would drop whatever the reader has no field for — which is
        // the loss RQ3 exists to report on the way in, not to cause on the way out.
        Description(b => b.Produces<SketchLayout>(200, "application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var data = await artifacts.LoadLayoutAsync(map.Id, ct);
        if (await artifacts.RevisionAsync(map.Id, ArtifactKind.SketchLayoutJson, ct) is { } revision)
            Revisions.Answer(HttpContext, revision);
        await Send.OkAsync(JsonSerializer.Deserialize<JsonElement>(data ?? "{}"u8.ToArray()), ct);
    }
}

/// <summary>PUT /api/map/{slug}/sketch — replace the stored layout blob (the bridge's getState()).
///
/// <para><b>A drawing in progress is stored whatever it says.</b> The board's own geometry is checked here
/// and every finding rides back as a complaint, refusals included: a sketch is the author's working document,
/// and the orders an edit arrives in run through states the finished board would not allow — a floor drawn
/// under a hole before the hole goes, a wall raised before the ground it stands on. Refusing the store there
/// loses the work, and the client cannot even see that it did. <see cref="SketchFinishEndpoint"/> is where
/// the same check becomes fatal, which is the stage that declares the drawing done.</para>
///
/// <para><b>A room shape in the body is the picture <see cref="SketchGetEndpoint"/> drew, and is stored as
/// its record.</b> The room is the intent's, so the rectangle is dropped and what the shape states about the
/// ground under it — its height, its relief scope, its theme — is kept in <c>rooms</c> under its id
/// (<see cref="RoomShapes.Fold"/>).</para>
///
/// <para>400 `{error, findings}` when a bound <c>roomStyles.wool</c> or <c>roomStyles.spawn</c> fails
/// <see cref="HouseStyleValidation"/>. That one still refuses: a style snapshot enters the studio here and
/// nowhere else, so a wrong block or a see-through roof caught anywhere later is caught at export.</para></summary>
[Operation(Area.Sketch, "Replace the sketch layout")]
public sealed class SketchPutEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest<AppliedDto>
{
    public override void Configure()
    {
        Put("/map/{slug}/sketch");
        Description(b => b.Accepts<SketchLayout>("application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var bytes = await RawBody.BytesAsync(HttpContext, ct);
        var layoutJson = Encoding.UTF8.GetString(bytes);
        var findings = SketchMaterialGate.Check(layoutJson);
        if (await Refusals.StopAsync(HttpContext, 400, "invalid style or theme", findings, ct)) return;

        // The document's own gate, read but never fatal: the layout is stored and the author is told what
        // will not be built, which is what a working document owes them. It reads the board with its rooms,
        // which is the board the build makes.
        Complaints.Unread(HttpContext, layoutJson, SketchLayout.Stated(layoutJson));
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var document = SketchLayoutCheck.Check(SketchLayout.Stated(RoomShapes.Project(layoutJson, intent)));
        Complaints.Add(HttpContext, document.AsComplaints());

        var written = await DocumentWrite.StoreAsync(artifacts, map.Id, ArtifactKind.SketchLayoutJson,
            "sketch layout", Encoding.UTF8.GetBytes(RoomShapes.Fold(layoutJson)), Revisions.Expected(HttpContext), ct);
        if (written.Refusal is { } refusal) { await Refusals.WriteAsync(HttpContext, refusal, ct); return; }

        Revisions.Answer(HttpContext, written.Revision!.Value);
        await Send.OkAsync(new AppliedDto(), ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/paint — the sketch's terrain paint as a palette-indexed block-pixel
/// payload under <c>pixels</c> (<c>xs</c>/<c>zs</c>/<c>palette</c>/<c>color_idx</c> + bounds), which the client expands into the
/// <c>colors</c> array the block-overlay bitmap path already decodes, and under <c>rules</c> the columns each paint
/// rule lays and the columns it meets where an earlier rule lays (<see cref="PgmStudio.Build.Painting.PaintRuleClaims"/>). The body is the <em>live</em> layout — the
/// bridge's <c>getState()</c>, not the stored blob — so the overlay tracks unsaved edits; the stored intent
/// supplies team ownership, which is what a team-tinted material reads. Empty payload when nothing is
/// drawn; 400 on unparseable JSON.</summary>
[CostlyRead]
[Operation(Area.Sketch, "Paint the posted layout as block pixels")]
public sealed class SketchPaintEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest<SketchPaintDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/paint");
        Description(b => b.Accepts<SketchLayout>("application/json").Refuses(400, 404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var layoutJson = await RawBody.ReadAsync(HttpContext, ct);

        Complaints.Add(HttpContext, SketchLayoutCheck.Check(layoutJson).AsComplaints());

        TerrainPreview.SketchPaint painted;
        try { painted = TerrainPreview.SketchPaintCells(layoutJson, await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct),
                                                        await artifacts.LoadPlacesAsync(map.Id, ct)); }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(HttpContext, "could not paint layout", fault, ct); return; }

        // Grass, leaves and water take the colour of the ground they stand on, so the swatch is the block's
        // and the column's biome together — which is what makes a painted biome visible in the studio at all.
        await Send.OkAsync(new SketchPaintDto(painted.Cells.Count == 0
            ? BlockPixels.EmptyPixels()
            : BlockPixels.PalettePixels(painted.Cells, cell => BlockPalette.Hex(
                  cell.BlockId, cell.BlockData, painted.BiomeAt(cell.X, cell.Z), cell.X, cell.Z)),
            [.. painted.Rules.Select(claim => new PaintRuleClaimDto(claim.Rule, claim.Columns, claim.Shadowed, claim.Runs))]), ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/columns — the whole built world as per-column runs, which is what the
/// 3-D preview draws (docs/tools/sketch.md). The body is the <em>live</em> layout, the same as the paint and
/// contour previews take, and the stored intent rides along so the structures a map has stated are standing in
/// the picture.
///
/// <para><c>?step=N</c> reads the ground after the first N modifiers that are not switched off (0 is the shapes
/// alone), which is how the stack is stepped through.</para>
///
/// <para>This is the paint overlay widened from the surface to the whole column. That preview resolves every
/// block and then keeps only each column's top because resolving the rest was the bulk of the call; here the
/// rest is the answer, so nothing is thrown away. The cost is the build, seconds on a full board, which is why
/// the client fetches this on entering the preview and not on every edit; the answer is kept with the world
/// (<see cref="SketchPreviews"/>), so a board previewed again unchanged is read rather than checked and walked
/// again.</para>
///
/// <para>A map begun in Sketch has no intent, and an empty one is the right answer rather than a gap: it
/// states no objectives, so a preview showing none is showing what is there. 400 on a layout that cannot be
/// built.</para>
///
/// <para><b>What did not land comes back with what did</b>, under <c>warnings</c>: every prop the dressing
/// pass declined, as a <c>DR-*</c> finding naming the rule, the cell and the prop. The build succeeded, so
/// these are complaints rather than refusals — but a caller looking at a preview with no tree in it needs to
/// be told the tree was declined, not left to notice.</para></summary>
[CostlyRead]
[Queued]
[Operation(Area.Sketch, "Build the posted layout as column runs for the preview")]
public sealed class SketchColumnsEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest<WorldColumnsDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/columns");
        Description(b => b.Accepts<SketchLayout>("application/json").Refuses(400, 404, 422).Reads(StepQuery.Word));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var layoutJson = StepQuery.Cut(await RawBody.ReadAsync(HttpContext, ct), Query<int?>("step", isRequired: false));

        SketchLayout? layout;
        try { layout = SketchLayout.Stated(layoutJson); }
        catch (JsonException fault)
        { await Refusals.UnreadableAsync(HttpContext, "invalid layout", fault, ct); return; }

        SketchPreview preview;
        try
        {
            var built = BuiltWorlds.Of(layoutJson, await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct),
                                       placesJson: await artifacts.LoadPlacesAsync(map.Id, ct));
            preview = SketchPreviews.Of(built, layout);
            Complaints.Add(HttpContext, preview.Layout.AsComplaints());
            Complaints.Add(HttpContext, built.Declines);
            Complaints.Add(HttpContext, preview.Goals.AsComplaints());
            Complaints.Add(HttpContext, preview.Sites);
        }
        // A dressing document that will not read is refused by name, exactly as the export refuses it — the
        // preview and the export cannot disagree about what a malformed prop list is.
        catch (DressingParseException fault)
        { await Refusals.WriteAsync(HttpContext, 422, "dressing document invalid", [fault.Finding], ct); return; }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(HttpContext, "could not build layout", fault, ct); return; }

        await Send.OkAsync(preview.Columns, ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/dressing — what the dressing pass would place, run against the posted
/// layout and stopped before anything is written. The body is the <em>live</em> layout, the same as the paint
/// preview and the columns read take.
///
/// <para>A prop's placement is computed inside the pass and reachable only by building and exporting a world,
/// so a keep-out has to be reasoned about instead: how wide is the band, where does the seed put the gaps,
/// which cells does a worn stroke actually keep. Every one of those is a guess, and the correction loop for a
/// guess is drive, read the declines, move the prop. This answers the claim itself — per prop the columns it
/// covers, where it rests and the height it resolved to, and every decline as the <c>DR-*</c> finding it
/// draws — off the same pass the export runs, so what it says is what will happen.</para>
///
/// <para>The cost is the build, roughly a second on a full board, which is why this is asked for rather than
/// pushed. 422 on a dressing document that will not read; a layout that cannot be built is drawn anyway and
/// its findings ride back as complaints, by the same names
/// the export refuses them under.</para></summary>
[CostlyRead]
[Queued]
[Operation(Area.Sketch, "Say what the dressing pass would place")]
public sealed class SketchDressingEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<DressingRunDto>
{
    /// <summary>How many of a prop's columns are named. A stroke over a long board covers thousands and a
    /// keep-out is measured near its ends and its bends; a caller needing every cell can read the provenance
    /// sidecar off a build.</summary>
    private const int NamedCells = 100;

    public override void Configure()
    {
        Post("/map/{slug}/sketch/dressing");
        Description(b => b.Accepts<SketchLayout>("application/json").AlsoText().Refuses(400, 404, 422));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        if (await DressedBoard.OfAsync(HttpContext, map.Id, artifacts, ct) is not { } board) return;
        var (built, layoutJson, raster) = board;

        // The height each prop resolved to, read off the world this pass just built rather than re-derived
        // from the document: a second derivation is free to disagree with the one that placed the blocks.
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var column in PgmStudio.Minecraft.Anvil.WorldColumns.Of(built.World))
            if (column.Runs.Count > 0) tops[(column.X, column.Z)] = column.Runs.Max(run => run.YTopCourse);

        var props = built.Dressing.Placements.Select(claim =>
        {
            var seat = claim.Cells.Count > 0 ? claim.Cells[0] : (X: 0, Z: 0);
            return new DressingPropDto(
                claim.Owner.Kind, claim.Owner.Unit, claim.Owner.Image,
                PgmStudio.World.ColumnClaim.BuiltBy(claim.Owner) ? "structure" : "prop",
                claim.Cells.Count, seat.X, seat.Z, tops.GetValueOrDefault(seat, 0),
                [.. claim.Cells.Take(NamedCells).Select(cell => new CellDto(cell.X, cell.Z))]);
        }).ToList();

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, ClaimRaster.Render(raster, props.Count, built.Dressing.Declines), ct);
            return;
        }

        var claims = new ClaimRasterDto(
            new Bounds2dDto(raster.MinX, raster.MinZ, raster.MinX + raster.Width - 1, raster.MinZ + raster.Height - 1),
            raster.Width, raster.Height, ClaimRaster.Classes, raster.Rows);
        await Send.OkAsync(new DressingRunDto(
            props, built.Dressing.Declines, props.Sum(prop => prop.Cells), claims), ct);
    }
}

/// <summary>The board a posted layout builds and what the dressing pass would say about every cell of it —
/// the one build the preview and the seat read both take, so a placement and the ground it is looked up on
/// cannot come from two boards. Null where the refusal has already been written to the response.</summary>
internal static class DressedBoard
{
    public static async Task<(BuiltWorld Built, string LayoutJson, ClaimRaster.Grid Claims)?> OfAsync(
        HttpContext http, long mapId, MapArtifactStore artifacts, CancellationToken ct)
    {
        var layoutJson = await RawBody.ReadAsync(http, ct);

        Findings document;
        try { document = SketchLayoutCheck.Check(layoutJson); }
        catch (JsonException fault)
        { await Refusals.UnreadableAsync(http, "invalid layout", fault, ct); return null; }
        Complaints.Add(http, document.AsComplaints());

        BuiltWorld built;
        try
        {
            built = BuiltWorlds.Of(layoutJson,
                await artifacts.LoadJsonOrEmptyAsync<MapIntent>(mapId, ArtifactKind.MapIntentJson, ct),
                placesJson: await artifacts.LoadPlacesAsync(mapId, ct));
        }
        catch (DressingParseException fault)
        { await Refusals.WriteAsync(http, 422, "dressing document invalid", [fault.Finding], ct); return null; }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(http, "could not build layout", fault, ct); return null; }

        return (built, layoutJson, Claims(built, layoutJson));
    }

    /// <summary>What the dressing pass says about every cell of <paramref name="built"/>: each placement's claim
    /// and what the pass keeps clear, by the same two functions the pass itself asks a candidate site, read off
    /// the resolved intent — the goals' boxes as the build actually stamped them.</summary>
    public static ClaimRaster.Grid Claims(BuiltWorld built, string layoutJson) =>
        ClaimRaster.Read(OnGround(built), built.Surface,
            DressingScope.KeptClearAt(built.Provenance, built.Surface, built.ResolvedIntent, built.Shells,
                SketchRasterizer.KeepClearCells(SketchLayout.Parse(layoutJson))),
            DressingScope.GoalClearanceAt(built.ResolvedIntent));

    private static List<PgmStudio.World.PlacementClaim> OnGround(BuiltWorld built)
    {
        var clear = HeightDifference.AtLeast(built.Provenance, 1);
        return [.. built.Dressing.Placements.Where(placement => !clear.Contains(placement.Owner))];
    }
}

/// <summary>POST /api/map/{slug}/sketch/seats — where a prop of a stated kind and footprint <b>may</b> stand,
/// which the five declines only ever answer backwards. The dressing pass refuses a placement for the ground
/// it rests on — a goal's clearance, the map's keep-out, another prop's claim, a route's standoff, no ground
/// at all — and every one of those is a predicate over a cell, so running them forwards over the whole board
/// answers where to put the thing instead of whether one guess landed.
///
/// <para>The footprint is a box, <c>width</c> by <c>depth</c> blocks, and a cell answers for the box laid
/// with its minimum corner there. A tree or a boulder is 1×1 at its trunk and needs no more; a building
/// states its <b>walls</b>, and the way past it is asked too (<c>DR-PASS</c>): the passage is measured from
/// the roof over those walls, and a candidate joins the group of any building standing within a passage of
/// it, exactly as the pass groups them. Its site is asked to be level (<c>DR-SLOPE</c>) against the style
/// <c>style</c> names — a house recipe in the posted layout's dressing, or the default building. What is
/// still the pass's to raise is named in the answer's <c>unasked</c>: <c>DR-CROSS</c> and <c>DR-WAY</c>, which
/// walk the board's routes and waypoints with the footprint taken out.</para>
///
/// <para>Body: the layout, as <c>sketch/dressing</c> takes it. The cost is the same build.</para></summary>
[CostlyRead]
[Queued]
[Operation(Area.Sketch, "Find where a prop of a given footprint may stand")]
public sealed class SketchSeatsEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<SeatsDto>
{
    /// <summary>The largest footprint worth asking about: a building is capped at 20×20 by `ST9`, and a box
    /// wider than the board is a question with one answer.</summary>
    private const int WidestFootprint = 32;

    public override void Configure()
    {
        Post("/map/{slug}/sketch/seats");
        Description(b => b.Accepts<SketchLayout>("application/json").AlsoText().Refuses(400, 404, 422).Reads(
            new QueryWord("kind", "Whose placement rules to run — the standoff a route is kept at is the "
                + "kind's own. Absent runs `tree`'s.", [.. PlacedProp.Kinds]),
            new QueryWord("width", $"The footprint across, in blocks, 1 to {WidestFootprint}. Absent is 1. "
                + "For a building this is its walls: the roof over them reaches a block further, and the "
                + "passage beside it is measured from there.",
                Min: 1, Max: WidestFootprint),
            new QueryWord("depth", $"The footprint down, in blocks, 1 to {WidestFootprint}. Absent is "
                + "`width`, so one number asks about a square.", Min: 1, Max: WidestFootprint),
            new QueryWord("style", "For a building, the key of the house recipe in the posted layout's "
                + "`dressing.styles` it is built in: its height is what a site's rise is asked against "
                + "(`DR-SLOPE`). Absent is the default building.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var kind = Query<string?>("kind", isRequired: false) is { Length: > 0 } asked ? asked : ThingKinds.Tree;
        if (PlacedProp.PavingStandoffOf(kind) is not { } standoff)
        {
            await Refusals.WriteAsync(HttpContext, 422, "no such prop kind",
                [new Finding(RequestRules.NoSuchSubject,
                    $"the request's `kind` '{kind}' is not one of "
                    + string.Join(", ", PlacedProp.Kinds), Field: "kind")], ct);
            return;
        }

        var width = Math.Clamp(Query<int?>("width", isRequired: false) ?? 1, 1, WidestFootprint);
        var depth = Math.Clamp(Query<int?>("depth", isRequired: false) ?? width, 1, WidestFootprint);

        if (await DressedBoard.OfAsync(HttpContext, map.Id, artifacts, ct) is not { } board) return;

        ClaimRaster.Level? level = null;
        if (kind == ThingKinds.House)
        {
            var key = Query<string?>("style", isRequired: false);
            HouseStyle style = new();
            if (key is { Length: > 0 })
            {
                if (DressingScope.DocOf(board.LayoutJson).Styles.GetValueOrDefault(key) is not HouseStyleRef recipe)
                {
                    await Refusals.WriteAsync(HttpContext, 422, "no such house recipe",
                        [new Finding(RequestRules.NoSuchSubject,
                            $"the `style` of the request is '{key}', which names no recipe in `dressing.styles` of the layout",
                            Field: "style")], ct);
                    return;
                }
                style = recipe.Shell;
            }
            level = new ClaimRaster.Level(board.Built.Surface, SiteLevel.Limit(style));
        }
        var seating = ClaimRaster.Seat(board.Claims, kind, standoff, width, depth, level, SurfaceSoil.Of(board.Built));

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, ClaimRaster.RenderSeats(seating), ct);
            return;
        }

        await Send.OkAsync(new SeatsDto(
            new Bounds2dDto(seating.MinX, seating.MinZ,
                            seating.MinX + seating.Width - 1, seating.MinZ + seating.Height - 1),
            seating.Width, seating.Height, seating.Kind, seating.Standoff,
            seating.FootprintWidth, seating.FootprintDepth, seating.Rows, seating.Seats,
            [.. seating.Refused.Select(because => new SeatRefusalDto(because.Rule, because.Cells))],
            seating.Unasked, seating.SlopeLimit), ct);
    }
}

/// <summary>What the surface block at a cell is rooted in, for the one placement rule that reads it
/// (<c>DR-ROOT</c>): the block under the standing level of the built board, asked of the same world the
/// dressing pass writes into. A cell off the board is not soil, which refuses it as the ground rule would.
/// </summary>
internal static class SurfaceSoil
{
    public static Func<int, int, bool> Of(BuiltWorld built) => (x, z) =>
        built.Surface.TryGetValue((x, z), out var standing) && standing > 0
        && DressingPalette.RootsInto(built.World.GetBlock(x, standing - 1, z).Id);
}

/// <summary>POST /api/map/{slug}/sketch/probe-footprint — whether a ring stands on ground, asked of the
/// <b>rasterised</b> footprint the build actually produces rather than of a model of the coast rebuilt outside
/// the studio. The two disagree by a cell or two, and a cell or two is the whole failure: a lift with no
/// ground under it reads no terrain, falls back to the shape's own floor and stands a stub of cobble in open
/// void, which nothing declines because a shape is terrain and terrain over void is a spur.
///
/// <para>The ring is not a shape the layout carries — that is the point, since the question is asked before a
/// shape is built on it. The answer separates <c>void</c> past the coast from a <c>hole</c> the footprint
/// encloses: a hub's slots and a U-shaped room's notch are made by <b>arrangement</b>, so no region marks one
/// and a shape dropped on top fills in the gap the layout was composed to have, silently.</para>
///
/// <para>Body: <c>{ "layout": {…}, "ring": [[x, z], …] }</c>, three points or more. 422 on a ring with fewer,
/// on a layout that will not read, and on a board too large.</para></summary>
[CostlyRead]
[Operation(Area.Sketch, "Say whether a ring stands on ground")]
public sealed class SketchProbeFootprintEndpoint(MapRepository repo) : EndpointWithoutRequest<FootprintProbeDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/probe-footprint");
        Description(b => b.Accepts<FootprintProbe.Request>("application/json").Refuses(404, 422));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var body = await RawBody.ReadAsync(HttpContext, ct);
        string layoutJson;
        List<double[]> ring;
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (!root.TryGetProperty("layout", out var layout) || !root.TryGetProperty("ring", out var points)
                || points.ValueKind != JsonValueKind.Array)
            {
                await Refusals.UnreadableAsync(HttpContext, "invalid probe",
                    "the request's body lacks a `layout` or a `ring` array", ct);
                return;
            }
            layoutJson = layout.GetRawText();
            ring = [.. points.EnumerateArray()
                .Where(point => point.ValueKind == JsonValueKind.Array && point.GetArrayLength() >= 2)
                .Select(point => new[] { point[0].GetDouble(), point[1].GetDouble() })];
        }
        catch (Exception fault) when (fault is JsonException or InvalidOperationException or FormatException)
        { await Refusals.UnreadableAsync(HttpContext, "invalid probe", fault, ct); return; }

        // Three points is a triangle and the least a ring can be; two is a line, which covers no cell and
        // would answer "nothing stands on it" about a question nobody asked.
        if (ring.Count < 3)
        {
            await Refusals.WriteAsync(HttpContext, 422, "ring too short",
                [new Vocabulary.Finding(RequestRules.Unreadable,
                    $"the request's `ring` has {Wording.Count(ring.Count, "point")}, less than 3")], ct);
            return;
        }
        Complaints.Add(HttpContext, SketchLayoutCheck.Check(layoutJson).AsComplaints());

        FootprintProbe.Result probe;
        try { probe = FootprintProbe.Of(layoutJson, ring); }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(HttpContext, "could not read layout", fault, ct); return; }

        await Send.OkAsync(new FootprintProbeDto(
            probe.Cells, probe.Land, probe.Void, probe.Hole,
            [.. probe.VoidCells.Select(cell => new CellDto(cell.X, cell.Z))],
            [.. probe.HoleCells.Select(cell => new CellDto(cell.X, cell.Z))]), ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/relief — the contour overlay for the ground the posted layout builds,
/// one entry per group: its traced lines, its height range, and its bounds. Every group answers the surface the
/// build gives it (<see cref="SketchRasterizer.BuiltSurfaces"/>) with every layer stacked and every modifier run,
/// so ground shaped by anchor heights, a height mode, the modifier stack or a layer's own <c>base_y</c> is drawn
/// too. The body is the <em>live</em> layout, the same as the paint preview takes, so the overlay tracks unsaved
/// edits.
///
/// <para>The surface is the build's own, so a previewed surface cannot differ from the surface that gets built —
/// the only property that makes a preview worth drawing. Contours are traced from the <b>continuous</b> field
/// rather than the block one, because contouring a staircase returns the outlines of its treads instead of lines
/// of constant height. <c>?interval=</c> sets the spacing in blocks; a layout with no ground answers an empty
/// list rather than a 404, so the client can draw nothing through the same path. <c>?step=N</c> reads the ground
/// after the first N modifiers that are not switched off (0 is the shapes alone).</para></summary>
[CostlyRead]
[Operation(Area.Sketch, "Trace the contour lines of the posted layout")]
public sealed class SketchReliefEndpoint(MapRepository repo)
    : EndpointWithoutRequest<ReliefContoursDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/relief");
        Description(b => b.Accepts<SketchLayout>("application/json").Refuses(400, 404).Reads(
            StepQuery.Word,
            new QueryWord("interval", "The height between contours, in blocks. Absent, or not above 0, is 1.",
                Value: QueryValue.Number),
            new QueryWord("heights", "Answer each group's height field beside its contours. Absent answers the "
                + "contours alone.", Value: QueryValue.Flag)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var layoutJson = StepQuery.Cut(await RawBody.ReadAsync(HttpContext, ct), Query<int?>("step", isRequired: false));

        var interval = Query<double>("interval", isRequired: false);
        if (interval <= 0) interval = 1;

        Complaints.Add(HttpContext, SketchLayoutCheck.Check(layoutJson).AsComplaints());

        Dictionary<string, HeightField> built;
        try { built = SketchRasterizer.BuiltSurfaces(layoutJson); }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(HttpContext, "could not read layout", fault, ct); return; }

        // Points go out as one flat [x, z, x, z, …] run per line — see ContourLineDto. The surface goes with
        // them: contours say where the ground changes height and not which way, and the field they are traced
        // from is already in hand, so sending it costs the serialization and nothing else.
        var withHeights = Query<bool>("heights", isRequired: false);
        ReliefGroupContoursDto Entry(string group, HeightField field) => new(
            group, Solved: false, field.Min, field.Max,
            field.Footprint.MinX,
            field.Footprint.MinZ,
            field.Footprint.MinX + field.Footprint.Width - 1,
            field.Footprint.MinZ + field.Footprint.Depth - 1,
            [.. Contours.Of(field, interval).Select(line => new ContourLineDto(
                line.Level, line.Closed,
                [.. line.Points.SelectMany(point => new[] { point.X, point.Z })]))],
            withHeights ? Grid(field) : null);
        var groups = built.Select(entry => Entry(entry.Key, entry.Value)).ToList();

        await Send.OkAsync(new ReliefContoursDto(interval, groups), ct);
    }

    /// <summary>The field's block heights over its own box, row-major, with null where the footprint holds no
    /// land. The box is rectangular and a landmass is not, so the holes have to be in the answer rather than
    /// left for a reader to infer from a shape it does not have.</summary>
    private static IReadOnlyList<int?> Grid(HeightField field)
    {
        var footprint = field.Footprint;
        var cells = new int?[footprint.Width * footprint.Depth];
        for (var index = 0; index < cells.Length; index++)
            if (footprint.InsideAt(index)) cells[index] = field.Blocks[index];
        return cells;
    }
}

/// <summary>POST /api/map/{slug}/sketch/modifiers/changes — how many columns each modifier of the posted layout
/// moved, in the order they run: <c>{ "modifiers": [ { "id", "columns" } ] }</c>. A column counts for a
/// modifier when its top, rounded to a block, differs after that modifier's own run from what the modifiers
/// before it left; one switched off answers 0. The stack is run once for the whole list. The body is the
/// <em>live</em> layout, the same as the contour and columns reads take.</summary>
[CostlyRead]
[Operation(Area.Sketch, "Count the columns each modifier moved")]
public sealed class SketchModifierChangesEndpoint(MapRepository repo) : EndpointWithoutRequest<ModifierChangesDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/modifiers/changes");
        Description(b => b.Accepts<SketchLayout>("application/json").Refuses(400, 404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { }) return;

        var layoutJson = await RawBody.ReadAsync(HttpContext, ct);

        IReadOnlyList<(string Id, int Columns)> changes;
        try { changes = SketchRasterizer.ModifierChanges(SketchLayout.Parse(layoutJson)); }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(HttpContext, "could not read layout", fault, ct); return; }

        await Send.OkAsync(new ModifierChangesDto([.. changes.Select(change => new ModifierChangeDto(change.Id, change.Columns))]), ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/finish — rasterize the stored layout into the world geometry
/// artifacts (layer.parquet / groups.json / segments) so the draft flows into the Configure wizard.
/// 422 only if the layout rasterizes to no ground at all.
///
/// <para>It does <b>not</b> ask for two groups. A group is a connected landmass, not a side: over the 320
/// readable worlds of the destroy-the-monument corpus, 17% are a single group and 26% carry a single major
/// one, so the commonest shape in that category — one continent both teams stand on — is exactly what a
/// two-group floor rejected. Symmetry decides whether a board has two sides, and it is stated in the setup
/// rather than counted in the ground.</para></summary>
[Operation(Area.Sketch, "Turn the stored sketch into world geometry")]
public sealed class SketchFinishEndpoint(MapRepository repo, MapArtifactStore artifacts, WorldFeatureWriter writer)
    : EndpointWithoutRequest<SketchFinishedDto>
{
    public override void Configure() { Post("/map/{slug}/sketch/finish"); Description(b => b.Refuses(404, 422)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var finished = await SketchFinish.RunAsync(map.Id, repo, artifacts, writer, ct);
        if (finished.Refusal is { } refusal)
        {
            await Refusals.WriteAsync(HttpContext, refusal, ct);
            return;
        }

        // What the board names and does not have rides on the success — this is the last stage that can say so.
        Complaints.Add(HttpContext, finished.Complaints?.Complaints ?? []);
        await Send.OkAsync(new SketchFinishedDto(map.Slug, $"/maps/{map.Slug}/configure"), ct);
    }
}

