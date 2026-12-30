using PgmStudio.World;
using PgmStudio.Import;
using System.Text;
using System.Text.Json;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

using Dict = Dictionary<string, object?>;

/// <summary>GET /api/map/{slug}/intent — the map's declarative authoring intent
/// (docs/pgm/new-map-authoring.md), empty if none yet.</summary>
[Operation(Area.Configure, "Read the map's intent")]
public sealed class IntentGetEndpoint(MapRepository repo, MapArtifactStore artifacts) : EndpointWithoutRequest<MapIntent>
{
    public override void Configure() { Get("/map/{slug}/intent"); Description(b => b.Refuses(404)); }
    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await artifacts.RevisionAsync(map.Id, ArtifactKind.MapIntentJson, ct) is { } revision)
            Revisions.Answer(HttpContext, revision);
        await Send.OkAsync(await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct), ct);
    }
}

/// <summary>GET /api/map/{slug}/intent/pieces — every play piece of the map's intent where the sketch draws it,
/// at the rectangle the piece route reads it as standing on.</summary>
[Operation(Area.Sketch, "List every play piece where the sketch draws it")]
public sealed class IntentPiecesEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<List<PlayPieceDto>>
{
    public override void Configure() { Get("/map/{slug}/intent/pieces"); Description(b => b.Refuses(404)); }
    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = GoalRecipes.Resolved(await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct),
            await artifacts.LoadAsync(map.Id, ArtifactKind.SketchLayoutJson, ct) is { } layout ? Encoding.UTF8.GetString(layout) : null);
        await Send.OkAsync([.. PlayPieces.Of(intent).Select(piece => new PlayPieceDto(
            piece.Id, piece.Kind, piece.Color, piece.Rect.MinX, piece.Rect.MinZ, piece.Rect.MaxX, piece.Rect.MaxZ,
            piece.Carried, piece.Line, piece.Shape))], ct);
    }
}

