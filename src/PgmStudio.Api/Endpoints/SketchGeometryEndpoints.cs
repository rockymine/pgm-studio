using System.Text.Json;
using System.Text.Json.Nodes;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Endpoints;

// ── the drawing, one layer, one group and one shape at a time ───────────────────────
//
// The last part of the sketch to get an address, and the largest: a board's geometry is where the shapes are,
// which stack they are on and which ground they share. Every route answers the drawing's own types, which is
// what puts a shape's 28 fields, a layer's stacking words and a group's orbit flag in the published schema.
//
// Ids are the address. A shape id is unique across the whole document — a group lists shape ids and a
// placement names one — so a shape answers to its id wherever it is drawn, and a group answers under the layer
// that carries it.

/// <summary>One group of one layer, with the layer it is on — the registry a caller reads before naming a group
/// to draw into.</summary>
/// <param name="Layer">The layer that carries the group. A group belongs to one layer, because the fan is read
/// over the shapes of one slab.</param>
/// <param name="Id">What a shape names to join the group.</param>
/// <param name="Name">What the group is called on screen, or null where it states none.</param>
/// <param name="Mirrors">Whether the group's shapes are fanned onto the symmetry orbit. A group that does not
/// mirror is built once, where it was drawn.</param>
/// <param name="ShapeIds">The shapes that share this ground, in the order they were listed.</param>
public sealed record SketchGroupAt(
    string Layer, string Id, string? Name, bool Mirrors, IReadOnlyList<string> ShapeIds);

/// <summary>GET /api/map/{slug}/sketch/layers — the stack in draw order, each layer with the shapes and
/// groups drawn on it. A layer that named itself keeps its id; one that did not is answered under its
/// position, which is the id every other route addresses it by.</summary>
[Operation(Area.Sketch, "List the layers in draw order")]
public sealed class SketchLayerListEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<IReadOnlyList<SketchLayer>>
{
    public override void Configure()
    {
        Get("/map/{slug}/sketch/layers");
        Description(b => b.Produces<IReadOnlyList<SketchLayer>>(200, "application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var layout = await SketchGeometryWrite.ReadAsync(artifacts, map.Id, ct);
        if (await artifacts.RevisionAsync(map.Id, ArtifactKind.SketchLayoutJson, ct) is { } revision)
            Revisions.Answer(HttpContext, revision);
        await Send.OkAsync(SketchLayout.Stack(layout), ct);
    }
}

/// <summary>GET /api/map/{slug}/sketch/layers/{layerId} — one layer of the stack, with its shapes and
/// groups. 404 where the id names none.</summary>
[Operation(Area.Sketch, "Read one layer")]
public sealed class SketchLayerOfIdEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<SketchLayer>
{
    public override void Configure()
    {
        Get("/map/{slug}/sketch/layers/{layerId}");
        Description(b => b.Produces<SketchLayer>(200, "application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var layout = await SketchGeometryWrite.ReadAsync(artifacts, map.Id, ct);
        var id = Route<string>("layerId")!;
        if (SketchLayout.Stack(layout).FirstOrDefault(layer => layer.Id == id) is not { } found)
        {
            await Refusals.NotFoundAsync(HttpContext, "layer", ct, id);
            return;
        }
        await Send.OkAsync(found, ct);
    }
}

/// <summary>PUT /api/map/{slug}/sketch/layers/{layerId} — state one layer of the stack: the height its ground
/// starts at, whether it is terrain or a thing, and how its floors meet the ground. Creates the layer at
/// the end of the stack where the id names none.
///
/// <para>Stating <c>layout</c> replaces the layer's shapes and groups outright; leaving it out keeps them,
/// because a shape has a route of its own and renaming a layer is not asking to rub its drawing out.</para>
///
/// <para>The layer's own faults ride back as complaints on the 200 rather than refusing: two layers driven
/// into each other (<c>SK10</c>), a thing seated on nothing (<c>SK16</c>) and a stack out of order
/// (<c>SK20</c>) are all things a board can be saved carrying and finished without.</para></summary>
[Operation(Area.Sketch, "State one layer")]
public sealed class SketchLayerWriteEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PartWrittenDto>
{
    public override void Configure()
    {
        Put("/map/{slug}/sketch/layers/{layerId}");
        Description(b => b.Accepts<SketchLayer>("application/json")
                          .Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("layerId")!;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, stated) => SketchGeometryEdit.PutLayer(layoutJson, id, stated), needsBody: true);
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "layer", ct, id); return; }
        await Send.OkAsync(new PartWrittenDto(outcome.Id), ct);
    }
}

/// <summary>DELETE /api/map/{slug}/sketch/layers/{layerId} — take one layer and everything drawn on it
/// off the board.</summary>
[Operation(Area.Sketch, "Delete a layer and everything drawn on it")]
public sealed class SketchLayerDeleteEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PartWrittenDto>
{
    public override void Configure()
    {
        Delete("/map/{slug}/sketch/layers/{layerId}");
        Description(b => b.Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("layerId")!;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, _) => SketchGeometryEdit.RemoveLayer(layoutJson, id), needsBody: false);
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "layer", ct, id); return; }
        await Send.OkAsync(new PartWrittenDto(outcome.Id), ct);
    }
}

