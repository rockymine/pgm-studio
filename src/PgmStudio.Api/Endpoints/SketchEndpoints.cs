using PgmStudio.Export.Authors;
using PgmStudio.Render.Colour;
using PgmStudio.Build.Builder;
using PgmStudio.Measures;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using FastEndpoints;
using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Api.Access;
using PgmStudio.Analysis.Playability;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Build;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Lay;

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
        double width = DefaultWidth, depth = DefaultDepth, centreX = 0, centreZ = 0;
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
            if (root.TryGetProperty("centerX", out var cx) && cx.ValueKind == JsonValueKind.Number) { centreX = cx.GetDouble(); hasFrame = true; }
            if (root.TryGetProperty("centerZ", out var cz) && cz.ValueKind == JsonValueKind.Number) { centreZ = cz.GetDouble(); hasFrame = true; }
        }
        catch { /* empty / invalid body → default name, no frame */ }

        var (mapId, slug) = await MapOrigin.UnderFreeSlugAsync(
            repo, statedSlug, name, MapProgress.Sketch, await Callers.OriginatorOfAsync(HttpContext), ct);
        await artifacts.SaveAsync(mapId, ArtifactKind.SketchLayoutJson, 
            Encoding.UTF8.GetBytes(LayoutText.Blank(hasFrame ? Math.Max(16, width) : null, Math.Max(16, depth))), ct);
        await artifacts.SaveAsync(mapId, ArtifactKind.MapIntentJson, JsonSerializer.SerializeToUtf8Bytes(
            new MapIntent { Symmetry = new Fold(FoldModes.Asked(mode), centreX, centreZ) }, MapArtifactStore.Json), ct);
        await Send.OkAsync(new OriginatedDto(slug), ct);
    }
}

/// <summary>GET /api/map/{slug}/sketch: the stored layout with the symmetry and the rooms of its intent drawn in, or {}.</summary>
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

/// <summary>PUT /api/map/{slug}/sketch: replaces the layout, and only a faulty style or material refuses it.</summary>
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
        var findings = MaterialCheck.Check(layoutJson);
        if (await Refusals.StopAsync(HttpContext, 400, "invalid style or theme", findings, ct)) return;

        // The document's own gate, read but never fatal: the layout is stored and the author is told what
        // will not be built, which is what a working document owes them. It reads the board with its rooms,
        // which is the board the build makes.
        Complaints.Unread(HttpContext, UnreadFields.OfLayout(layoutJson));
        Complaints.UnreadParts(HttpContext, layoutJson);
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var document = SketchLayoutCheck.Check(ProjectedLayout.Of(layoutJson, intent));
        Complaints.Add(HttpContext, document.AsComplaints());

        var written = await DocumentWrite.StoreAsync(artifacts, map.Id, ArtifactKind.SketchLayoutJson,
            "sketch layout", Encoding.UTF8.GetBytes(ProjectedLayout.Stored(layoutJson)), Revisions.Expected(HttpContext), ct);
        if (written.Refusal is { } refusal) { await Refusals.WriteAsync(HttpContext, refusal, ct); return; }

        Revisions.Answer(HttpContext, written.Revision!.Value);
        await Send.OkAsync(new AppliedDto(), ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/paint: the painted blocks of the posted layout as pixels, and what each paint rule lays.</summary>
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

        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var layoutJson = ProjectedLayout.Of(await RawBody.ReadAsync(HttpContext, ct), intent);

        Complaints.Add(HttpContext, SketchLayoutCheck.Check(layoutJson).AsComplaints());

        TerrainPreview.SketchPaint painted;
        try { painted = TerrainPreview.SketchPaintCells(layoutJson, intent,
                                                        await artifacts.LoadPlacesAsync(map.Id, ct)); }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(HttpContext, "could not paint layout", fault, ct); return; }

        // Grass, leaves and water take the colour of the ground they stand on, so the swatch is the block's
        // and the column's biome together — which is what makes a painted biome visible in the studio at all.
        await Send.OkAsync(new SketchPaintDto(painted.Cells.Count == 0
            ? BlockPixels.EmptyPixels()
            : BlockPixels.PalettePixels(painted.Cells, cell => BiomeColours.Hex(
                  cell.BlockId, cell.BlockData, painted.BiomeAt(cell.X, cell.Z), cell.X, cell.Z)),
            [.. painted.Rules.Select(claim => new PaintRuleClaimDto(claim.Rule, claim.Columns, claim.Shadowed, claim.Runs, claim.Judged, claim.Paints))]), ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/columns: the built world as per-column runs, for the 3-D preview.</summary>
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

        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var layoutJson = ProjectedLayout.Of(await RawBody.ReadAsync(HttpContext, ct), intent);
        var step = Query<int?>("step", isRequired: false);

        var places = await artifacts.LoadPlacesAsync(map.Id, ct);
        var columns = await PostedLayout.BuildAsync(HttpContext, () =>
        {
            if (StepQuery.Ground(layoutJson, step) is { } ground)
            {
                Complaints.Add(HttpContext, SketchLayoutCheck.Check(layoutJson).AsComplaints());
                return WorldColumnPayload.Of(ground.World, ground.Columns);
            }
            var built = BuiltWorlds.Of(layoutJson, intent, placesJson: places);
            var drawn = SketchPreviews.Of(built, layoutJson);
            Complaints.Add(HttpContext, drawn.Layout.AsComplaints());
            Complaints.Add(HttpContext, built.Declines);
            Complaints.Add(HttpContext, drawn.Goals.AsComplaints());
            Complaints.Add(HttpContext, drawn.Sites);
            return drawn.Columns;
        }, ct);
        if (columns is null) return;

        await Send.OkAsync(columns, ct);
    }
}

