using PgmStudio.Vocabulary;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Domain;
using PgmStudio.Export;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Render;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Analysis.Scan;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Painting;

namespace PgmStudio.Api.Endpoints;

/// <summary> Reading a built world back — its pictures and its text reads, over HTTP as well as behind
/// <c>PgmStudio.RoundTrip</c>'s flags. <para><b>Everything an agent does runs through the API and the API
/// describes itself, except the one thing it does after building: look at what it built.</b> A renderer reachable
/// only from a .NET binary is a capability no schema names, so a brief had to carry a table of flags and an agent
/// had to know the binary existed. These are the same renderers, over the same world, answering over HTTP — and
/// what each one draws is written once, as the endpoint description the schema publishes.</para>
/// <para><b>The world is built from the stored documents, once.</b> A map that ships its own region files has one
/// on disk, but a sketch-authored map's world exists only as the layout and the intent it is derived from — the
/// same position <c>GET …/export</c> is in — and <see cref="BuiltWorlds"/> builds it once for every read and the
/// export to share. The build here runs <b>no gate</b>, deliberately: a board
/// that fails one is exactly the board somebody needs to look at, and a read-back that refuses the broken case is
/// a read-back that is never there when it is wanted.</para>
/// <para>The map document is projected from the resolved intent rather than composed through the export, for the
/// same reason: the projection is what the overlays need — the spawns, the goals and the apply rules a picture
/// draws on top of the terrain — and going through the export would lose the world to the first gate that
/// fired.</para>
/// <para><b>Doc</b> — The projected map document as read, which the walk needs for the <c>enter</c> rules a named
/// team is barred by — the same projection <paramref name="Map"/> is deserialized from.</para>
/// <para><b>LaidTo</b> — The symmetry the world was built to, or null where nothing states one.</para></summary>
internal sealed record BuiltRead(BuiltWorld Built, MapXml? Map, string Name,
    Dictionary<string, object?>? Doc = null, SymmetryIntent? LaidTo = null);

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
        MapRow map, MapReader reader, MapArtifactStore artifacts, CancellationToken ct) =>
        await DocumentsAsync(map, reader, artifacts, ct) is { } documents ? Build(map, documents) : null;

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

    /// <summary>The world <paramref name="documents"/> build, with the map document projected onto it; given
    /// <paramref name="stage"/>, the world as it stood at that stage of the build.</summary>
    public static BuiltRead Build(MapRow map, WorldDocuments documents, string? stage = null)
    {
        var built = BuiltWorlds.Of(documents.LayoutJson, documents.Intent, stage, documents.PlacesJson);

        // The overlays read a map document, and the one that describes this world is the projection of the
        // intent the build just resolved — spawns snapped to the structures it placed, goal locations filled
        // in from the cubes it cast. Projected here rather than read off the stored document, which was
        // written before any of that was known.
        MapXml? projected = null;
        Dictionary<string, object?>? asRead = null;
        if (documents.Doc is { } doc)
            try
            {
                IntentGenerator.Apply(doc, built.ResolvedIntent);
                asRead = doc;
                projected = Deserializer.FromDict(doc);
            }
            catch (Exception fault) when (fault is InvalidOperationException or KeyNotFoundException
                                              or FormatException or ArgumentException)
            {
                // A document that will not project costs the overlays and not the picture. The terrain is what
                // was asked for; the markers on top of it are the part that needs a readable document.
            }

        return new BuiltRead(built, projected, map.Slug, asRead, LaidTo(documents.LayoutJson, built.ResolvedIntent));
    }

    /// <summary>The world as chunks, with the columns its map document opens to bridging — what
    /// <c>reach</c> and <c>render/traversability</c> are both drawn from. A world whose document did not read
    /// has nothing bridged.</summary>
    public static (IReadOnlyList<AnvilRegion.Chunk> Chunks, HashSet<(int X, int Z)>? Bridgeable) Reach(BuiltRead read)
    {
        List<AnvilRegion.Chunk> chunks = [.. AnvilRegion.FromWorld(read.Built.World)];
        return (chunks, read.Doc is { } doc ? BridgeableColumns.Of(read.Built.World, doc) : null);
    }

    /// <summary>The symmetry the world was built to.
    ///
    /// <para><b>The layout's own setup answers it.</b> That is the mode and centre the rasteriser fans every
    /// mirroring group by, so it is the turn the blocks actually took — and it is where a board authored
    /// through the plan states its symmetry, since the compile writes the plan's <c>globals.symmetry</c>
    /// there. The intent's <see cref="SymmetryIntent"/> is what fans the <em>intent</em> — a spawn, a goal —
    /// and a board can carry one without the other, so it answers where the layout states nothing. Null
    /// where neither does, which reads as a board laid to no symmetry at all.</para></summary>
    private static SymmetryIntent? LaidTo(string layoutJson, MapIntent intent)
    {
        var setup = SketchLayout.Stated(layoutJson)?.Setup;
        return setup?.MirrorMode is { Length: > 0 } mode
            ? new SymmetryIntent { Mode = mode, CenterX = setup.Center?.Cx ?? 0, CenterZ = setup.Center?.Cz ?? 0 }
            : intent.Symmetry;
    }
}