/// <summary>GET /api/map/{slug}/sketch/groups — every group the board carries, across all its layers. The
/// list a caller reads before naming a group to draw into.</summary>
[Operation(Area.Sketch, "List every group on the board")]
public sealed class SketchGroupListEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<IReadOnlyList<SketchGroupAt>>
{
    public override void Configure()
    {
        Get("/map/{slug}/sketch/groups");
        Description(b => b.Produces<IReadOnlyList<SketchGroupAt>>(200, "application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var layout = await SketchGeometryWrite.ReadAsync(artifacts, map.Id, ct);
        var groups = SketchLayout.Stack(layout)
            .SelectMany(layer => layer.Groups.Select(group => new SketchGroupAt(
                layer.Id ?? "", group.Id ?? "", group.Name, group.Mirrors, group.ShapeIds)))
            .ToList();
        if (await artifacts.RevisionAsync(map.Id, ArtifactKind.SketchLayoutJson, ct) is { } revision)
            Revisions.Answer(HttpContext, revision);
        await Send.OkAsync(groups, ct);
    }
}

/// <summary>PUT /api/map/{slug}/sketch/layers/{layerId}/groups/{groupId} — state one group whole: what it is
/// called, whether it is fanned onto the symmetry orbit, and which shapes share its ground. Creates it where
/// the layer carries none under that id.
///
/// <para>The orbit fan is read off each mirroring group's list. A shape listed in no group is built once,
/// where it was drawn.</para></summary>
[Operation(Area.Sketch, "State one group")]
public sealed class SketchGroupWriteEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PartWrittenDto>
{
    public override void Configure()
    {
        Put("/map/{slug}/sketch/layers/{layerId}/groups/{groupId}");
        Description(b => b.Accepts<SketchGroup>("application/json")
                          .Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var layerId = Route<string>("layerId")!;
        var groupId = Route<string>("groupId")!;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, stated) => SketchGeometryEdit.PutGroup(layoutJson, layerId, groupId, stated),
            needsBody: true);
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "layer", ct, layerId); return; }
        await Send.OkAsync(new PartWrittenDto(outcome.Id), ct);
    }
}

/// <summary>DELETE /api/map/{slug}/sketch/layers/{layerId}/groups/{groupId} — ungroup. The shapes stay on the
/// layer and are drawn where they were drawn; what goes with the group is the orbit fan.</summary>
[Operation(Area.Sketch, "Ungroup the shapes of a group")]
public sealed class SketchGroupDeleteEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PartWrittenDto>
{
    public override void Configure()
    {
        Delete("/map/{slug}/sketch/layers/{layerId}/groups/{groupId}");
        Description(b => b.Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var layerId = Route<string>("layerId")!;
        var groupId = Route<string>("groupId")!;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, _) => SketchGeometryEdit.RemoveGroup(layoutJson, layerId, groupId), needsBody: false);
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "group", ct, groupId); return; }
        await Send.OkAsync(new PartWrittenDto(outcome.Id), ct);
    }
}

