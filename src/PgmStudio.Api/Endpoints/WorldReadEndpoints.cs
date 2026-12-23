using PgmStudio.Build.Builder;
using PgmStudio.Import;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Render;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Analysis.Scan;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Scan;
using PgmStudio.World;
using PgmStudio.Build.Sketch;
using PgmStudio.Render.Isometric;

namespace PgmStudio.Api.Endpoints;

/// <summary>A world built from the stored documents for a picture or a text read; no gate stops it.</summary>
/// <param name="Built">The world as built.</param>
/// <param name="Map">The projected map document, or null where it does not read.</param>
/// <param name="Name">What the map is called.</param>
/// <param name="Doc">The projected document as the walk reads it, or null.</param>
internal sealed record BuiltRead(BuiltWorld Built, MapXml? Map, string Name,
    Dictionary<string, object?>? Doc = null);

/// <summary>The stored documents a world is built from, with the map document projected from them.
/// <paramref name="Documents"/> holds a layout, since a map without one has no world; <paramref name="Doc"/> is null
/// where the map document does not read; <paramref name="Identity"/> is every byte the world and its overlays are
/// drawn from.</summary>
internal sealed record WorldDocuments(MapDocuments Documents, Dictionary<string, object?>? Doc, byte[] Identity)
{
    /// <summary>The layout the world is built from.</summary>
    public string LayoutJson => Documents.LayoutJson!;

    /// <summary>The intent it is played for, empty where the map states none.</summary>
    public MapIntent Intent => Documents.Intent ?? new MapIntent();

    /// <summary>The places a paint rule may be held to, null where the map has none.</summary>
    public string? PlacesJson => Documents.PlacesJson;
}

/// <summary>How a world read is loaded, once, for the endpoints below to draw from.</summary>
internal static class WorldReads
{
    /// <summary>The world a map's stored documents describe, with the map document projected onto it, or null
    /// when the map has no stored sketch layout — which is every map that ships its own region files, and is
    /// a 404 rather than a fault: there is no world here to build.</summary>
    public static async Task<BuiltRead?> LoadAsync(
        HttpContext http, MapRow map, MapReader reader, MapArtifactStore artifacts, CancellationToken ct) =>
        await DocumentsAsync(map, reader, artifacts, ct) is { } documents ? Build(http, map, documents) : null;

    /// <summary>The stored documents a map's world is built from, read and not yet built, or null when the map
    /// has no stored sketch layout. Their <see cref="WorldDocuments.Identity"/> names every picture drawn of the
    /// world (<see cref="Drawings"/>), so a picture already drawn is answered without a build.</summary>
    public static async Task<WorldDocuments?> DocumentsAsync(
        MapRow map, MapReader reader, MapArtifactStore artifacts, CancellationToken ct)
    {
        var documents = await MapDocumentsLoad.OfAsync(artifacts, map.Id, ct);
        if (documents.LayoutJson is not { } layoutJson) return null;
        var layout = System.Text.Encoding.UTF8.GetBytes(layoutJson);
        var intentBytes = await artifacts.LoadAsync(map.Id, ArtifactKind.MapIntentJson, ct) ?? [];

        Dictionary<string, object?>? doc = null;
        byte[] docBytes;
        try
        {
            doc = await reader.ReadDocAsync(map, ct);
            docBytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(doc);
        }
        catch (Exception fault) when (fault is InvalidOperationException or KeyNotFoundException
                                          or FormatException or ArgumentException or NotSupportedException)
        {
            docBytes = System.Text.Encoding.UTF8.GetBytes($"revision {map.Revision}");
        }

        var placesBytes = documents.PlacesJson is { } places ? System.Text.Encoding.UTF8.GetBytes(places) : [];
        byte[] identity = [.. layout, 0, .. intentBytes, 0, .. docBytes, 0, .. placesBytes];
        return new WorldDocuments(documents, doc, identity);
    }

    /// <summary>The world the stored documents build, with the map document projected onto it.</summary>
    /// <param name="http">The request, which carries what ended the build.</param>
    /// <param name="map">The map read.</param>
    /// <param name="documents">Its stored documents.</param>
    /// <param name="stage">The stage it is built to, or null.</param>
    public static BuiltRead Build(HttpContext http, MapRow map, WorldDocuments documents, string? stage = null)
    {
        var built = BuiltWorlds.Of(documents.LayoutJson, documents.Intent, stage, documents.PlacesJson);
        if (built.Ended is { } ended) Complaints.Add(http, ended.Findings.Select(finding => finding.AsComplaint()));

        MapXml? projected = null;
        Dictionary<string, object?>? asRead = null;
        if (documents.Doc is { } doc)
            try
            {
                IntentGenerator.Apply(doc, built.Intent, built.Standing);
                asRead = doc;
                projected = Deserializer.FromDict(doc);
            }
            catch (Exception fault) when (fault is InvalidOperationException or KeyNotFoundException
                                              or FormatException or ArgumentException)
            {
                // A document that will not project costs the overlays and not the picture. The terrain is what
                // was asked for; the markers on top of it are the part that needs a readable document.
            }

        return new BuiltRead(built, projected, map.Slug, asRead);
    }

    /// <summary>The refusal of a stage the build does not have, or null for one it has and for none.</summary>
    public static Vocabulary.Refusal? NoSuchStage(WorldDocuments documents, string? stage) =>
        stage is not { Length: > 0 } || StagedWorld.StagesOf(documents.LayoutJson).Contains(stage) ? null
        : new(400, "no such stage", [new Vocabulary.Finding(RequestRules.Unreadable,
            $"the stage '{stage}' is not one of {string.Join(", ", StagedWorld.StagesOf(documents.LayoutJson))}", Field: "stage")]);

    /// <summary>The read narrowed to one sketch layer, or the refusal of a layer the layout does not have.</summary>
    public static (BuiltRead Read, Vocabulary.Refusal? Refused) OnLayer(BuiltRead read, string? layer)
    {
        if (layer is not { Length: > 0 }) return (read, null);
        if (WorldLayer.Of(read.Built.World, read.Built.Columns, layer, read.Built.Provenance) is { } view)
            return (read with
            {
                Built = read.Built with
                {
                    World = view.World, Provenance = view.Provenance, Ground = view.Ground ?? read.Built.Ground,
                },
            }, null);

        var names = WorldLayer.Names(read.Built.Columns);
        return (read, new(422, "no such layer", [new Vocabulary.Finding(RequestRules.NoSuchSubject,
            names.Count == 0
                ? $"the request names layer '{layer}', which the layout does not have"
                : $"the request names layer '{layer}', which is not one of {string.Join(", ", names)}")]));
    }