/// <summary>One world read that answers a picture: the world is loaded once, the view is drawn, and a view
/// that draws nothing is a 422 rather than an empty image. A picture already kept, and the 304 that says the
/// browser holds it, are answered without a turn in the build queue; only a world that has to be built waits.</summary>
[Queued(OnMiss = true)]
internal abstract class WorldRenderEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    /// <summary>How many pixels a block takes, clamped to <see cref="ScaleRange"/>.</summary>
    protected int Scale => Query<int?>("scale", isRequired: false) is { } asked
        ? Math.Clamp(asked, ScaleRange.Least, ScaleRange.Most) : ScaleRange.Absent;

    /// <summary>The scale a read takes: 1–16, default 4, for a read drawing a block as a flat square. Bigger
    /// than a preview's scale because these draw a whole board rather than a swatch, and a board at one pixel a
    /// block is a thumbnail.</summary>
    protected virtual (int Least, int Most, int Absent) ScaleRange => (1, 16, 4);

    protected int? OptionalInt(string name) => Query<int?>(name, isRequired: false);

    /// <summary>The `layer` word, for the reads that project a column to one cell. Declared here rather than
    /// per endpoint so the four of them cannot describe the same word four ways.</summary>
    /// <summary>The stage of the build to draw the world at, as the build record names it.</summary>
    protected static QueryWord Stage => new("stage",
        "Draw the world as it stood after this stage of the build: `shapes`, `shape <id>`, `modifier <id>`, `ground`, "
        + "`structures`, `gameplay`, `paint`, each `carve <id>`, `spawner pads`, `props`, `snow`, `score boxes` or `observer`. "
        + "Absent draws the finished world. `GET …/record` lists the stages a map has.");

    protected static QueryWord LayerWord => new("layer",
        "Draw one layer of a stacked board: the named sketch layer's own ground and everything standing on "
        + "it, up to whatever the next layer starts at. Absent draws the whole world, which on a stacked "
        + "board is the topmost layer and whatever shows past it.");

    /// <summary>Whether this read narrows to a layer. The reads that keep Y — `section`, `column` — and the
    /// two that walk the ground rather than draw it — `traversability`, `walk` — do not: the first two show
    /// every layer already and the last two answer per layer without being asked.</summary>
    protected virtual bool Layered => false;

    protected abstract byte[]? Draw(BuiltRead read);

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
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var stage = Query<string?>("stage", isRequired: false) is { Length: > 0 } stated ? stated : null;
        if (stage is not null && !StagedWorld.StagesOf(documents.LayoutJson).Contains(stage))
        {
            await Refusals.WriteAsync(HttpContext, 400, "no such stage",
                [new Vocabulary.Finding(RequestRules.Unreadable,
                    $"the stage '{stage}' is not one of {string.Join(", ", StagedWorld.StagesOf(documents.LayoutJson))}",
                    Field: "stage")], ct);
            return;
        }

        var wantsText = TextAnswer.Wanted(HttpContext);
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
        var read = WorldReads.Build(map, documents, stage);

        if (Layered && Query<string?>("layer", isRequired: false) is { Length: > 0 } asked)
        {
            var view = WorldLayer.Of(read.Built.World, read.Built.Columns, asked, read.Built.Provenance);
            if (view is null)
            {
                var names = WorldLayer.Names(read.Built.Columns);
                await Refusals.WriteAsync(HttpContext, 422, "no such layer",
                    [new Vocabulary.Finding(RequestRules.NoSuchSubject,
                        names.Count == 0
                            ? $"the request names layer '{asked}', which the layout does not have"
                            : $"the request names layer '{asked}', which is not one of {string.Join(", ", names)}")], ct);
                return;
            }
            read = read with
            {
                Built = read.Built with
                {
                    World = view.World, Provenance = view.Provenance, Ground = view.Ground ?? read.Built.Ground,
                },
            };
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

/// <summary>GET /api/map/{slug}/render/topdown — the board from above, one question per image.
/// <c>subject</c> picks what is drawn: <c>ground</c> the terrain alone, <c>structure</c>, <c>prop</c> and
/// <c>schematic</c> each one kind of thing the build recorded itself placing (the provenance sidecar, so it draws
/// what was authored rather than the blocks that look like it), <c>foliage</c> the planting, <c>objectives</c> the goals and spawns, <c>combined</c>
/// all of it. <c>material</c> switches the colouring from category to the real palette. The one read for
/// "what did I build and where"; it keeps no Y, so a riser, a ramp's steps and a room's floor are invisible
/// in it — <c>section</c> and <c>column</c> are the two that do.</summary>
[Operation(Area.World, "Draw the board from above")]
internal sealed class TopDownReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/topdown");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/topdown"));
        Description(b => b.Png().Refuses(404, 422).Reads(Stage, 
            new QueryWord("subject", "What to draw. Absent draws them all together. `structure`, `prop` and "
                + "`schematic` are each one kind of thing: what the build stamped or derived, what the dressing "
                + "grew from its variables, and the fixed bodies, a ship, a balloon, a statue, over the terrain "
                + "they stand on or fly above.",
                ["ground", "structure", "prop", "schematic", "foliage", "objectives", "combined"]),
            new QueryWord("material",
                "Present colours by the real block palette instead of by category. The category reading is "
                + "what answers \"what kind of thing is here\"; the material reading answers \"what is it "
                + "made of\"."),
            new QueryWord("ymax", "Ignore everything above this height, for looking under a roof or a canopy."),
            LayerWord,
            new QueryWord("scale", "Pixels a block takes, 1 to 16. Absent draws at 4, and out of range clamps.", Min: 1, Max: 16)));
    }

    protected override bool Layered => true;

    protected override string Empty => "the world has no column that is not air";

    protected override byte[]? Draw(BuiltRead read) => TopDownRender.Png(
        read.Built.World, read.Map, Scale, OptionalInt("ymax"), read.Name,
        Query<string?>("material", isRequired: false) is not null
            ? TopDownColorMode.Material : TopDownColorMode.Category,
        Enum.TryParse<TopDownSubject>(Query<string?>("subject", isRequired: false), ignoreCase: true, out var subject)
            ? subject : TopDownSubject.Combined,
        read.Built.Provenance);
}