/// <summary>GET /api/map/{slug}/sketch/layers/{layerId}/shapes — the shapes drawn on one layer, in draw
/// order.</summary>
[Operation(Area.Sketch, "List the shapes on a layer")]
public sealed class SketchShapeListEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<IReadOnlyList<SketchShape>>
{
    public override void Configure()
    {
        Get("/map/{slug}/sketch/layers/{layerId}/shapes");
        Description(b => b.Produces<IReadOnlyList<SketchShape>>(200, "application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var layout = await SketchGeometryWrite.ReadAsync(artifacts, map.Id, ct);
        var id = Route<string>("layerId")!;
        if (SketchLayout.Stack(layout).FirstOrDefault(layer => layer.Id == id) is not { } found)
        {
            await Refusals.NotFoundAsync(HttpContext, "layer", ct, id);
            return;
        }
        await Send.OkAsync(found.Shapes, ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/layers/{layerId}/shapes — draw one shape on a layer, answering the id
/// it was given.
///
/// <para><c>?group=</c> names the ground it joins, and a name the layer does not carry yet opens a group. A
/// layer that already groups its shapes takes no shape that names none: the orbit fan is
/// read off a group's list, so an ungrouped shape on a grouped layer is built once, where it was drawn — which is <c>SK17</c>, and a refusal here is cheaper than a complaint after the save.</para>
///
/// <para>A body stating a free id keeps it; one stating none, or one already drawn, is minted
/// <c>{type}-{n}</c>. The shape goes on the end of the layer, which is the order the rasterizer draws
/// in.</para></summary>
[Operation(Area.Sketch, "Draw a shape on a layer")]
public sealed class SketchShapeCreateEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PartWrittenDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/layers/{layerId}/shapes");
        Description(b => b.Accepts<SketchShape>("application/json")
                          .Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409)
                          .Reads(new QueryWord("group", "The group the shape joins, which is opened where the layer "
                              + "has none by that id. A layer that groups its shapes refuses a shape naming none.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var layerId = Route<string>("layerId")!;
        var group = Query<string>("group", isRequired: false);
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, stated) => SketchGeometryEdit.AddShape(layoutJson, layerId, stated, group),
            needsBody: true);
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "layer", ct, layerId); return; }
        await Send.OkAsync(new PartWrittenDto(outcome.Id), ct);
    }
}

/// <summary>GET /api/map/{slug}/sketch/shapes/{shapeId} — one shape, wherever on the stack it is drawn, and on
/// <c>?format=text</c> its outline's edges as a point edit names them (<see cref="ShapeEdges"/>). 404 where the id
/// names none.</summary>
[Operation(Area.Sketch, "Read one shape")]
public sealed class SketchShapeOfIdEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<SketchShape>
{
    public override void Configure()
    {
        Get("/map/{slug}/sketch/shapes/{shapeId}");
        Description(b => b.Produces<SketchShape>(200, "application/json").Refuses(404).AlsoText());
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var layout = await SketchGeometryWrite.ReadAsync(artifacts, map.Id, ct);
        var id = Route<string>("shapeId")!;
        var shape = SketchLayout.Stack(layout).SelectMany(layer => layer.Shapes)
                                              .FirstOrDefault(drawn => drawn.Id == id);
        if (shape is null) { await Refusals.NotFoundAsync(HttpContext, "shape", ct, id); return; }
        if (TextAnswer.Wanted(HttpContext)) { await TextAnswer.WriteAsync(HttpContext, ShapeEdges.Text(layout, id)!, ct); return; }
        await Send.OkAsync(shape, ct);
    }
}

/// <summary>PATCH /api/map/{slug}/sketch/shapes/{shapeId} — change one shape without restating the board.
///
/// <para>A stated field replaces what the shape carried and a stated <c>null</c> takes the field off, so the
/// one call both writes a height and clears a relief scope. <c>id</c> is the address and is kept whatever the
/// body says.</para>
///
/// <para><c>role</c> and <c>height_authored</c> are refused: the first says a shape is a play room drawn in
/// from the intent, which no patch can make or unmake, and the second is the mark that a floor was corrected
/// by hand. A caller has no way to state a coherent value for either.</para></summary>
[Operation(Area.Sketch, "Change one shape")]
public sealed class SketchShapeUpdateEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PartWrittenDto>
{
    public override void Configure()
    {
        Patch("/map/{slug}/sketch/shapes/{shapeId}");
        Description(b => b.Accepts<SketchShape>("application/json")
                          .Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("shapeId")!;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, stated) => SketchGeometryEdit.PatchShape(layoutJson, id, stated), needsBody: true);
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "shape", ct, id); return; }
        await Send.OkAsync(new PartWrittenDto(outcome.Id), ct);
    }
}