    /// <summary>The world as chunks, with the columns its map document opens to bridging, null where it has none.</summary>
    public static (IReadOnlyList<AnvilRegion.Chunk> Chunks, HashSet<(int X, int Z)>? Bridgeable) Reach(BuiltRead read)
    {
        List<AnvilRegion.Chunk> chunks = [.. AnvilRegion.FromWorld(read.Built.World)];
        return (chunks, read.Doc is { } doc ? BridgeableColumns.Of(read.Built.World, doc) : null);
    }
}

/// <summary>One world read that answers a picture: the world is loaded once, the view is drawn, and a view
/// that draws nothing is a 422 rather than an empty image. A picture already kept, and the 304 that says the
/// browser holds it, are answered without a turn in the build queue; only a world that has to be built waits.</summary>
[Queued(OnMiss = true)]
internal abstract class WorldRenderEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    protected int? OptionalInt(string name) => Query<int?>(name, isRequired: false);

    /// <summary>The words that pick a stage and a layer, for every read that takes them.</summary>
    internal static QueryWord Stage => new("stage",
        "Draw the world as it stood after a stage of the build (`ground`, `game pieces`, `paint`, `caves`, `fluids`, `populate`), "
        + "one carve (`carve:<id>`), or a move of its ground (`shapes`, `shape:<id>`, `modifier:<id>`, `fix:<name>`). "
        + "Absent draws the finished world. A name the map does not have is refused with the ones it has.");

    internal static QueryWord LayerWord => new("layer",
        "Draw one layer of a stacked board: the named sketch layer's own ground and everything standing on "
        + "it, up to whatever the next layer starts at. Absent draws the whole world, which on a stacked "
        + "board is the topmost layer and whatever shows past it.");

    /// <summary>Whether this read narrows to a layer.</summary>
    protected virtual bool Layered => false;

    protected virtual byte[]? Draw(BuiltRead read) => null;

    /// <summary>Whether the read answers as text whatever format is asked for.</summary>
    protected virtual bool TextOnly => false;

    /// <summary>What this read cannot draw, for the 422 that says so.</summary>
    protected virtual string Empty => "the world has no column to draw";

    /// <summary>The same reading as characters, for a read that declares <see cref="Answers.AlsoText"/>. Null
    /// answers the same 422 an empty picture does — a read with no text twin never overrides this.</summary>
    protected virtual string? Text(BuiltRead read) => null;

    /// <summary>What a picture is drawn with beyond the world and the query, for the name it is kept under
    /// (<see cref="Drawings"/>).</summary>
    protected virtual string DrawnWith => "";

    /// <summary>Waits for whatever a drawing needs before the world is built; the handle is given back when the
    /// read is answered. A picture already drawn waits for nothing.</summary>
    protected virtual Task<IDisposable?> TurnAsync(CancellationToken ct) => Task.FromResult<IDisposable?>(null);

    /// <summary>The name this request's picture is kept under: the route, its query words but the browser's
    /// <c>round</c> and <c>attempt</c>, and every byte the world is drawn from.</summary>
    private string PictureName(WorldDocuments documents)
    {
        var words = HttpContext.Request.Query
            .Where(word => word.Key is not ("round" or "attempt"))
            .OrderBy(word => word.Key, StringComparer.Ordinal)
            .Select(word => word.Key + "=" + word.Value);
        return Drawings.Name($"{HttpContext.Request.Path}?{string.Join('&', words)}|{DrawnWith}", documents.Identity);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var documents = await WorldReads.DocumentsAsync(map, reader, artifacts, ct);
        if (documents is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var stage = Query<string?>("stage", isRequired: false) is { Length: > 0 } stated ? stated : null;
        if (WorldReads.NoSuchStage(documents, stage) is { } noStage)
        {
            await Refusals.WriteAsync(HttpContext, noStage, ct);
            return;
        }

        var wantsText = TextOnly || TextAnswer.Wanted(HttpContext);
        var name = wantsText ? null : PictureName(documents);
        if (name is not null)
        {
            HttpContext.Response.Headers.ETag = $"\"{name}\"";
            HttpContext.Response.Headers.CacheControl = "private, no-cache";
            if (Drawings.TryFind(name, out var kept))
            {
                await AnswerAsync(kept, ct);
                return;
            }
        }

        var queued = await HttpContext.RequestServices.GetRequiredService<BuildQueue>().TurnOfAsync(HttpContext);
        using var place = queued.Turn;
        if (place is null)
        {
            HttpContext.Response.Headers.Remove("ETag");
            await BuildQueue.RefuseBusyAsync(HttpContext, queued);
            return;
        }
        using var turn = await TurnAsync(ct);
        var (read, noLayer) = WorldReads.OnLayer(WorldReads.Build(HttpContext, map, documents, stage),
            Layered ? Query<string?>("layer", isRequired: false) : null);
        if (noLayer is not null)
        {
            await Refusals.WriteAsync(HttpContext, noLayer, ct);
            return;
        }

        if (wantsText)
        {
            string? text;
            try { text = Text(read); }
            catch (Exception fault) when (fault is InvalidOperationException or ArgumentException
                                              or FormatException or OverflowException)
            {
                await Refusals.UnreadableAsync(HttpContext, "cannot draw that", fault, ct);
                return;
            }

            if (text is null)
            {
                await Refusals.WriteAsync(HttpContext, 422, "nothing to draw",
                    [new Vocabulary.Finding(RequestRules.NothingToRead, Empty)], ct);
                return;
            }

            await TextAnswer.WriteAsync(HttpContext, text, ct);
            return;
        }

        byte[]? png;
        try { png = Draw(read); }
        catch (Exception fault) when (fault is InvalidOperationException or ArgumentException
                                          or FormatException or OverflowException)
        {
            HttpContext.Response.Headers.Remove("ETag");
            await Refusals.UnreadableAsync(HttpContext, "cannot draw that", fault, ct);
            return;
        }

        Drawings.Keep(name!, png);
        await AnswerAsync(png, ct);
    }

    /// <summary>Answer a drawn picture, or the 422 that says there was nothing to draw.</summary>
    private async Task AnswerAsync(byte[]? png, CancellationToken ct)
    {
        if (png is null)
        {
            HttpContext.Response.Headers.Remove("ETag");
            await Refusals.WriteAsync(HttpContext, 422, "nothing to draw",
                [new Vocabulary.Finding(RequestRules.NothingToRead, Empty)], ct);
            return;
        }

        if (HttpContext.Request.Headers.IfNoneMatch.Contains(HttpContext.Response.Headers.ETag.ToString()))
        {
            await Send.StatusCodeAsync(StatusCodes.Status304NotModified, ct);
            return;
        }

        HttpContext.Response.ContentType = "image/png";
        await HttpContext.Response.Body.WriteAsync(png, ct);
    }
}