/// <summary>GET /api/map/{slug}/render/section — a vertical cut with a Y scale, and one of only two reads
/// that keep Y at all. <c>axis</c> is <c>x</c> or <c>z</c> (which way the cut runs), <c>from</c>/<c>to</c> its
/// extent along that axis and <c>at</c> the other coordinate it is taken at. Without <c>depth</c> it samples
/// <b>one plane</b>, so anything a few blocks either side is not in the picture — a cut through a house that
/// misses its walls reads as floor, air, roof, which is a correct reading of that plane rather than a broken
/// building. With <c>depth</c> it projects that many blocks behind the cut, each column taking the nearest
/// block there, drawn in its own material dimmed by how far back it stands.</summary>
[Operation(Area.World, "Draw a vertical cut with a height scale")]
internal sealed class SectionReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/section");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/section"));
        Description(b => b.Png().Refuses(404, 422).Reads(Stage, 
            new QueryWord("axis", "Which way the cut runs. Absent runs along x.", ["x", "z"]),
            new QueryWord("from", "Where the cut starts along that axis. Absent is -64."),
            new QueryWord("to", "Where it ends. Absent is 64."),
            new QueryWord("at", "The other coordinate the plane is taken at. Absent is 0."),
            new QueryWord("ymin", "The lowest course drawn. Absent draws from the lowest block in the cut."),
            new QueryWord("ymax", "The highest. Absent draws to the highest block in the cut."),
            new QueryWord("scale", "Pixels a block takes, 1 to 16. Absent draws at 4, and out of range clamps.", Min: 1, Max: 16),
            new QueryWord("depth", "How many blocks behind the plane to project, 0 to 16. Absent samples the "
                + "one-block slice; above 0 each column takes the nearest block at or behind the cut, drawn "
                + "in its own material dimmed by how far back it stands.", Min: 0, Max: 16),
            new QueryWord("every", "For the text answer, one character per this many blocks across. Absent is "
                + "1. Ignored for the picture.", Min: 1, Max: 8))
            .AlsoText());
    }

    /// <summary>Set while drawing when <c>at</c> falls outside the world, so the refusal names the range a
    /// cut can be taken at. A coordinate outside the world is a fault rather than a picture, and a blank
    /// image is the slowest possible way to be told so.</summary>
    private string? _offWorld;

    protected override string Empty => _offWorld ?? "the cut has no block along it";

    /// <summary>The axis and the coordinate the cut is taken at, shared by the picture and the text — both
    /// refuse the same way when <c>at</c> falls outside the world.</summary>
    private (SectionAxis Axis, int At)? Plane(BuiltRead read)
    {
        var axis = string.Equals(Query<string?>("axis", isRequired: false), "z", StringComparison.OrdinalIgnoreCase)
            ? SectionAxis.AlongZ : SectionAxis.AlongX;
        var at = OptionalInt("at") ?? 0;

        // A cut along x is taken at a z and a cut along z at an x, which is the thing about this route
        // easiest to have backwards — so the refusal names the axis as well as the range.
        if (SectionRender.Span(read.Built.World, axis) is { } span
            && (at < span.Min || at > span.Max))
        {
            var named = axis == SectionAxis.AlongX ? "z" : "x";
            _offWorld = $"the request's `at` is {at}, not between {span.Min} and {span.Max}, the {named} the world spans";
            return null;
        }
        return (axis, at);
    }

    protected override byte[]? Draw(BuiltRead read)
    {
        if (Plane(read) is not { } plane) return null;
        return SectionRender.Png(read.Built.World, plane.Axis,
            OptionalInt("from") ?? -64, OptionalInt("to") ?? 64, plane.At,
            Scale, OptionalInt("ymin"), OptionalInt("ymax"), depth: OptionalInt("depth") ?? 0);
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

/// <summary>GET /api/map/{slug}/render/heightmap — elevation as tone, with contour lines every
/// <c>contour</c> blocks (default 4). The read for whether the ground came out in the shape it was drawn as,
/// and the one that shows a flat pad butted against a hill as the ruled edge it is.</summary>
[Operation(Area.World, "Draw the elevation with contour lines")]
internal sealed class HeightmapReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/heightmap");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/heightmap"));
        Description(b => b.Png().AlsoText().Refuses(404, 422).Reads(Stage, 
            new QueryWord("contour", "Blocks between contour lines. Absent draws one every 4."),
            new QueryWord("grey", "Present draws elevation in grey rather than in tone, for a board whose own "
                + "palette fights the height reading."),
            LayerWord,
            new QueryWord("scale", "Pixels a block takes, 1 to 16. Absent draws at 4, and out of range clamps.", Min: 1, Max: 16),
            new QueryWord("every", "For `?format=text`: sample every Nth block, 1 to 8. Absent takes the "
                + "smallest that keeps the grid at most 100 characters wide.", Min: 1, Max: 8)));
    }

    protected override bool Layered => true;

    protected override string Empty => "the world has no ground column";

    protected override byte[]? Draw(BuiltRead read) => HeightProfileRender.Png(
        read.Built.World, Scale, OptionalInt("contour") ?? 4,
        Query<string?>("grey", isRequired: false) is not null,
        markFluid: true, drawContours: true, read.Name);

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
    /// <summary>The map's own spawns and goals, as the single point each overprints — the same overlay
    /// extraction <see cref="TopDownRender.Overlays"/> draws as boxes, reduced to the box's own middle. Empty
    /// with no projected document, which is the reading with nothing to overprint rather than a fault.</summary>
    public static IReadOnlyList<(string Kind, int X, int Z)> Markers(MapXml? map)
    {
        if (map is null) return [];
        var markers = new List<(string Kind, int X, int Z)>();
        foreach (var overlay in TopDownRender.Overlays(map))
        {
            var kind = overlay.Label.StartsWith("spawn", StringComparison.Ordinal) ? "spawn"
                : overlay.Label.StartsWith("destroyable", StringComparison.Ordinal)
                    || overlay.Label.StartsWith("core", StringComparison.Ordinal)
                    || overlay.Label.StartsWith("wool", StringComparison.Ordinal) ? "goal"
                : null;
            if (kind is null) continue;
            markers.Add((kind, (overlay.Box.MinX + overlay.Box.MaxX) / 2, (overlay.Box.MinZ + overlay.Box.MaxZ) / 2));
        }
        return markers;
    }

    /// <summary>The smallest sample step that keeps a text grid within a hundred characters — the read is
    /// meant for a terminal, and a board wider than one is unreadable at 1:1.</summary>
    public static int DefaultEvery(IReadOnlyDictionary<(int X, int Z), int> surface)
    {
        if (surface.Count == 0) return 1;
        var width = surface.Keys.Max(cell => cell.X) - surface.Keys.Min(cell => cell.X) + 1;
        for (var every = 1; every < 8; every++)
            if ((width + every - 1) / every <= 100) return every;
        return 8;
    }
}