/// <summary>DELETE /api/map/{slug}/sketch/shapes/{shapeId} — rub one shape out, and take it out of every
/// group that listed it.</summary>
[Operation(Area.Sketch, "Delete a shape")]
public sealed class SketchShapeDeleteEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PartWrittenDto>
{
    public override void Configure()
    {
        Delete("/map/{slug}/sketch/shapes/{shapeId}");
        Description(b => b.Produces<PartWrittenDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("shapeId")!;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, _) => SketchGeometryEdit.RemoveShape(layoutJson, id), needsBody: false);
        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "shape", ct, id); return; }
        await Send.OkAsync(new PartWrittenDto(outcome.Id), ct);
    }
}

/// <summary>Where one vertex goes.</summary>
/// <param name="X">The point's x, in blocks.</param>
/// <param name="Z">The point's z, in blocks.</param>
public sealed record VertexAt(double X, double Z);

/// <summary>Where a new vertex is added, and where it lands.</summary>
/// <param name="After">The vertex the new one follows. The last vertex's edge closes the ring, so stating it
/// adds a point on the closing edge.</param>
/// <param name="X">The point's x. Absent puts it at the midpoint of that edge — the anchor a hand reaches for
/// when it wants a new corner half way along a wall.</param>
/// <param name="Z">The point's z. Absent puts it at the midpoint of that edge.</param>
public sealed record VertexInsert(int After, double? X, double? Z);

/// <summary>PATCH /api/map/{slug}/sketch/shapes/{shapeId}/vertices/{index} — move one point of one outline.
///
/// <para><b>Every other vertex stays exactly where it was drawn.</b> That is the whole of the call: a board's
/// shapes abut, and an edit that drags a ring's other points opens ground between two that were flush, which
/// is what a whole-ring transform does and what a hand pulling one corner does not.</para>
///
/// <para>Refused where the shape carries a <c>role</c> — a room drawn in from the intent, which says where it
/// stands — where it states no <c>vertices</c> (a rectangle or a circle states its bounds), where the
/// index names no point, and where the move folds the outline across its own far side.</para></summary>
[Operation(Area.Sketch, "Move one point of an outline")]
public sealed class SketchVertexMoveEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<OutlineDto>
{
    public override void Configure()
    {
        Patch("/map/{slug}/sketch/shapes/{shapeId}/vertices/{index}");
        Description(b => b.Accepts<VertexAt>("application/json")
                          .Produces<OutlineDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("shapeId")!;
        var index = Route<int>("index");
        var vertices = 0;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, stated) =>
            {
                if (stated.Deserialize<VertexAt>(SketchLayout.Json) is not { } asked)
                    return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                        "the request's body states no `x` and `z` for the point to move to", Field: "x"));

                var edit = SketchGeometryEdit.MoveVertex(layoutJson, id, index, asked.X, asked.Z);
                vertices = Count(edit, id);
                return edit;
            }, needsBody: true);

        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "shape or prop", ct, id); return; }
        await Send.OkAsync(new OutlineDto(outcome.Id, index, vertices), ct);
    }

    internal static int Count(GeometryEdit edit, string shapeId) =>
        edit.Layout is not { } drawn ? 0
            : SketchLayout.Stated(drawn)?.Layers?.SelectMany(layer => layer.Shapes)
                .FirstOrDefault(shape => shape.Id == shapeId)?.Vertices?.Length
              ?? ((JsonNode.Parse(drawn)?["dressing"]?["props"] as JsonArray ?? []).OfType<JsonObject>()
                  .FirstOrDefault(prop => prop["id"] is JsonValue id && id.TryGetValue<string>(out var named) && named == shapeId)?["points"] as JsonArray)?.Count
              ?? 0;
}

/// <summary>POST /api/map/{slug}/sketch/shapes/{shapeId}/vertices — add one point to one outline, after the
/// vertex <c>after</c> names. Stating no <c>x</c>/<c>z</c> puts it at the midpoint of that edge, which is a
/// new corner half way along a wall with nothing else moved; the answer carries the index it landed at, which
/// is the address the move route then takes.</summary>
[Operation(Area.Sketch, "Add one point to an outline")]
public sealed class SketchVertexAddEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<OutlineDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/shapes/{shapeId}/vertices");
        Description(b => b.Accepts<VertexInsert>("application/json")
                          .Produces<OutlineDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("shapeId")!;
        int index = 0, vertices = 0;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, stated) =>
            {
                if (stated.Deserialize<VertexInsert>(SketchLayout.Json) is not { } asked)
                    return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                        "the request's body states no `after` for the new point",
                        Field: "after"));

                var edit = SketchGeometryEdit.InsertVertex(layoutJson, id, asked.After, asked.X, asked.Z,
                                                           out index);
                vertices = SketchVertexMoveEndpoint.Count(edit, id);
                return edit;
            }, needsBody: true);

        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "shape or prop", ct, id); return; }
        await Send.OkAsync(new OutlineDto(outcome.Id, index, vertices), ct);
    }
}