/// <summary>GET /api/map/{slug}/section: an upright cut as characters, one per block, every claim named.</summary>
[Operation(Area.World, "Read a vertical cut block by block")]
internal sealed class SectionReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/section");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("section"));
        Description(b => b.PlainText().Refuses(404, 422).Reads(Stage, 
            new QueryWord("axis", "Which way the cut runs. Absent runs along x.", ["x", "z"]),
            new QueryWord("from", "Where the cut starts along that axis. Absent is -64."),
            new QueryWord("to", "Where it ends. Absent is 64."),
            new QueryWord("at", "The other coordinate the plane is taken at. Absent is 0."),
            new QueryWord("ymin", "The lowest course drawn. Absent draws from the lowest block in the cut."),
            new QueryWord("ymax", "The highest. Absent draws to the highest block in the cut."),
            new QueryWord("depth", "How many blocks behind the plane to project, 0 to 16. Absent samples the "
                + "one-block slice; above 0 each column takes the nearest block at or behind the cut.", Min: 0, Max: 16),
            new QueryWord("every", "One character per this many blocks across. Absent is 1.", Min: 1, Max: 8)));
    }

    protected override bool TextOnly => true;

    private string? _offWorld;

    protected override string Empty => _offWorld ?? "the cut has no block along it";

    private (SectionAxis Axis, int At)? Plane(BuiltRead read)
    {
        var axis = string.Equals(Query<string?>("axis", isRequired: false), "z", StringComparison.OrdinalIgnoreCase)
            ? SectionAxis.AlongZ : SectionAxis.AlongX;
        var at = OptionalInt("at") ?? 0;

        // A cut along x is taken at a z and a cut along z at an x, which is the thing about this route
        // easiest to have backwards — so the refusal names the axis as well as the range.
        if (SectionText.Span(read.Built.World, axis) is { } span
            && (at < span.Min || at > span.Max))
        {
            var named = axis == SectionAxis.AlongX ? "z" : "x";
            _offWorld = $"the request's `at` is {at}, not between {span.Min} and {span.Max}, the {named} the world spans";
            return null;
        }
        return (axis, at);
    }

    protected override string? Text(BuiltRead read)
    {
        if (Plane(read) is not { } plane) return null;
        var every = OptionalInt("every") is { } asked ? Math.Clamp(asked, 1, 8) : 1;
        return SectionText.Render(read.Built.World, read.Built.Provenance, read.Built.Surface, read.Built.Columns,
            SketchLayer.GroundId, plane.Axis, OptionalInt("from") ?? -64, OptionalInt("to") ?? 64, plane.At,
            OptionalInt("ymin"), OptionalInt("ymax"), OptionalInt("depth") ?? 0, every);
    }
}

/// <summary>GET /api/map/{slug}/heightmap: the ground's heights as a banded grid of characters, with spawns, goals, houses
/// and fluids printed over it.</summary>
[Operation(Area.World, "Read the ground heights as a grid")]
internal sealed class HeightmapReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/heightmap");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("heightmap"));
        Description(b => b.PlainText().Refuses(404, 422).Reads(Stage, 
            LayerWord,
            new QueryWord("every", "Sample every Nth block, 1 to 8. Absent takes the "
                + "smallest that keeps the grid at most 100 characters wide.", Min: 1, Max: 8)));
    }

    protected override bool Layered => true;

    protected override string Empty => "the world has no ground column";

    protected override bool TextOnly => true;

    protected override string? Text(BuiltRead read)
    {
        var every = OptionalInt("every") is { } asked
            ? Math.Clamp(asked, 1, 8) : GridReads.DefaultEvery(read.Built.Surface);
        return HeightmapText.Render(read.Built.Surface, read.Built.Provenance,
                                    GridReads.Markers(read.Map), every);
    }
}

/// <summary>What the two grid reads — the heightmap and the incline — share: the points they overprint and
/// the sample step they fall back to. Written once because a board's spawns cannot be in one grid and not the
/// other, and a step that keeps one readable keeps the other readable.</summary>
internal static class GridReads
{
    /// <summary>The middle of every spawn and goal the map declares, or none without a map.</summary>
    public static IReadOnlyList<(string Kind, int X, int Z)> Markers(MapXml? map) => map is null ? [] :
    [
        .. DeclaredPlaces.Of(map).Select(place => (place.Kind == PieceKinds.Spawn ? PieceKinds.Spawn : "goal",
            (place.Box.MinX + place.Box.LastX) / 2, (place.Box.MinZ + place.Box.LastZ) / 2)),
    ];

    /// <summary>The smallest sample step that keeps a text grid within a hundred characters — the read is
    /// meant for a terminal, and a board wider than one is unreadable at 1:1.</summary>
    public static int DefaultEvery(IReadOnlyDictionary<(int X, int Z), int> surface)
    {
        if (surface.Count == 0) return 1;
        var width = ColumnRect.Around(surface.Keys).Width;
        for (var every = 1; every < 8; every++)
            if ((width + every - 1) / every <= 100) return every;
        return 8;
    }
}

/// <summary>GET /api/map/{slug}/reach: the standing ground no player can get to, and why for each patch.</summary>
[Queued]
[Operation(Area.World, "Find standing ground no player can reach")]
internal sealed class ReachReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/reach");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("reach"));
        Description(b => b.PlainText().Refuses(404, 422));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var (chunks, bridgeable) = WorldReads.Reach(read);
        var walked = GroundReach.Read(chunks, DeclaredBoxes.Markers(read.Map), bridgeable, read.Map?.MaxBuildHeight);
        if (walked is null)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nothing to walk",
                [new Vocabulary.Finding(RequestRules.NothingToRead,
                    "the world has no ground column")], ct);
            return;
        }

        await Send.StringAsync(ReachText.Render(walked, read.Map?.MaxBuildHeight),
                               contentType: "text/plain; charset=utf-8", cancellation: ct);
    }
}

/// <summary>GET /api/map/{slug}/incline: the slope of the ground as characters, tens of degrees per sampled cell.</summary>
[Queued]
[Operation(Area.World, "Read how steep the ground is, cell by cell")]
internal sealed class InclineReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/incline");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("incline"));
        Description(b => b.PlainText().Refuses(404, 422).Reads(
            new QueryWord("every", "Sample every Nth block, 1 to 8. Absent takes the smallest that keeps the "
                + "grid at most 100 characters wide.", Min: 1, Max: 8),
            new QueryWord("window", "How many cells either side the gradient is read over, 1 to 8. Absent "
                + "reads at the 2 the painter reads at. A wider window suppresses an isolated one-block "
                + "contour and softens a face; a sustained slope reads the same angle at any of them.",
                Min: 1, Max: 8)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var every = Query<int?>("every", isRequired: false) is { } asked
            ? Math.Clamp(asked, 1, 8) : GridReads.DefaultEvery(read.Built.Surface);
        var window = Query<int?>("window", isRequired: false) is { } wide
            ? Math.Clamp(wide, 1, 8) : TerrainProfile.SlopeWindow;

        var grid = InclineText.Render(read.Built.Surface, read.Built.Provenance,
                                      GridReads.Markers(read.Map), every, window);
        if (grid is null)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nothing to grade",
                [new Vocabulary.Finding(RequestRules.NothingToRead,
                    "the world has no ground column")], ct);
            return;
        }

        await Send.StringAsync(grid, contentType: "text/plain; charset=utf-8", cancellation: ct);
    }
}