/// <summary>GET /api/map/{slug}/reach — which standing ground no player can get to, and why, as
/// <c>text/plain</c>. The text twin of <c>render/traversability</c>: the picture colours the navigable
/// components and this says which of them nobody can arrive on, so the two are the same partition read two
/// ways and cannot disagree.
///
/// <para>It states nothing as wrong. A board is free to carry ground no player reaches — scenery, a side
/// observer island, a shelf above the build ceiling — and the reading exists because a shape stranded by
/// accident looks exactly the same, and only the author knows which they drew.</para></summary>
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

        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var (chunks, bridgeable) = WorldReads.Reach(read);
        var walked = TraversabilityRender.Read(chunks, read.Map, bridgeable);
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

/// <summary>GET /api/map/{slug}/incline — how steeply the ground is inclined, cell by cell, as characters:
/// the angle a slope band is picked by, in the grid the heightmap already reads elevation in.
/// <c>text/plain</c> always, because the picture that would answer the same question is
/// <c>render/surface</c> — what a mask <em>did</em> — and this is the number it did it on.</summary>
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

        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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

        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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
            if (kinds.FirstOrDefault(kind => !PgmStudio.Vocabulary.ArtefactKinds.All.Contains(kind)) is { } unknown)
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
            [.. PgmStudio.Vocabulary.ArtefactKinds.All.Select(kind => new ArtefactCountDto(kind,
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

        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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

/// <summary>GET /api/map/{slug}/render/surface — the paint, read as the tone families
/// <c>TerrainPalette.Families</c> names, so a board can be checked against the palette it was authored from.
/// Magenta is the honest answer for a block no family claims, and the legend says how many.</summary>
[Operation(Area.World, "Draw the paint by tone family")]
internal sealed class SurfaceReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/surface");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/surface"));
        Description(b => b.Png().Refuses(404, 422).Reads(Stage, 
            LayerWord,
            new QueryWord("scale", "Pixels a block takes, 1 to 16. Absent draws at 4, and out of range clamps.", Min: 1, Max: 16)));
    }

    protected override bool Layered => true;

    protected override string Empty => "the world has no column";

    protected override byte[]? Draw(BuiltRead read) => SurfaceReport.Png(read.Built.World, Scale);
}