/// <summary>PUT /api/map/{slug}/intent/symmetry: the symmetry the sketch is drawn through and every piece copied by.</summary>
[Operation(Area.Sketch, "Set the map's symmetry")]
public sealed class IntentSymmetryEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : Endpoint<SymmetryRequest>
{
    public override void Configure()
    {
        Put("/map/{slug}/intent/symmetry");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(SymmetryRequest req, CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        Fold symmetry;
        try { symmetry = new Fold(FoldModes.Asked(req.Mode), req.CenterX, req.CenterZ); }
        catch (ArgumentException fault)
        { await Refusals.UnreadableAsync(HttpContext, "unknown symmetry", fault, ct); return; }
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(intent with { Symmetry = symmetry }, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>POST /api/map/{slug}/intent/pieces — add one play piece and every image the map's symmetry draws of
/// it, answering the id of its authored image. <see cref="PlayPieceAdd"/> holds what each kind is given.</summary>
[Operation(Area.Sketch, "Add a play piece and every symmetric image of it")]
public sealed class IntentPieceAddEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : Endpoint<PieceAddRequest>
{
    public override void Configure()
    {
        Post("/map/{slug}/intent/pieces");
        Description(b => b.Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(PieceAddRequest req, CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var rect = new[] { req.MinX, req.MinZ, req.MaxX, req.MaxZ };
        var wall = req.Kind == PieceKinds.Wall;
        var corners = req.Points is { } points && points.All(point => point is { Length: 2 }) ? points : null;
        if (wall ? corners is not { Length: >= 2 } || rect.Any(bound => bound is not null) : rect.Any(bound => bound is null) || req.Points is not null)
        {
            await Refusals.StopAsync(HttpContext, 400, "the piece cannot be added", Findings.Of(new Finding(
                RequestRules.Unreadable, wall
                    ? "a wall states two or more `points`, each [x, z], and no rectangle"
                    : "the request states all four bounds of a placed rectangle, and no `points`",
                Field: wall ? "points" : "minX")), ct);
            return;
        }
        var (added, id, refused) = wall
            ? PlayPieceAdd.Wall(intent, corners!)
            : PlayPieceAdd.Apply(intent, req.Kind, new Rectangle(req.MinX!.Value, req.MinZ!.Value, req.MaxX!.Value, req.MaxZ!.Value),
                                 req.Team);
        if (added is null)
        {
            await Refusals.StopAsync(HttpContext, 400, "the piece cannot be added", refused, ct);
            return;
        }
        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(added, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        if (applied.Refusal is not null) { await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct); return; }
        await Send.OkAsync(new PartWrittenDto(id), ct);
    }
}

/// <summary>PATCH /api/map/{slug}/intent/pieces/{id}/settings — set one of a play piece's settings.
/// <see cref="PlayPieceSettings"/> holds which a kind has and which every image shares.</summary>
[Operation(Area.Sketch, "Set one setting of a play piece")]
public sealed class IntentPieceSettingEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : Endpoint<PieceSettingRequest>
{
    public override void Configure()
    {
        Patch("/map/{slug}/intent/pieces/{id}/settings");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(PieceSettingRequest req, CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var (set, refused) = PlayPieceSettings.Apply(intent, Route<string>("id")!, req.Key, new PieceValue(req.Text, req.Number, req.Flag, Stated(req.Height)), req.Alone);
        if (set is null)
        {
            var missing = refused.Any(finding => finding.Rule == RequestRules.NoSuchSubject);
            await Refusals.StopAsync(HttpContext, missing ? 404 : 400,
                                     missing ? "no such piece" : "the setting cannot be made", refused, ct);
            return;
        }
        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(set, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }

    private static Height? Stated(GoalHeightDto? height) => height switch
    {
        null => null,
        { Over: { } over, At: null } => new Height.Area(over),
        { Over: null, At: { } course } => new Height.Absolute(course),
        _ => new Height.Local(0),
    };
}

/// <summary>PUT /api/map/{slug}/intent/pieces/{id}/house — set a room's house whole, on every image of its unit
/// unless <c>alone</c>. <see cref="PlayPieceHouse"/> holds what it refuses of the house, and
/// <see cref="RoomCheck.Interior"/> what it refuses of the chests and seats inside the room.</summary>
[Operation(Area.Sketch, "Set a room's house")]
public sealed class IntentPieceHouseEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : Endpoint<PieceHouseRequest>
{
    public override void Configure()
    {
        Put("/map/{slug}/intent/pieces/{id}/house");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(PieceHouseRequest req, CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        RoomHouse? house;
        try { house = req.House.Deserialize<RoomHouse>(MapArtifactStore.Json); }
        catch (JsonException) { house = null; }
        if (house is null)
        {
            await Refusals.UnreadableAsync(HttpContext, "not a house", "the request's `house` is not a house", ct, "house");
            return;
        }
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var id = Route<string>("id")!;
        var (set, refused) = PlayPieceHouse.Apply(intent, id, house, req.Alone);
        if (set is null)
        {
            var missing = refused.Any(finding => finding.Rule == RequestRules.NoSuchSubject);
            await Refusals.StopAsync(HttpContext, missing ? 404 : 400,
                                     missing ? "no such piece" : "the house cannot be built", refused, ct);
            return;
        }
        if (await IntentPieceInteriorEndpoint.BuiltAsync(artifacts, map.Id, set, id, ct) is { } inside)
        {
            if (inside.Refused.Refuses)
            {
                await Refusals.StopAsync(HttpContext, 400, "the house cannot be built", inside.Refused, ct);
                return;
            }
            Complaints.Add(HttpContext, inside.Refused);
        }
        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(set, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>PUT /api/map/{slug}/intent/pieces/{id}/doors — set a room's doors whole, on every image of its unit
/// unless <c>alone</c>. <see cref="PlayPieceDoors"/> holds what it refuses.</summary>
[Operation(Area.Sketch, "Set a room's doors")]
public sealed class IntentPieceDoorsEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : Endpoint<PieceDoorsRequest>
{
    public override void Configure()
    {
        Put("/map/{slug}/intent/pieces/{id}/doors");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(PieceDoorsRequest req, CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var (set, refused) = PlayPieceDoors.Apply(intent, Route<string>("id")!,
            [.. (req.Doors ?? []).Select(door => new StatedDoor(door.Edge, door.X, door.Z))], req.Alone);
        if (set is null)
        {
            var missing = refused.Any(finding => finding.Rule == RequestRules.NoSuchSubject);
            await Refusals.StopAsync(HttpContext, missing ? 404 : 400,
                                     missing ? "no such piece" : "the doors cannot be cut", refused, ct);
            return;
        }
        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(set, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>PUT /api/map/{slug}/intent/pieces/{id}/line — run a wall through its corners, on every image of its unit
/// unless <c>alone</c>. <see cref="PlayPieceLine"/> holds what it refuses.</summary>
[Operation(Area.Sketch, "Run a wall through its corners")]
public sealed class IntentPieceLineEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : Endpoint<PieceLineRequest>
{
    public override void Configure()
    {
        Put("/map/{slug}/intent/pieces/{id}/line");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(PieceLineRequest req, CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var (set, refused) = PlayPieceLine.Apply(intent, Route<string>("id")!, req.Points ?? [], req.Alone);
        if (set is null)
        {
            var missing = refused.Any(finding => finding.Rule == RequestRules.NoSuchSubject);
            await Refusals.StopAsync(HttpContext, missing ? 404 : 400,
                                     missing ? "no such piece" : "the wall cannot run there", refused, ct);
            return;
        }
        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(set, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>GET /api/map/{slug}/intent/pieces/{id}/doors — the doors a room is built with, and whether it states
/// them: a room stating none answers the one its build gives it.</summary>
[Operation(Area.Sketch, "Read the doors a room is built with")]
public sealed class IntentPieceDoorsReadEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<RoomDoorsDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/intent/pieces/{id}/doors");
        Description(b => b.Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var layout = await artifacts.LoadLayoutAsync(map.Id, ct);
        var (doors, stated, refused) = WoolDoors.Built(intent, Route<string>("id")!,
            layout is { Length: > 0 } ? System.Text.Encoding.UTF8.GetString(layout) : null);
        if (doors is null)
        {
            await Refusals.StopAsync(HttpContext, 404, "no such piece", refused, ct);
            return;
        }
        await Send.OkAsync(new RoomDoorsDto([.. doors.Select(door => new PieceDoor(door.Edge, door.X, door.Z))], stated), ct);
    }
}

/// <summary>GET /api/map/{slug}/intent/pieces/{id}/interior — the chests and monument seats a room is built with,
/// each an offset from its first wing's lowest corner, and whether its house states them: a room stating none
/// answers the ones it derives.</summary>
[Operation(Area.Sketch, "Read the chests and monument seats a room is built with")]
public sealed class IntentPieceInteriorEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<RoomInteriorDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/intent/pieces/{id}/interior");
        Description(b => b.Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var id = Route<string>("id")!;
        if (await BuiltAsync(artifacts, map.Id, intent, id, ct) is not { } built)
        {
            await Refusals.StopAsync(HttpContext, 404, "no such piece", Findings.Of(new Finding(RequestRules.NoSuchSubject,
                $"the map has no spawn or wool room with the id '{id}'", Field: "id", Subjects: [id])), ct);
            return;
        }
        var frame = built.Frame;
        var corner = new PgmStudio.Geom.Frame(new Column(frame.MinX, frame.MinZ));
        int[] Offset(int x, int z) => corner.ToLocal(new Column(x, z)) is var cell ? [cell.X, cell.Z] : [];
        int[] Bounds(ColumnRect rect) => corner.ToLocal(rect) is var local ? [local.MinX, local.MinZ, local.MaxX, local.MaxZ] : [];
        var spawn = intent.Spawns.Any(entry => entry.Id == id);
        await Send.OkAsync(new RoomInteriorDto(
            [frame.MinX, frame.MinZ],
            Bounds(frame.Interior),
            Bounds(frame.Pad.Footprint),
            spawn ? [] : [.. built.Interior.Chests.Select(chest => Offset(chest.X, chest.Z))],
            spawn ? [.. built.Interior.Monuments.Select(seat => Offset(seat.X, seat.Z))] : [],
            built.Seated, built.Stated), ct);
    }

    /// <summary>The interior the room <paramref name="id"/> of <paramref name="intent"/> is built with over the map's
    /// stored layout — its doors settled and its shells bound the way the export builds them — or null where the
    /// intent has no such room.</summary>
    public static async Task<BuiltInterior?> BuiltAsync(
        MapArtifactStore artifacts, long mapId, MapIntent intent, string id, CancellationToken ct)
    {
        var layout = await artifacts.LoadLayoutAsync(mapId, ct);
        var layoutJson = layout is { Length: > 0 } ? Encoding.UTF8.GetString(layout) : null;
        return layoutJson is null
            ? RoomCheck.Interior(intent, id, RoomShells.BuiltIn)
            : RoomCheck.Interior(intent, id, RoomStyleScope.StylesOf(layoutJson), WoolDoors.Over(layoutJson, intent));
    }
}

/// <summary>DELETE /api/map/{slug}/intent/pieces/{id} — take one play piece out of the intent, and every image of
/// it unless <c>?alone=true</c>.</summary>
[Operation(Area.Sketch, "Take a play piece and its images out of the intent")]
public sealed class IntentPieceDeleteEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("/map/{slug}/intent/pieces/{id}");
        Description(b => b.Reads(new QueryWord("alone",
                "Take out the named image only, keeping the other images the symmetry draws of it.",
                Value: QueryValue.Flag))
            .Produces<AppliedDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var intent = await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct);
        var alone = Query<bool>("alone", isRequired: false);
        var (kept, refused) = PlayPieceAdd.Delete(intent, Route<string>("id")!, alone);
        if (kept is null)
        {
            var missing = refused.Any(finding => finding.Rule == RequestRules.NoSuchSubject);
            await Refusals.StopAsync(HttpContext, missing ? 404 : 400,
                                     missing ? "no such piece" : "the piece cannot be deleted", refused, ct);
            return;
        }
        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(kept, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>PUT /api/map/{slug}/intent — store the intent the author edited and regenerate the map from
/// it. Replaces the stored intent wholesale, which is what makes a deletion in Configure stick.</summary>
[Operation(Area.Configure, "Store an edited intent and rebuild the map from it")]
public sealed class IntentPutEndpoint(MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features, PlayerLookup players) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Put("/map/{slug}/intent");
        Description(b => b.Accepts<MapIntent>("application/json").Produces<AppliedDto>(200, "application/json").Refuses(404, 409, 422));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var body = await RawBody.ReadAsync(HttpContext, ct);

        var applied = await IntentWrite.StoreAndProjectAsync(repo, reader, writer, artifacts, features, players, slug,
            map.Id, body, Revisions.Expected(HttpContext), ct);
        if (applied.Status() == 200 && StatedIntent.Read(body) is { } stated)
            Complaints.Add(HttpContext, new Findings(WoolTeams.Monuments(stated)));
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}

/// <summary>
/// PATCH /api/map/{slug}/intent/pieces/{id} — move one play piece, and every orbit image of it, where the
/// sketch just dragged it, or turn a room or an area in place. <see cref="PlayPieceMove"/> holds what that means and what refuses it; this route
/// reads the stored intent, hands it over, and stores and projects the answer the way an ordinary intent PUT
/// does, so the map.xml the move implies is rewritten in the same call.
/// </summary>
[Operation(Area.Sketch, "Move or turn a play piece and its images")]
public sealed class IntentPieceMoveEndpoint(
    MapRepository repo, MapReader reader, MapWriter writer, MapArtifactStore artifacts, FeatureData features,
    PlayerLookup players)
    : Endpoint<PieceMoveRequest>
{
    public override void Configure()
    {
        Patch("/map/{slug}/intent/pieces/{id}");
        Description(b => b.Produces<AppliedDto>(200, "application/json").Refuses(400, 404, 409, 422));
    }

    public override async Task HandleAsync(PieceMoveRequest req, CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var intent = GoalRecipes.Resolved(await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct),
            await artifacts.LoadAsync(map.Id, ArtifactKind.SketchLayoutJson, ct) is { } drawn ? Encoding.UTF8.GetString(drawn) : null);
        var id = Route<string>("id")!;
        var bounds = new[] { req.MinX, req.MinZ, req.MaxX, req.MaxZ };
        var placed = bounds.All(bound => bound is not null);
        if (placed == (req.Turn is not null) || (!placed && bounds.Any(bound => bound is not null)))
        {
            await Refusals.StopAsync(HttpContext, 400, "the move cannot be made", Findings.Of(new Finding(
                RequestRules.Unreadable, "the request states neither all four bounds of a placed rectangle nor a "
                + "`turn`, or states both", Field: "turn")), ct);
            return;
        }
        var (moved, refused) = placed
            ? PlayPieceMove.Apply(intent, id, req.Part, new Rectangle(req.MinX!.Value, req.MinZ!.Value, req.MaxX!.Value,
                                                                 req.MaxZ!.Value), req.Alone, req.Wing)
            : PlayPieceMove.Turn(intent, id, req.Part, req.Turn!.Value, req.Alone);

        // 404 where the id names nothing, 400 where the move itself cannot be made: one names a
        // subject the studio does not hold and the other a request it cannot act on, and only the second is
        // something the caller can fix by asking differently.
        if (moved is null)
        {
            var missing = refused.Any(finding => finding.Rule == RequestRules.NoSuchSubject);
            await Refusals.StopAsync(HttpContext, missing ? 404 : 400,
                                     missing ? "no such piece" : "the move cannot be made", refused, ct);
            return;
        }

        var applied = await IntentWrite.StoreAndProjectAsync(
            repo, reader, writer, artifacts, features, players, slug, map.Id,
            JsonSerializer.Serialize(moved, MapArtifactStore.Json), Revisions.Expected(HttpContext), ct);
        await Send.ResponseAsync(applied.Body(HttpContext), applied.Status(), ct);
    }
}