/// <summary>GET /api/map/{slug}/artefacts — the small-scale artefacts of the built ground, each with the build
/// step that laid it. JSON by default, the same reading as a table on <c>?format=text</c>.</summary>
[Queued]
[Operation(Area.World, "List the small artefacts of the built ground")]
internal sealed class ArtefactsReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<ArtefactsDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/artefacts");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("artefacts"));
        Description(b => b.AlsoText().Refuses(400, 404, 422).Reads(
            new QueryWord("kind", "Only these kinds, comma-separated: "
                + string.Join(", ", PgmStudio.Vocabulary.ArtefactKinds.All) + ". Absent reads every kind."),
            new QueryWord("box", "Only artefacts whose middle cell lies in `x0,z0,x1,z1`. Absent reads the whole board."),
            new QueryWord("limit", "The most artefacts listed, 0 to 2000. Absent lists 200; the counts are always whole.",
                Min: 0, Max: 2000)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }
        if (read.Built.Surface.Count == 0)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nothing to read",
                [new Vocabulary.Finding(RequestRules.NothingToRead, "the world has no ground column")], ct);
            return;
        }

        HashSet<string>? kinds = null;
        if (Query<string?>("kind", isRequired: false) is { Length: > 0 } askedKinds)
        {
            kinds = [.. askedKinds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
            if (kinds.FirstOrDefault(kind => !ArtefactKinds.All.Contains(kind)) is { } unknown)
            {
                await Refusals.WriteAsync(HttpContext, 400, "no such kind",
                    [new Vocabulary.Finding(RequestRules.Unreadable,
                        $"the request's `kind` '{unknown}' is not one of {string.Join(", ", PgmStudio.Vocabulary.ArtefactKinds.All)}",
                        Field: "kind")], ct);
                return;
            }
        }
        (int, int, int, int)? box = null;
        if (Query<string?>("box", isRequired: false) is { Length: > 0 } askedBox)
        {
            var parts = askedBox.Split(',');
            if (parts.Length != 4 || !parts.All(part => int.TryParse(part, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out _)))
            {
                await Refusals.WriteAsync(HttpContext, 400, "box is not four numbers",
                    [new Vocabulary.Finding(RequestRules.Unreadable, "`box` is `x0,z0,x1,z1`", Field: "box")], ct);
                return;
            }
            var at = parts.Select(part => int.Parse(part, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            box = (Math.Min(at[0], at[2]), Math.Min(at[1], at[3]), Math.Max(at[0], at[2]), Math.Max(at[1], at[3]));
        }
        var limit = Query<int?>("limit", isRequired: false) is { } asked ? Math.Clamp(asked, 0, 2000) : 200;

        var whole = GroundArtefactRead.Of(read.Built.Surface, read.Built.Provenance);
        var narrowed = whole.Where(box, kinds);
        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, narrowed.Text(map.Slug, limit), ct);
            return;
        }

        await Send.OkAsync(new ArtefactsDto(narrowed.Columns,
            [.. ArtefactKinds.All.Select(kind => new ArtefactCountDto(kind,
                narrowed.Found.Count(laid => laid.Kind == kind),
                narrowed.Found.Where(laid => laid.Kind == kind).Sum(laid => laid.Artefact.Cells.Count)))],
            [.. narrowed.Found.Take(limit).Select(laid => new ArtefactDto(laid.Kind,
                laid.Artefact.At.X, laid.Y, laid.Artefact.At.Z, laid.Artefact.Cells.Count,
                new Bounds2dDto(laid.Artefact.MinX, laid.Artefact.MinZ, laid.Artefact.MaxX, laid.Artefact.MaxZ),
                laid.Artefact.Measure, laid.LaidBy, laid.Artefact.Beside,
                [.. laid.Artefact.Cells.Select(cell => new CellDto(cell.X, cell.Z))]))]), ct);
    }
}

/// <summary>GET /api/map/{slug}/slopes — the worst step to a neighbour per sampled cell, classed by
/// <see cref="Walk"/>'s own tiers: the grid a cliff reads as a line in, a ramp as a band crossing it, and an
/// overdone ground as a page. JSON by default, the same reading as characters on <c>?format=text</c>.</summary>
[Queued]
[Operation(Area.World, "Read the worst step to a neighbour per cell")]
internal sealed class SlopesReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<SlopesDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/slopes");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("slopes"));
        Description(b => b.AlsoText().Refuses(404, 422).Reads(
            new QueryWord("every", "Sample every Nth block, 1 to 8. Absent reads every block.", Min: 1, Max: 8)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var every = Query<int?>("every", isRequired: false) is { } asked ? Math.Clamp(asked, 1, 8) : 1;
        var grid = SlopeGrid.Build(read.Built.Surface, every);
        if (grid is null)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nothing to grade",
                [new Vocabulary.Finding(RequestRules.NothingToRead,
                    "the world has no ground column")], ct);
            return;
        }

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, SlopeGrid.Render(grid), ct);
            return;
        }

        await Send.OkAsync(new SlopesDto(
            new Bounds2dDto(grid.MinX, grid.MinZ, grid.MinX + (grid.Width - 1) * every, grid.MinZ + (grid.Height - 1) * every),
            every, grid.Width, grid.Height, SlopeGrid.Rows(grid),
            grid.Walked, grid.Scrambled, grid.Barrier,
            [.. grid.Faces.Select(face => new CellRunDto(face.Cells, face.MinX, face.MinZ, face.MaxX, face.MaxZ))]),
            ct);
    }
}