/// <summary>Every prop the decoration pass of the export places on the posted layout, with its claim and its height.</summary>
[CostlyRead]
[Queued]
[Operation(Area.Sketch, "Say what the decoration pass would place")]
public sealed class SketchDressingEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<DressingRunDto>
{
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
        var built = board.Built;

        Complaints.Add(HttpContext, built.Dressing.Declines);

        // The height each prop resolved to, read off the world this pass just built rather than re-derived
        // from the document: a second derivation is free to disagree with the one that placed the blocks.
        var tops = new Dictionary<Column, int>();
        foreach (var column in PgmStudio.Minecraft.Anvil.WorldColumns.Of(built.World))
            if (column.Runs.Count > 0) tops[(column.X, column.Z)] = column.Runs.Max(run => run.YTopCourse);

        var props = built.Dressing.Placements.Select(claim =>
        {
            var seat = claim.Cells.Count > 0 ? claim.Cells[0] : default;
            return new DressingPropDto(
                claim.Piece.Kind, claim.Piece.Unit, claim.Piece.Image,
                claim.Piece.Built ? "structure" : "prop",
                claim.Cells.Count, seat.X, seat.Z, tops.GetValueOrDefault(seat, 0),
                [.. claim.Cells.Take(NamedCells).Select(cell => new CellDto(cell.X, cell.Z))]);
        }).ToList();

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, DressingText(props, built.Dressing.Declines), ct);
            return;
        }

        await Send.OkAsync(new DressingRunDto(props, props.Sum(prop => prop.Cells)), ct);
    }

    internal static string DressingText(IReadOnlyList<DressingPropDto> props, IReadOnlyList<Finding> declines)
    {
        var text = new StringBuilder();
        foreach (var prop in props)
            text.Append($"{prop.Kind} {prop.Id}  image {prop.Image}  at ({prop.X}, {prop.Y}, {prop.Z})  {Wording.Count(prop.Cells, "column")}\n");
        foreach (var decline in declines) text.Append($"{decline.Line}\n");
        text.Append($"placed {props.Count}, declined {declines.Count(finding => finding.Declines)}\n");
        return text.ToString();
    }
}

/// <summary>The board a posted layout builds, the one build a preview and a question both take; null where the refusal is written.</summary>
internal static class DressedBoard
{
    public static async Task<(BuiltWorld Built, string LayoutJson)?> OfAsync(
        HttpContext http, long mapId, MapArtifactStore artifacts, CancellationToken ct)
    {
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(mapId, ArtifactKind.MapIntentJson, ct);
        var layoutJson = ProjectedLayout.Of(await RawBody.ReadAsync(http, ct), intent);

        if (!await PostedLayout.CheckAsync(http, layoutJson, ct)) return null;

        var places = await artifacts.LoadPlacesAsync(mapId, ct);
        var built = await PostedLayout.BuildAsync(http, () => BuiltWorlds.Of(layoutJson, intent, placesJson: places), ct);
        return built is null ? null : (built, layoutJson);
    }
}