/// <summary>DELETE /api/map/{slug}/sketch/shapes/{shapeId}/vertices/{index} — take one point out of one
/// outline, leaving every other where it was drawn. Refused where the outline is down to its last three,
/// since two points draw no ground, and where dropping the point folds the ring.</summary>
[Operation(Area.Sketch, "Delete one point of an outline")]
public sealed class SketchVertexDeleteEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<OutlineDto>
{
    public override void Configure()
    {
        Delete("/map/{slug}/sketch/shapes/{shapeId}/vertices/{index}");
        Description(b => b.Produces<OutlineDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("shapeId")!;
        var index = Route<int>("index");
        var vertices = 0;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, _) =>
            {
                var edit = SketchGeometryEdit.RemoveVertex(layoutJson, id, index);
                vertices = SketchVertexMoveEndpoint.Count(edit, id);
                return edit;
            }, needsBody: false);

        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "shape or prop", ct, id); return; }
        await Send.OkAsync(new OutlineDto(outcome.Id, index, vertices), ct);
    }
}

/// <summary>POST /api/map/{slug}/sketch/shapes/{shapeId}/bend — redraw one outline as a coast.
///
/// <para>The compiler emits a staircase of the plan's rectangles, which is the board's shape and not its
/// coast. Redrawing the ring by hand states the coast twice — once in the plan and once in the sketch, free
/// to disagree — so the bend is taken over whatever the compile produced instead.</para>
///
/// <para><b>The outline's own vertices never move</b>, so a corner stays where the plan put it and the neck a
/// spur hangs off keeps its width. Which way the cut points move is <c>side</c>'s: <c>out</c> bloats the
/// outline slightly and is what makes a compiled rectangle read as land, <c>in</c> keeps the plan's footprint
/// where shapes abut on a measured strait, and <c>both</c> wanders across the line the plan drew. Moving one
/// named point instead is the vertex routes' job.</para>
///
/// <para>Refused where the shape carries a <c>role</c> — a room's rectangle is what a stamper seats a
/// building on — where it states no <c>vertices</c> to resample, and where the wander would fold the outline
/// across its own far side. A point with no room on the side asked for stays where it was cut and is counted
/// in <c>held</c>, which rides back as <c>SK21</c>.</para></summary>
[Operation(Area.Sketch, "Redraw an outline as a coast")]
public sealed class SketchShapeBendEndpoint(MapRepository repo, MapArtifactStore artifacts)
    : EndpointWithoutRequest<BentDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/sketch/shapes/{shapeId}/bend");
        Description(b => b.Accepts<ShapeBend>("application/json")
                          .Produces<BentDto>(200, "application/json").Refuses(400, 404, 409));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var id = Route<string>("shapeId")!;
        var held = 0;
        var vertices = 0;
        var outcome = await SketchGeometryWrite.RunAsync(repo, artifacts, HttpContext, ct,
            (layoutJson, stated) =>
            {
                var asked = stated.Deserialize<ShapeBend>(SketchLayout.Json) ?? new ShapeBend(0, 0, 0);
                var edit = asked.ApplyTo(layoutJson, id, out held);
                if (edit.Layout is { } drawn)
                    vertices = SketchLayout.Stated(drawn)?.Layers?.SelectMany(layer => layer.Shapes)
                        .FirstOrDefault(shape => shape.Id == id)?.Vertices?.Length ?? 0;
                return edit;
            }, needsBody: true);

        if (outcome.IsAnswered) return;
        if (outcome.IsMissing) { await Refusals.NotFoundAsync(HttpContext, "shape", ct, id); return; }
        if (held > 0)
            Complaints.Add(HttpContext, [new Finding(SketchRules.BendHeldBack,
                $"shape '{id}' has {held} cut {(held == 1 ? "point" : "points")} with no room on the side the bend "
                + "asks for",
                Severity.Complaint, Subjects: [id])]);
        await Send.OkAsync(new BentDto(outcome.Id, vertices, held), ct);
    }

}