/// <summary>The two reads <see cref="BoardIsometric"/> draws, the isometric and the x-ray, and the words they
/// share: the corner the camera stands at, how big a cube is drawn, and the box the picture is framed to.
/// Declared once, so the two cannot describe the same words two ways.</summary>
internal abstract class BoardIsometricEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    protected static QueryWord Corner => new("corner",
        "Which corner of the board the camera stands at, above it and looking across to the far one. Absent "
        + "stands it at the south-east, over +x and +z.", [.. BoardIsometric.Corners]);

    protected static QueryWord Cube => new("scale",
        "Half a cube's width in pixels, 1 to 8 — each block is drawn twice that wide. Absent draws at 3, and out "
        + "of range clamps.", Min: 1, Max: 8);

    protected static QueryWord Framing => new("box",
        "Draw only the blocks inside this volume, as `x0,y0,z0,x1,y1,z1` in either corner order, the far corner "
        + "one past the last block as in a PGM cuboid. Absent draws the whole board.");

    protected int Scale => Math.Clamp(OptionalInt("scale") ?? 3, 1, 8);

    protected override string Empty => Box is { } box
        ? $"the box {box.MinX},{box.MinY},{box.MinZ},{box.MaxX},{box.MaxY},{box.MaxZ} holds nothing to draw"
        : "the world has no block";

    /// <summary>The quarter turns that stand the camera at the asked corner. A corner the board has no name for
    /// is refused by name rather than drawn from a guess.</summary>
    protected int Quarter
    {
        get
        {
            if (Query<string?>("corner", isRequired: false) is not { } asked) return 0;
            for (var quarter = 0; quarter < BoardIsometric.Corners.Count; quarter++)
                if (string.Equals(BoardIsometric.Corners[quarter], asked, StringComparison.OrdinalIgnoreCase))
                    return quarter;
            throw new ArgumentException(
                $"`corner` '{asked}' is not one of {string.Join(", ", BoardIsometric.Corners)}");
        }
    }

    /// <summary>The volume the picture is framed to, or null for the whole board. A box that is not six whole
    /// numbers is refused by name.</summary>
    protected BlockCuboid? Box
    {
        get
        {
            if (Query<string?>("box", isRequired: false) is not { } asked) return null;
            return BlockCuboid.TryParse(asked, out var box)
                ? box
                : throw new ArgumentException($"`box` '{asked}' is not six whole numbers, x0,y0,z0,x1,y1,z1");
        }
    }
}

/// <summary>GET /api/map/{slug}/render/isometric — the board from above at 2:1, every block a cube in the colour
/// the 3-D preview gives it, from one of its four corners, framed to a box where one is given. The read for
/// whether a thing has the bulk it should, which every plan-shaped read answers as a patch.</summary>
[Operation(Area.World, "Draw the board from above at an angle")]
internal sealed class IsometricReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : BoardIsometricEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/isometric");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/isometric"));
        Description(b => b.Png().Refuses(400, 404, 422).Reads(Stage, Corner, Cube, Framing));
    }

    protected override byte[]? Draw(BuiltRead read) =>
        BoardIsometric.Isometric(read.Built.World, Quarter, Scale, read.Name, Box);
}

/// <summary>GET /api/map/{slug}/render/xray — only what lines the board's roofed voids, ceilings lifted off, so
/// every room is seen into from above. <c>?format=text</c> answers the void scan the picture is drawn from:
/// every roofed void, its size, its bounds, and whether anything can walk into it.</summary>
[Operation(Area.World, "Draw what lines the voids under the ground")]
internal sealed class XRayReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : BoardIsometricEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/xray");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/xray"));
        Description(b => b.Png().AlsoText().Refuses(400, 404, 422).Reads(Stage, Corner, Cube, Framing));
    }

    protected override string Empty => Box is null ? "the board has no roofed void" : base.Empty;

    protected override byte[]? Draw(BuiltRead read) =>
        BoardIsometric.XRay(read.Built.World, LaidColumns.Ground(read.Built), Quarter, Scale, read.Name, Box)?.Png;

    protected override string? Text(BuiltRead read)
    {
        var (cavities, blocks) = BoardIsometric.Scan(read.Built.World, LaidColumns.Ground(read.Built));
        return blocks == 0 ? null : BoardIsometric.VoidText(cavities, blocks);
    }
}