/// <summary>GET /api/map/{slug}/render/traversability — the navigable components, with the spawns and goals
/// drawn on them. Headroom is what a player's body passes through rather than air, so a flower, a torch, a
/// carpet and a cobweb leave a column navigable while a fence, a wall and a chest
/// stop it.</summary>
[Operation(Area.World, "Draw the walkable components with spawns and goals")]
internal sealed class TraversabilityReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/traversability");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/traversability"));
        Description(b => b.Png().Refuses(404, 422).Reads(Stage, new QueryWord("scale", "Pixels a block takes, 1 to 16. Absent draws at 4, and out of range clamps.", Min: 1, Max: 16)));
    }

    protected override string Empty => "the world has no ground column";

    protected override byte[]? Draw(BuiltRead read)
    {
        var (chunks, bridgeable) = WorldReads.Reach(read);
        return TraversabilityRender.Png(chunks, read.Map, bridgeable, Scale);
    }
}

/// <summary>GET /api/map/{slug}/render/structures — the building census by block material, for a world the
/// studio did <b>not</b> build. On one it did, <c>render/topdown?subject=structure</c> is the read to take:
/// this one finds roofs by material and cannot see a town in stone and quartz, while the structure
/// layer draws what the build recorded itself placing.</summary>
[Operation(Area.World, "Count the buildings of a scanned world by material")]
internal sealed class StructuresReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/structures");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/structures"));
        Description(b => b.Png().Refuses(404, 422).Reads(Stage, 
            new QueryWord("minarea", "The smallest footprint counted as a structure, in blocks. Absent is 16."),
            LayerWord,
            new QueryWord("scale", "Pixels a block takes, 1 to 16. Absent draws at 4, and out of range clamps.", Min: 1, Max: 16)));
    }

    protected override bool Layered => true;

    protected override string Empty => "the world has no column";

    protected override byte[]? Draw(BuiltRead read) => StructureFinder.Png(
        read.Built.World, Scale, OptionalInt("minarea") ?? 16, provenance: read.Built.Provenance);
}

/// <summary>GET /api/map/{slug}/render/mirror — what the board looks like against its own symmetry: the
/// columns that agree with their image, and the ones that do not. The read for whether a board a caller
/// believes is symmetric actually is.</summary>
[Operation(Area.World, "Draw where the board breaks its own symmetry")]
internal sealed class MirrorReadEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : WorldRenderEndpoint(repo, reader, artifacts)
{
    public override void Configure()
    {
        Get("/map/{slug}/render/mirror");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/mirror"));
        Description(b => b.Png().Refuses(404, 422).Reads(Stage, 
            new QueryWord("mode", "Which symmetry to compare against. Absent uses the one the board was laid "
                                + "to — its layout's, or its intent's where the layout states none.",
                SymmetryModes.All),
            new QueryWord("scale", "Pixels a block takes, 1 to 16. Absent draws at 4, and out of range clamps.", Min: 1, Max: 16)));
    }

    protected override string Empty => "the world has no column";