/// <summary>POST /api/map/{slug}/sketch/placement: marks each column with whether the asked thing may stand.</summary>
[CostlyRead]
[Queued]
[Operation(Area.Sketch, "Find where a thing may stand")]
public sealed class SketchPlacementEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PlacementDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/placement");
        Description(b => b.Accepts<SketchLayout>("application/json").AlsoText().Refuses(400, 404, 422).Reads(
            new QueryWord("for", "What is asked about: a kind (tree, boulder, object, chest, house), a style of the layout's "
                + "`dressing.styles` or the id of a prop. A kind wins over a style or an id of the same word. A style or an id is asked with "
                + "its own foot and height, so only a house style takes `width` and `depth`, and none takes `rise`.", Required: true),
            new QueryWord("width", $"The footprint across of a kind or house style, 1 to {PlacementQuestion.WidestFootprint}. Absent is 1.",
                Min: 1, Max: PlacementQuestion.WidestFootprint),
            new QueryWord("depth", $"The footprint down, 1 to {PlacementQuestion.WidestFootprint}. Absent is `width`.",
                Min: 1, Max: PlacementQuestion.WidestFootprint),
            new QueryWord("rise", "The courses a kind alone rises over the ground. Absent is 1 for a chest, the default "
                + "house's height for a house and 6 otherwise.", Min: 1, Max: PlacementQuestion.MostRise)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await DressedBoard.OfAsync(HttpContext, map.Id, artifacts, ct) is not { } board) return;

        var doc = DressingScope.DocOf(board.LayoutJson);
        var word = Query<string?>("for", isRequired: false) ?? "";
        var thing = PlacementQuestion.Named(doc, word, Query<int?>("width", isRequired: false),
            Query<int?>("depth", isRequired: false), Query<int?>("rise", isRequired: false));
        if (thing is null)
        {
            await Refusals.WriteAsync(HttpContext, 422, "no such thing to ask about",
                [new Finding(RequestRules.NoSuchSubject,
                    $"the request's `for` '{word}' is not one of " + string.Join(", ", PlacementQuestion.Words(doc)), Field: "for")], ct);
            return;
        }

        var unread = PlacementQuestion.Unread(thing, Query<int?>("width", isRequired: false), Query<int?>("depth", isRequired: false), Query<int?>("rise", isRequired: false));
        if (unread.Count > 0)
        {
            await Refusals.WriteAsync(HttpContext, 422, "a style or an id has its own foot and height",
                [.. unread.Select(name => new Finding(RequestRules.Unreadable, $"the request's `{name}` is not read for '{word}', which has its own", Field: name))], ct);
            return;
        }

        var answer = PlacementQuestion.Ask(board.Built, board.LayoutJson, thing);
        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, PlacementQuestion.Render(answer), ct);
            return;
        }

        await Send.OkAsync(new PlacementDto(
            PostedBounds.Of(answer.Board), answer.Board.Width, answer.Board.Depth, thing.Word, thing.Kind, answer.Rows, answer.Stands,
            [.. answer.Lines.Select(line => new PlacementRefusalDto(line.Letter.ToString(), line.Rule, line.Columns, line.Declines,
                [.. line.Lines.Select(said => JsonSerializer.SerializeToElement(said))]))],
            answer.Unasked), ct);
    }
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
public sealed class SketchProbeFootprintEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest<FootprintProbeDto>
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
            layoutJson = ProjectedLayout.Of(layout.GetRawText(),
                await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct));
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
public sealed class SketchReliefEndpoint(MapRepository repo, MapArtifactStore artifacts)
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

        var layoutJson = ProjectedLayout.Of(await RawBody.ReadAsync(HttpContext, ct),
            await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct));
        var step = Query<int?>("step", isRequired: false);

        var interval = Query<double>("interval", isRequired: false);
        if (interval <= 0) interval = 1;

        Complaints.Add(HttpContext, SketchLayoutCheck.Check(layoutJson).AsComplaints());

        Dictionary<string, HeightField> built;
        try { built = SketchRasterizer.BuiltSurfaces(layoutJson, StepQuery.Ground(layoutJson, step)?.Columns); }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(HttpContext, "could not read layout", fault, ct); return; }

        // Points go out as one flat [x, z, x, z, …] run per line — see ContourLineDto. The surface goes with
        // them: contours say where the ground changes height and not which way, and the field they are traced
        // from is already in hand, so sending it costs the serialization and nothing else.
        var withHeights = Query<bool>("heights", isRequired: false);
        ReliefGroupContoursDto Entry(string group, HeightField field)
        {
            var box = field.Land.Bounds;
            return new(
                group, Solved: false, field.Min, field.Max, box.MinX, box.MinZ, box.LastX, box.LastZ,
                [.. Contours.Of(field, interval).Select(line => new ContourLineDto(
                    line.Level, line.Closed,
                    [.. line.Points.SelectMany(point => new[] { point.X, point.Z })]))],
                withHeights ? Grid(field) : null);
        }
        var groups = built.Select(entry => Entry(entry.Key, entry.Value)).ToList();

        await Send.OkAsync(new ReliefContoursDto(interval, groups), ct);
    }

    private static IReadOnlyList<int?> Grid(HeightField field) =>
        [.. field.Land.Bounds.Cells().Zip(field.Blocks, (cell, top) => field.Land.Contains(cell) ? top : (int?)null)];
}

/// <summary>POST /api/map/{slug}/sketch/modifiers/changes — how many columns each modifier of the posted layout
/// moved, in the order they run: <c>{ "modifiers": [ { "id", "columns" } ] }</c>. A column counts for a
/// modifier when its top, rounded to a block, differs after that modifier's own run from what the modifiers
/// before it left; one switched off answers 0. The stack is run once for the whole list. The body is the
/// <em>live</em> layout, the same as the contour and columns reads take.</summary>
[CostlyRead]
[Operation(Area.Sketch, "Count the columns each modifier moved")]
public sealed class SketchModifierChangesEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest<ModifierChangesDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/modifiers/changes");
        Description(b => b.Accepts<SketchLayout>("application/json").Refuses(400, 404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var layoutJson = ProjectedLayout.Of(await RawBody.ReadAsync(HttpContext, ct),
            await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct));

        IReadOnlyList<(string Id, int Columns)> changes;
        try { changes = SketchRasterizer.ModifierChanges(layoutJson); }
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
        Complaints.Add(HttpContext, finished.Judged ?? PgmStudio.Vocabulary.Findings.None);
        await Send.OkAsync(new SketchFinishedDto(map.Slug, $"/maps/{map.Slug}/configure"), ct);
    }
}