/// <summary>GET /api/map/{slug}/column?at=x,z: every block of one or more columns as text, each with what laid and painted it.</summary>
[Queued]
[Operation(Area.World, "Name every block in one or more columns")]
internal sealed class ColumnReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/column");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("column"));
        Description(b => b.PlainText().Refuses(404, 422).Reads(
            new QueryWord("at", "A column to read, as two whole numbers: `at=x,z`. Repeat it for more than "
                + "one, and they are answered in the order asked. At least one is required.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var wanted = new List<(int X, int Z)>();
        foreach (var at in HttpContext.Request.Query["at"])
        {
            var pair = (at ?? "").Split(',', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !int.TryParse(pair[0], out var x) || !int.TryParse(pair[1], out var z))
            {
                await Refusals.UnreadableAsync(HttpContext, "unreadable column",
                    $"the request's `at` '{at}' is not two whole numbers x,z", ct, field: "at");
                return;
            }
            wanted.Add((x, z));
        }
        if (wanted.Count == 0)
        {
            await Refusals.UnreadableAsync(HttpContext, "no column asked for",
                "the request names no column in `at`", ct, field: "at");
            return;
        }

        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var stacks = ColumnReport.Render(
            PgmStudio.Minecraft.Anvil.AnvilRegion.FromWorld(read.Built.World), wanted);

        var surface = read.Built.Surface;

        var written = new System.Text.StringBuilder();
        foreach (var cell in wanted)
        {
            var stack = stacks[cell];
            // TerrainProfile.SlopeAt is the painter's own formula, so the angle here is the one a slope band
            // was picked by rather than a second reading of the same ground.
            var incline = surface.ContainsKey(cell)
                ? $", ground {TerrainProfile.SlopeAt(surface, cell.X, cell.Z)}° from level"
                : "";
            written.AppendLine(
                $"=== column ({cell.X}, {cell.Z}) — {stack.Count} solid block(s){incline} ===");
            if (stack.Count == 0)
            {
                written.AppendLine("  (void — no block recorded at any height)");
                continue;
            }
            foreach (var block in stack)
                written.AppendLine($"  y{block.Y,3}  {block.Id,4}:{block.Data,-2}  {block.Name,-24}  "
                    + (read.Built.Provenance.BlockAt(cell.X, block.Y, cell.Z)?.Name ?? "-"));
        }

        await Send.StringAsync(written.ToString(), contentType: "text/plain; charset=utf-8", cancellation: ct);
    }
}

/// <summary>How a walk read finds its ground and its two ends, shared by the numbers and the picture.</summary>
internal static class WalkReads
{
    /// <summary>The built board as ground a walk runs over (<see cref="BuiltWalk"/>), bridged where the
    /// projected document grants building.</summary>
    public static WalkGround Ground(BuiltRead read) => BuiltWalk.Ground(read.Built, read.Doc);

    /// <summary>A place a walk stands on as every walk and goal read answers one: <c>[x, y, z]</c>, the block
    /// the feet are in.</summary>
    public static int[] Spot(WalkPlace place) => [place.X, place.Y, place.Z];

    /// <summary>A route's steepest climb on the wire, or null where the route never climbs.</summary>
    public static WalkClimbDto? Climb(WalkClimb? climb) =>
        climb is { Degrees: > 0 } steepest ? new WalkClimbDto(steepest.Degrees, Spot(steepest.From), Spot(steepest.To)) : null;

    /// <summary>The team a walk is measured for, checked against the ones the map spawns so a misspelling
    /// answers as itself rather than silently as everybody. Null where none was asked for.</summary>
    public static string? Team(string? asked, BuiltRead read)
        => asked is { Length: > 0 } && read.Doc is { } doc
            && EntryDenials.Teams(doc).FirstOrDefault(
                team => string.Equals(team, asked, StringComparison.OrdinalIgnoreCase)) is { } known
            ? known
            : null;

    /// <summary>A stated <c>x,z</c> or <c>x,z,y</c>, snapped onto ground a walk can reach. A marker's own
    /// coordinates are a block in a room rather than a cell of terrain, so they land inside a wall as often
    /// as on it. Snapped on the <b>shared</b> ground: a barred cell must stay where it is and answer
    /// unreachable, rather than slide until it finds one the team may stand on.
    ///
    /// <para>A stated <c>y</c> picks which storey of a stacked column is meant — the gallery under a deck
    /// and the deck over it are the same cell and different places. Stating none takes the lowest, which is
    /// where a player walking in at terrain level ends up.</para></summary>
    public static WalkPlace? Seat(string? asked, WalkGround ground)
    {
        var parts = (asked ?? "").Split(',');
        if (parts.Length is not (2 or 3)
            || !int.TryParse(parts[0], out var x) || !int.TryParse(parts[1], out var z)) return null;
        if (new Column(x, z).NearestWithin(24, near => ground.Footprint.Contains(near)) is not { } cell) return null;
        return parts.Length == 3 && int.TryParse(parts[2], out var y)
            ? ground.Nearest(cell, y)
            : ground.Stand(cell);
    }

    /// <summary>The words <see cref="Aim"/> reads.</summary>
    public static readonly string[] Aims = ["reach", "travel", "careful", "comfort"];

    public static WalkAim Aim(string? asked) => asked?.ToLowerInvariant() switch
    {
        "reach" => WalkAim.Reach,
        "comfort" => WalkAim.Comfort,
        "careful" => WalkAim.Careful,
        _ => WalkAim.Travel,
    };

    /// <summary>What a field may be shaded by. A comfort route is bounded by the journey's own length, so it
    /// has no field of its own; the picture shades the travel cost and draws the comfort route over it, which
    /// is the pairing that shows what the standoff bought.</summary>
    public static WalkAim Fieldable(WalkAim aim) => aim == WalkAim.Comfort ? WalkAim.Travel : aim;
}

/// <summary>GET /api/map/{slug}/walk — what one journey over this board costs. The read that says whether a
/// place can be got to, how far it is, how many blocks a player must place to get there and what it falls
/// down on the way; four answers in four units, none of them weighed against the others.</summary>
[Queued]
[Operation(Area.World, "Walk from one place to another and report the cost")]
internal sealed class WalkReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<WalkReadDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/walk");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("walk"));
        Description(b => b.Refuses(404, 422).AlsoText().Reads(
            new QueryWord("from", "Where the journey starts, as `x,z`, or `x,z,y` to pick which storey of a "
                               + "stacked column is meant. Snapped onto the nearest ground."),
            new QueryWord("to", "Where it ends, as `x,z`, or `x,z,y`."),
            new QueryWord("aim", "Which route to take: `travel` is the shortest, `reach` the one asking for "
                               + "the fewest placed blocks, `comfort` the least edge-hugging of the routes "
                               + $"within {Walk.Detour} blocks of the shortest, `careful` the shortest once drops past a block and "
                               + "sprint jumps are charged as walking. They differ, and the difference is the point.",
                WalkReads.Aims),
            new QueryWord("team", "Whose walk this is. Ground an `enter` rule bars that team from is taken "
                               + "out of it, so a route through an enemy protection is not offered. Absent "
                               + "walks the ground every team shares."),
            new QueryWord("beside", "Every distinct thing recorded within this many cells (Chebyshev) of any "
                               + "cell the route passes through — a wall, a redstone line, an iron cube, a "
                               + "spawn, a wool, a destroyable, a core, a control point, a house, a tree, a "
                               + "boulder or a fluid. 0 to 6, absent asks for none.", Min: 0, Max: 6)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct) is not { } read)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to walk",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var shared = WalkReads.Ground(read);
        var team = WalkReads.Team(Query<string?>("team", isRequired: false), read);
        var ground = WorldWalk.For(shared, read.Doc, team);
        var aim = WalkReads.Aim(Query<string?>("aim", isRequired: false));
        var from = WalkReads.Seat(Query<string?>("from", isRequired: false), shared);
        var to = WalkReads.Seat(Query<string?>("to", isRequired: false), shared);
        if (from is null || to is null)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nowhere to walk between",
                [new Vocabulary.Finding(RequestRules.NothingToRead,
                    "the request states no `from` and `to` within 24 blocks of ground")], ct);
            return;
        }

        var path = Walk.Between(from.Value, to.Value, ground, aim);
        var name = $"{aim}".ToLowerInvariant();
        var besideRadius = Query<int?>("beside", isRequired: false) is { } askedBeside
            ? Math.Clamp(askedBeside, 0, 6) : 0;

        if (path is null)
        {
            var unreached = new WalkReadDto(false, -1, -1, 0, 0, name, [], [], [], 0, 0, 0, [], null);
            if (TextAnswer.Wanted(HttpContext))
            {
                await TextAnswer.WriteAsync(HttpContext, WalkProfile.RenderUnreachable(from.Value, to.Value, name), ct);
                return;
            }
            await Send.OkAsync(unreached, ct);
            return;
        }

        var profile = WalkProfile.Of(path, read.Built.Provenance, ground.BlocksPerCell);
        var beside = WalkProfile.Beside(path, read.Built.Provenance, besideRadius);

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext,
                WalkProfile.Render(from.Value, to.Value, name, path, profile, beside, read.Built.Provenance), ct);
            return;
        }

        await Send.OkAsync(new WalkReadDto(true, path.Cost.Distance, path.Cost.Blocks, path.Cost.Drops,
            path.Cost.WorstDrop, name, [.. path.Cells.Select(cell => new[] { cell.X, cell.Z })],
            [.. path.Places.Select(WalkReads.Spot)],
            [.. profile.Events.Select(step => new WalkStepDto(step.X, step.Z, step.Rise, step.Word))],
            profile.Rises, profile.Falls, profile.WorstStep,
            [.. beside.Select(near => new WalkNeighbourDto(near.Owner.Kind, near.Owner.Unit, near.Owner.Image,
                near.X, near.Z, near.Distance))], WalkReads.Climb(profile.Climb)), ct);
    }
}