    protected override byte[]? Draw(BuiltRead read) => MirrorReport.Png(
        read.Built.World, Scale,
        Query<string?>("mode", isRequired: false) ?? read.LaidTo?.Mode,
        read.LaidTo?.CenterX ?? 0,
        read.LaidTo?.CenterZ ?? 0);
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
        "Draw only the blocks inside this volume, as `x0,y0,z0,x1,y1,z1` in either corner order, both corners "
        + "inclusive. Absent draws the whole board.");

    protected override (int Least, int Most, int Absent) ScaleRange => (1, 8, 3);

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
    protected BlockBox? Box
    {
        get
        {
            if (Query<string?>("box", isRequired: false) is not { } asked) return null;
            return BlockBox.TryParse(asked, out var box)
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
        BoardIsometric.Isometric(read.Built, Quarter, Scale, read.Name, Box);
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
        BoardIsometric.XRay(read.Built, Quarter, Scale, read.Name, Box)?.Png;

    protected override string? Text(BuiltRead read)
    {
        var (cavities, blocks) = BoardIsometric.Scan(read.Built);
        return blocks == 0 ? null : BoardIsometric.VoidText(cavities, blocks);
    }
}

/// <summary>
/// GET /api/map/{slug}/column?at=x,z&amp;at=x,z — one or more columns bedrock-to-sky, every block named, as
/// <c>text/plain</c>.
///
/// <para><b>The workhorse, and the only honest answer.</b> Every picture beside it is a projection: a layer
/// stack, a wall's courses, a stamped room's floor, a goal's clearance and a void column are none of them
/// visible from above, and a section shows only the plane it cuts. This shows what is actually at a
/// coordinate — which is why it is the read to reach for when a picture and a document disagree.</para>
///
/// <para>Text rather than JSON because it is read by a person or an agent rather than parsed, and because it
/// is the one read a caller with no image reader can act on — the same reason the plan grid and the flow
/// account answer as characters.</para>
///
/// <para>Beside each block stands what laid it, off the build record (<see cref="WorldProvenance.LaidAt"/>): the step,
/// the thing and part where one laid it, and for a block the paint laid the layer, theme, band and the rule that
/// chose it.</para>
///
/// <para>The header carries the terrain's <b>inclination</b> at the cell, in degrees from level — the same
/// <see cref="ColumnProfile.Slope"/> an angle mask is read against, so what a theme's slope bands
/// claim can be checked at a coordinate instead of inferred from the block that came out. Absent on a column
/// the terrain surface does not cover.</para>
/// </summary>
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

        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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
                    + (read.Built.Provenance.LaidAt(cell.X, block.Y, cell.Z)?.ToString() ?? "-"));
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
        if (Cells.SnapToWalkable((x, z), ground.Footprint, 24) is not { } cell) return null;
        return parts.Length == 3 && int.TryParse(parts[2], out var y)
            ? ground.Nearest(cell, y)
            : ground.Stand(cell);
    }

    public static WalkAim Aim(string? asked) => asked?.ToLowerInvariant() switch
    {
        "reach" => WalkAim.Reach,
        "comfort" => WalkAim.Comfort,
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
                               + $"within {Walk.Detour} blocks of the shortest. They differ, and the "
                               + "difference is the point.",
                ["travel", "reach", "comfort"]),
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
        if (await WorldReads.LoadAsync(map, reader, artifacts, ct) is not { } read)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to walk",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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
        var name = aim switch { WalkAim.Reach => "reach", WalkAim.Comfort => "comfort", _ => "travel" };
        var besideRadius = Query<int?>("beside", isRequired: false) is { } askedBeside
            ? Math.Clamp(askedBeside, 0, 6) : 0;

        if (path is null)
        {
            var unreached = new WalkReadDto(false, -1, -1, 0, 0, name, [], [], [], 0, 0, 0, []);
            if (TextAnswer.Wanted(HttpContext))
            {
                await TextAnswer.WriteAsync(HttpContext, WalkProfile.RenderUnreachable(from.Value, to.Value, name), ct);
                return;
            }
            await Send.OkAsync(unreached, ct);
            return;
        }

        var profile = WalkProfile.Of(path, read.Built.Provenance);
        var beside = WalkProfile.Beside(path, read.Built.Provenance, besideRadius);

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext,
                WalkProfile.Render(from.Value, to.Value, name, path, profile, beside, read.Built.Provenance), ct);
            return;
        }

        await Send.OkAsync(new WalkReadDto(true, path.Cost.Distance, path.Cost.Blocks, path.Cost.Drops,
            path.Cost.WorstDrop, name, [.. path.Cells.Select(cell => new[] { cell.X, cell.Z })],
            [.. path.Places.Select(place => new[] { place.X, place.Z, place.Y })],
            [.. profile.Events.Select(step => new WalkStepDto(step.X, step.Z, step.Rise, step.Word))],
            profile.Rises, profile.Falls, profile.WorstStep,
            [.. beside.Select(near => new WalkNeighbourDto(near.Owner.Kind, near.Owner.Unit, near.Owner.Image,
                near.X, near.Z, near.Distance))]), ct);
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
            new QueryWord("steps", "`1` lists every location of each way in and of the way out to open sky, "
                + "with what its eye sees there. Absent answers the ways' numbers alone.", ["0", "1"]),
            new QueryWord("aim", "Which way each spawn walks. `reach` places the fewest blocks, taking stairs "
                + "and ways round, and is the way the goal checks judge; `travel` is the shortest, building up "
                + $"where that is shorter; `comfort` keeps furthest off an edge within {Walk.Detour} blocks of "
                + "the shortest. Absent is `reach`.", ["reach", "travel", "comfort"])));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.LoadAsync(map, reader, artifacts, ct) is not { Doc: { } doc } read)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var walk = MapWalk.Built(read.Built, doc);
        var eyes = walk.Eyes!;
        var spawns = NavPoints.Of(doc, (walk.Ground.Bounds.X, walk.Ground.Bounds.Z, walk.Ground.Bounds.MaxX,
            walk.Ground.Bounds.MaxZ)).Where(point => point.Kind == "spawn").ToList();
        var ground = GoalSight.UnderSky(walk.Ground, eyes.Aloft);
        var aim = Query<string?>("aim", isRequired: false) is { } asked ? WalkReads.Aim(asked) : GoalSight.Judged;
        var reads = eyes.Goals.Concat(eyes.Rooms)
            .Select(goal => GoalSight.Read(goal, ground, eyes.StopsSight, spawns, aim)).ToList();
        IReadOnlyList<RoomFace>? FacesOf(GoalRead goalRead) => goalRead.Goal.Kind == "wool room"
            ? WoolRooms.Faces(goalRead.Goal.Box.MinX, goalRead.Goal.Box.MinZ, goalRead.Goal.Box.MaxX,
                goalRead.Goal.Box.MaxZ, eyes.IsVoid)
            : null;

        if (TextAnswer.Wanted(HttpContext))
        {
            var lines = new List<string>();
            if (reads.Count == 0) lines.Add("the board has no monument, core or wool room");
            foreach (var goalRead in reads)
            {
                lines.AddRange(GoalSight.Describe(goalRead, ground, eyes.CauseAt));
                lines.AddRange(Crowding.Describe(Crowding.OfGoal(goalRead, eyes.Stands),
                    Crowding.RiseOf(goalRead, ground), Crowding.OfWays(goalRead, eyes.Stands, ground), eyes.CauseAt));
                if (FacesOf(goalRead) is { } faces)
                    lines.Add($"  faces on the void within {WoolRooms.Reach} blocks: "
                              + string.Join(", ", faces.Select(face => $"{face.Side} {Math.Round(face.Share * 100)}%")));
            }
            await TextAnswer.WriteAsync(HttpContext, string.Join('\n', lines) + "\n", ct);
            return;
        }

        var steps = Query<string?>("steps", isRequired: false) is "1" or "true";
        await Send.OkAsync([.. reads.Select(goalRead => Dto(goalRead, ground, eyes, FacesOf(goalRead), steps))], ct);
    }

    private static GoalReadDto Dto(GoalRead read, WalkGround ground, GoalEyes eyes,
        IReadOnlyList<RoomFace>? faces, bool steps)
    {
        var causeAt = eyes.CauseAt;
        var box = read.Goal.Box;
        var crowd = Crowding.OfGoal(read, eyes.Stands);
        var ways = Crowding.OfWays(read, eyes.Stands, ground);
        var rise = Crowding.RiseOf(read, ground);
        WayCrowding? CrowdingOf(GoalJourney journey) =>
            ways.FirstOrDefault(way => way.Team == journey.Team);
        var roof = read.Roof(ground);
        return new GoalReadDto(read.Goal.Kind, read.Goal.Name, read.Goal.Owner,
            [box.MinX, box.MinY, box.MinZ, box.MaxX, box.MaxY, box.MaxZ],
            read.Seat is { } seat ? [seat.X, seat.Y, seat.Z] : null, read.SkyWalk,
            roof is { } at ? [at.X, at.Y, at.Z] : null,
            roof is { } over ? causeAt(over.X, over.Y, over.Z) : null,
            read.Around, Math.Round(read.SeenFrom, 3), GoalSight.MostlyBy(causeAt, read.Hiders)?.Step,
            [.. read.Journeys.Select(journey => new GoalJourneyDto(journey.Team, journey.Attacks,
                [journey.From.X, journey.From.Y, journey.From.Z], journey.Length,
                journey.SeenAhead is { } ahead ? Math.Round(ahead, 3) : null,
                journey.SeenAround is { } around ? Math.Round(around, 3) : null,
                Math.Round(journey.Roofed, 3), journey.SkySwitches,
                GoalSight.MostlyBy(causeAt, journey.Hiders)?.Step,
                CrowdingOf(journey) is { } way ? Math.Round(way.Mean, 3) : null,
                CrowdingOf(journey) is { } worst ? [worst.Most.X, worst.Most.Y, worst.Most.Z] : null,
                journey.Climb?.Degrees ?? 0,
                journey.Climb is { Degrees: > 0 } up ? [up.From.X, up.From.Y, up.From.Z] : null,
                journey.Climb is { Degrees: > 0 } top ? [top.To.X, top.To.Y, top.To.Z] : null,
                CrowdingOf(journey)?.Narrow.Width,
                CrowdingOf(journey) is { } narrow ? [narrow.Narrow.From.X, narrow.Narrow.From.Y, narrow.Narrow.From.Z] : null,
                CrowdingOf(journey) is { } narrowTo ? [narrowTo.Narrow.To.X, narrowTo.Narrow.To.Y, narrowTo.Narrow.To.Z] : null,
                steps ? StepsOf(journey.Steps, CrowdingOf(journey)) : null))],
            [.. read.Ways.Select(way => new GoalWayDto(way.Width, [way.Middle.X, way.Middle.Y, way.Middle.Z], way.Bridged))],
            faces?.Select(face => new RoomFaceDto(face.Side, face.Share, face.OnVoid)).ToList(),
            steps ? StepsOf(read.SkyWay ?? [], null) : null,
            crowd is null ? null : Math.Round(crowd.Share, 3),
            crowd is null ? null : GoalSight.MostlyBy(causeAt, crowd.Blocks)?.Step,
            rise?.Rise, rise is null ? null : Math.Round(rise.Falls, 3), rise is null ? null : Math.Round(rise.Void, 3), rise?.Platform);
    }

    private static List<GoalStepDto> StepsOf(IReadOnlyList<JourneyStep> steps, WayCrowding? way) =>
        [.. steps.Select((step, i) => new GoalStepDto([step.Place.X, step.Place.Y, step.Place.Z],
            Math.Round(step.Along, 4), Math.Round(step.Facing, 1), step.SeenAhead, step.SeenAround, step.Roofed,
            way is null ? null : Math.Round(way.Steps[i], 3), way?.Widths[i]))];
}