/// <summary>GET /api/map/{slug}/goals: how each monument, core and wool room of a built board is found. Every number the
/// goal checks are judged on, whether or not it crosses its limit, with the build step whose blocks roof or hide
/// each goal.</summary>
[Queued]
[Operation(Area.World, "Measure how each monument and core is found from the spawns")]
internal sealed class GoalsReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<List<GoalReadDto>>
{
    public override void Configure()
    {
        Get("/map/{slug}/goals");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("goals"));
        Description(b => b.Refuses(404, 422).AlsoText().Reads(
            new QueryWord("stations", "`1` lists every station of each way in and of the way out to open sky, "
                + "with what its eye sees there. Absent answers the ways' numbers alone.", ["0", "1"]),
            new QueryWord("aim", "Which way each spawn walks. `reach` places the fewest blocks, taking stairs "
                + "and ways round, and is the way the goal checks judge; `travel` is the shortest, building up "
                + $"where that is shorter; `comfort` keeps furthest off an edge within {Walk.Detour} blocks of "
                + "the shortest; `careful` takes stairs over drops and jumps. Absent is `reach`.", WalkReads.Aims)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct) is not { Doc: { } doc } read)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var walk = MapWalk.Built(read.Built, doc);
        var eyes = walk.Eyes!;
        var spawns = NavPoints.Of(doc, (walk.Ground.Bounds.MinX, walk.Ground.Bounds.MinZ, walk.Ground.Bounds.MaxX,
            walk.Ground.Bounds.MaxZ)).Where(point => point.Kind == "spawn").ToList();
        var ground = walk.Ground.Uncovered(eyes.Cover);
        var aim = Query<string?>("aim", isRequired: false) is { } asked ? WalkReads.Aim(asked) : GoalSight.Judged;
        var reads = eyes.Goals.Concat(eyes.Rooms)
            .Select(goal => GoalSight.Read(goal, ground, eyes.StopsSight, eyes.Stands, spawns, aim)).ToList();
        var voidFrom = PgmStudio.Measures.ZoneStatements.Of(read.Built.Standing).Floor;
        IReadOnlyList<(Side Side, double Share)>? FacesOf(GoalRead goalRead) => goalRead.Goal.Kind == "wool room"
            ? PgmStudio.Measures.Extent.Faces(goalRead.Goal.Box.Footprint, PgmStudio.Measures.Extent.FaceReach,
                (x, z) => PgmStudio.Measures.Extent.Void(read.Built.World, read.Built.Provenance, x, z, voidFrom))
            : null;

        if (TextAnswer.Wanted(HttpContext))
        {
            var lines = new List<string>();
            if (reads.Count == 0) lines.Add("the board has no monument, core or wool room");
            foreach (var goalRead in reads)
            {
                lines.AddRange(GoalSight.Describe(goalRead, ground, eyes.CauseAt));
                lines.AddRange(Crowding.Describe(goalRead, eyes.CauseAt));
                lines.AddRange(GoalFooting.Describe(goalRead));
                if (FacesOf(goalRead) is { } faces)
                    lines.Add($"  faces on the void within {PgmStudio.Measures.Extent.FaceReach} blocks: "
                              + string.Join(", ", faces.Select(face => $"{face.Side.Word()} {Math.Round(face.Share * 100)}%")));
            }
            await TextAnswer.WriteAsync(HttpContext, string.Join('\n', lines) + "\n", ct);
            return;
        }

        var stations = Query<string?>("stations", isRequired: false) is "1" or "true";
        await Send.OkAsync([.. reads.Select(goalRead => Dto(goalRead, ground, eyes.CauseAt, FacesOf(goalRead), stations))], ct);
    }

    private static GoalReadDto Dto(GoalRead read, WalkGround ground, Func<int, int, int, string?> causeAt,
        IReadOnlyList<(Side Side, double Share)>? faces, bool stations)
    {
        var box = read.Goal.Box;
        var roof = read.Roof(ground);
        return new GoalReadDto(read.Goal.Kind, read.Goal.Name, read.Goal.Owner,
            [box.MinX, box.MinY, box.MinZ, box.MaxX, box.MaxY, box.MaxZ],
            read.Seat is { } seat ? WalkReads.Spot(seat) : null, read.SkyWalk,
            roof is { } at ? [at.X, at.Y, at.Z] : null,
            roof is { } over ? causeAt(over.X, over.Y, over.Z) : null,
            read.Around, Math.Round(read.SeenFrom, 3), GoalSight.MostlyBy(causeAt, read.Hiders)?.Step,
            [.. read.Journeys.Select(journey => new GoalJourneyDto(journey.Team, journey.Attacks,
                WalkReads.Spot(journey.From), journey.Length,
                journey.SeenAhead is { } ahead ? Math.Round(ahead, 3) : null,
                journey.SeenAround is { } around ? Math.Round(around, 3) : null,
                Math.Round(journey.Roofed, 3), journey.SkySwitches,
                GoalSight.MostlyBy(causeAt, journey.Hiders)?.Step,
                Math.Round(journey.Crowded, 3), WalkReads.Spot(journey.MostCrowded.Place),
                WalkReads.Climb(journey.Climb),
                journey.Narrowest is { } narrow
                    ? new WalkNarrowDto(narrow.Breadth, WalkReads.Spot(narrow.From), WalkReads.Spot(narrow.To)) : null,
                stations ? StationsOf(journey.Stations) : null))],
            [.. read.Ways.Select(way => new GoalWayDto(way.Width, WalkReads.Spot(way.Middle), way.Bridged))],
            faces?.Select(face => new RoomFaceDto(face.Side.Word(), face.Share, PgmStudio.Measures.Extent.OnTheVoid(face.Share))).ToList(),
            stations ? StationsOf(read.SkyWay ?? []) : null,
            read.Crowd is { } crowd ? Math.Round(crowd.Share, 3) : null,
            read.Crowd is { } crowded ? GoalSight.MostlyBy(causeAt, crowded.Blocks)?.Step : null,
            read.Rise?.Rise, read.Rise is { } fallen ? Math.Round(fallen.FallenShare, 3) : null,
            read.Rise is { } empty ? Math.Round(empty.VoidShare, 3) : null, read.Rise?.Platform);
    }

    private static List<GoalStationDto> StationsOf(IReadOnlyList<JourneyStation> stations) =>
        [.. stations.Select(station => new GoalStationDto(WalkReads.Spot(station.Place),
            Math.Round(station.Along, 4), Math.Round(station.Facing, 1), station.SeenAhead, station.SeenAround,
            station.Roofed, Math.Round(station.Crowded, 3), station.Grade, station.Breadth))];
}