/// <summary>GET /api/map/{slug}/render/walk — the same walk, drawn. Every passable cell shaded by what
/// reaching it costs from `from`, with the route to `to` over the top. `field` picks which of the walk's
/// answers is shaded, because a picture ramps one number at a time.</summary>
[Queued]
[Operation(Area.World, "Draw what reaching each cell costs from a start")]
internal sealed class WalkRenderEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/render/walk");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/walk"));
        Description(b => b.Png().Refuses(404, 422).Reads(
            new QueryWord("from", "Where the field is measured from, as `x,z`, or `x,z,y` to pick which "
                               + "storey of a stacked column is meant."),
            new QueryWord("to", "Where the drawn route ends, as `x,z` or `x,z,y`. Absent draws the field "
                               + "alone."),
            new QueryWord("field", "Which answer to shade by. Absent shades the blocks a player must place.",
                WalkRender.Fields),
            new QueryWord("aim", "Which route to draw, and which cost the field prices. `comfort` has no "
                               + "field of its own — the field shades the travel cost and the comfort route "
                               + "is drawn on it, which is the pairing that shows what the standoff bought.",
                ["travel", "reach", "comfort"]),
            new QueryWord("scale", "Pixels a block takes, 1 to 8.", Min: 1, Max: 8),
            new QueryWord("team", "Whose walk this is. Ground an `enter` rule bars that team from is taken "
                               + "out of it, so a route through an enemy protection is not offered. Absent "
                               + "walks the ground every team shares.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.LoadAsync(map, reader, artifacts, ct) is not { } read)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to walk",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var shared = WalkReads.Ground(read);
        var team = WalkReads.Team(Query<string?>("team", isRequired: false), read);
        var ground = WorldWalk.For(shared, read.Doc, team);
        var aim = WalkReads.Aim(Query<string?>("aim", isRequired: false));
        var from = WalkReads.Seat(Query<string?>("from", isRequired: false), shared);
        if (from is null)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nowhere to walk from",
                [new Vocabulary.Finding(RequestRules.NothingToRead,
                    "the request states no `from` within 24 blocks of ground")], ct);
            return;
        }

        var to = WalkReads.Seat(Query<string?>("to", isRequired: false), shared);
        var field = Walk.Field(from.Value, ground, WalkReads.Fieldable(aim));
        var route = to is { } target ? Walk.Between(from.Value, target, ground, aim) : null;
        var what = Query<string?>("field", isRequired: false) is { } asked
                   && WalkRender.Fields.Contains(asked) ? asked : "blocks";
        var scale = Query<int?>("scale", isRequired: false) is { } size ? Math.Clamp(size, 1, 8) : 2;

        var picture = WalkRender.Png(ground, field, what, from, to, route, scale);
        HttpContext.Response.ContentType = "image/png";
        await HttpContext.Response.Body.WriteAsync(picture.Pixels, ct);
    }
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
        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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

        // The world's own chunk-aligned extent on each axis — a cut along z is taken at an x, so the span
        // along x is what `SectionRender.Span` answers for a cut Along z, and the same the other way round.
        var xSpan = SectionRender.Span(read.Built.World, SectionAxis.AlongZ);
        var zSpan = SectionRender.Span(read.Built.World, SectionAxis.AlongX);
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
        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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

/// <summary>GET /api/map/{slug}/themes/census — the board's ground cells counted by the theme that paints
/// them: how many cells each theme owns, what it is made of, and which theme borders which. The number for a
/// board that mashes its themes, which `render/surface`'s tone-family legend has no count for.</summary>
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
        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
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

/// <summary>GET /api/map/{slug}/record — the build record as text: every step of the finished build in order,
/// with how many columns it wrote, the lowest and the highest course it set, and the x and z it reached
/// (<see cref="WorldProvenance.Steps"/>). Read off the same build every other read draws, so a step named here
/// is a <c>stage</c> the renders and <c>GET …/stages</c> take.</summary>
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
        var read = await WorldReads.LoadAsync(map, reader, artifacts, ct);
        if (read is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await HttpContext.Response.WriteAsync(BuildRecordText.Of(map.Slug, read.Built.Provenance), ct);
    }
}