/// <summary>GET /api/map/{slug}/transect — a polyline walked block by block, answered as numbers. A column
/// says what is at a coordinate; this says whether a player can walk between two of them, since a claim about
/// a shape — a bank, a wall, a stair, a basin — is a profile and never a point. <c>points</c> is the line as
/// <c>x,z;x,z[;x,z…]</c>, at least two; <c>every</c> thins the stations, and <c>beside</c> above zero also
/// lists every distinct claim within that many cells of the line.</summary>
[Queued]
[Operation(Area.World, "Walk a line block by block")]
internal sealed class TransectReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<TransectDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/transect");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("transect"));
        Description(b => b.Refuses(404, 422).Reads(
            new QueryWord("points", "The line to walk, as `x,z;x,z[;x,z…]` — at least two points, walked "
                + "block by block between each consecutive pair."),
            new QueryWord("every", "Thin the stations to one every this many blocks walked, 1 to 8. Absent is 1, "
                + "and out of range clamps.", Min: 1, Max: 8),
            new QueryWord("beside", "List every distinct claim within this many cells of any station, 0 to 6. "
                + "Absent is 0, which asks for none.", Min: 0, Max: 6))
            .AlsoText());
    }

    private int? OptionalInt(string name) => Query<int?>(name, isRequired: false);

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var points = new List<(int X, int Z)>();
        var raw = Query<string?>("points", isRequired: false) ?? "";
        foreach (var piece in raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = piece.Split(',', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !int.TryParse(pair[0], out var x) || !int.TryParse(pair[1], out var z))
            {
                await Refusals.WriteAsync(HttpContext, 422, "unreadable point",
                    [new Vocabulary.Finding(RequestRules.Unreadable,
                        $"the request's `points` entry '{piece}' is not two whole numbers", Field: "points")], ct);
                return;
            }
            points.Add((x, z));
        }
        if (points.Count < 2)
        {
            await Refusals.WriteAsync(HttpContext, 422, "not enough points",
                [new Vocabulary.Finding(RequestRules.Unreadable,
                    $"the request's `points` has {Wording.Count(points.Count, "point")}, less than 2", Field: "points")], ct);
            return;
        }

        var xSpan = SectionText.Span(read.Built.World, SectionAxis.AlongZ);
        var zSpan = SectionText.Span(read.Built.World, SectionAxis.AlongX);
        foreach (var point in points)
            if (xSpan is not { } xRange || zSpan is not { } zRange
                || point.X < xRange.Min || point.X > xRange.Max || point.Z < zRange.Min || point.Z > zRange.Max)
            {
                await Refusals.WriteAsync(HttpContext, 422, "point outside the world",
                    [new Vocabulary.Finding(RequestRules.NothingToRead,
                        xSpan is { } known && zSpan is { } knownZ
                            ? $"point ({point.X}, {point.Z}) is not between ({known.Min}, {knownZ.Min}) and "
                              + $"({known.Max}, {knownZ.Max}), the corners of the world"
                            : $"point ({point.X}, {point.Z}) is in a world with no chunks",
                        Field: "points")], ct);
                return;
            }

        var every = OptionalInt("every") is { } askedEvery ? Math.Clamp(askedEvery, 1, 8) : 1;
        var beside = OptionalInt("beside") is { } askedBeside ? Math.Clamp(askedBeside, 0, 6) : 0;

        var walked = Transect.Walk(read.Built.World, read.Built.Provenance, read.Built.Surface,
            read.Built.Columns, points, every, beside);

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, Transect.Render(walked, points, every, beside), ct);
            return;
        }

        await Send.OkAsync(new TransectDto(
            [.. walked.Stations.Select(station => new TransectStationDto(station.X, station.Z, station.Ground,
                station.Surface, station.Fluid, station.Top, station.Standing, station.Step, station.Word))],
            walked.Rises, walked.Falls, walked.WorstStep, walked.Barriers, walked.Scrambles, walked.Drops,
            walked.Events,
            [.. walked.Beside.Select(n => new TransectNeighbourDto(n.Kind, n.Unit, n.Image, n.X, n.Z))]), ct);
    }
}

/// <summary>GET /api/map/{slug}/stroke — a drawn stroke walked end to end, down its own centreline. A stroke
/// marked <c>route: true</c> makes every other prop keep its distance and nothing read the stroke itself:
/// <c>walk</c> answers the way a player would choose between two points, which is not the way the author
/// drew. <c>id</c> names the stroke, <c>image</c> which of the symmetry orbit's roads to walk.</summary>
[Queued]
[Operation(Area.World, "Walk a drawn stroke along its centreline")]
internal sealed class RouteReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<StrokeReadDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/stroke");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("stroke"));
        Description(b => b.AlsoText().Refuses(404, 422).Reads(
            new QueryWord("id", "Which stroke of the dressing document to walk, by its own id."),
            new QueryWord("image", "Which image of the symmetry orbit, 0 for the one the author drew. Absent "
                + "walks that one, and out of range clamps.", Min: 0)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var id = Query<string?>("id", isRequired: false) ?? "";
        var walked = StrokeRead.Of(read.Built, id, Query<int?>("image", isRequired: false) ?? 0);
        if (walked is null)
        {
            var drawn = StrokeRead.Ids(read.Built);
            await Refusals.WriteAsync(HttpContext, 422, "no such stroke",
                [new Vocabulary.Finding(RequestRules.NoSuchSubject,
                    drawn.Count == 0
                        ? $"the request names stroke '{id}', which the layout does not have"
                        : $"the request names stroke '{id}', which is not one of {string.Join(", ", drawn)}",
                    Field: "id")], ct);
            return;
        }

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, StrokeRead.Render(walked), ct);
            return;
        }

        await Send.OkAsync(new StrokeReadDto(walked.Id, walked.Image, walked.Images, walked.ClaimsGround,
            [.. walked.Stations.Select(station => new StrokeStationDto(station.X, station.Z, station.Ground,
                station.Paved, station.Material, station.Step, station.Word))],
            walked.Paved, walked.Rises, walked.Falls, walked.WorstStep, walked.Events,
            [.. walked.Materials.Select(run => new StrokeRunDto(run.Material, run.Cells))], walked.MaterialRuns,
            [.. walked.Gaps.Select(gap => new StrokeGapDto(gap.FromX, gap.FromZ, gap.ToX, gap.ToZ, gap.Cells))]), ct);
    }
}

/// <summary>GET /api/map/{slug}/themes/census: what each theme of a board covers and borders.</summary>
[Queued]
[Operation(Area.World, "Count the ground cells by the theme that paints them")]
internal sealed class ThemeCensusReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest<ThemeCensusResultDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/themes/census");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("themes/census"));
        Description(b => b.Refuses(404).AlsoText());
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var census = ThemeCensus.Compute(read.Built);
        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, ThemeCensus.Render(census), ct);
            return;
        }
        await Send.OkAsync(new ThemeCensusResultDto(census.Themes, census.Palette,
            [.. census.ByTheme.Select(row => new ThemeCensusDto(row.Id, row.Cells, row.Share, row.Materials, row.MaterialCount))],
            [.. census.Adjacency.Select(border => new ThemeBorderDto(border.A, border.B, border.Cells))]), ct);
    }
}

/// <summary>GET /api/map/{slug}/record: every step of the finished build in order, as text.</summary>
[Queued]
[Operation(Area.World, "Read the build record step by step")]
internal sealed class RecordReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/record");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("record"));
        Description(b => b.PlainText().Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var read = await WorldReads.LoadAsync(HttpContext, map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await HttpContext.Response.WriteAsync(BuildRecordText.Of(map.Slug, read.Built.Provenance, read.Built.Dressing), ct);
    }
}
