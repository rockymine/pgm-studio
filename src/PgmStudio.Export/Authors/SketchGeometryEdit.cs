using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;

namespace PgmStudio.Export.Authors;

/// <summary>
/// The edits a layout's geometry takes one layer, one group or one shape at a time — the drawing half of what
/// <c>DressingEdit</c> does for the props.
///
/// <para>Pure, and stated over <see cref="JsonNode"/> rather than over <see cref="SketchLayout"/>, for the
/// reason the theme writers are: a layout read into the model and written back out loses whatever
/// the reader has no field for, and a partial edit is the worst place to lose it — the caller touched one
/// shape and paid for every property the model does not carry. Splicing the tree touches what was addressed
/// and copies the rest through byte for byte.</para>
///
/// <para>Every edit answers <see cref="GeometryEdit.Missing"/> where the id names nothing, which the routes
/// turn into a 404, and a <see cref="Finding"/> where the edit itself is refused. The two are different
/// answers: a stale id is the ordinary case for a client that had the document a moment ago, and a refused
/// edit is one the caller has to change to make.</para>
/// </summary>
public static class SketchGeometryEdit
{
    /// <summary>The two fields a shape patch may not write. <c>role</c> says a shape is a play room drawn in
    /// from the intent, which no patch can make or unmake; <c>height_authored</c> is the mark that says a
    /// floor was corrected by hand, and setting it by hand is claiming a correction that was never
    /// made.</summary>
    public static readonly string[] Structural = ["role", "height_authored"];

    /// <summary>The layer at <paramref name="layerId"/> with <paramref name="stated"/> merged onto it, or a
    /// new layer at the end of the stack where the id names none.
    ///
    /// <para>Stating <c>layout</c> replaces the layer's shapes and groups outright; leaving it out keeps
    /// them, because a layer's shapes have routes of their own and a caller renaming a layer is not asking
    /// to rub its drawing out. <c>id</c> is the address and is taken from the route whatever the body
    /// says.</para></summary>
    public static GeometryEdit PutLayer(string? layoutJson, string layerId, JsonObject stated)
    {
        var root = Root(layoutJson);
        var layers = Layers(root);
        var layer = LayerAt(layers, layerId);
        if (layer is null) layers.Add(layer = new JsonObject { ["id"] = layerId, ["layout"] = Empty() });

        foreach (var (key, value) in stated.ToList())
        {
            if (key is "id") continue;
            layer[key] = value?.DeepClone();
        }
        layer["id"] = layerId;
        layer["layout"] ??= Empty();
        return new(root.ToJsonString(), layerId);
    }

    /// <summary>The layout without that layer.</summary>
    public static GeometryEdit RemoveLayer(string? layoutJson, string layerId)
    {
        var root = Root(layoutJson);
        var layers = Layers(root);
        var at = IndexOfLayer(layers, layerId);
        if (at < 0) return GeometryEdit.Missing;

        layers.RemoveAt(at);
        return new(root.ToJsonString(), layerId);
    }

    /// <summary>One group of one layer, stated whole: its name, whether it is fanned onto the symmetry orbit,
    /// and the shapes it lists. Creates it where the layer carries none under that id.</summary>
    public static GeometryEdit PutGroup(string? layoutJson, string layerId, string groupId, JsonObject stated)
    {
        var root = Root(layoutJson);
        var layers = Layers(root);
        if (LayerAt(layers, layerId) is not { } layer) return GeometryEdit.Missing;

        var groups = Groups(layer);
        var group = GroupAt(groups, groupId);
        if (group is null) groups.Add(group = new JsonObject { ["id"] = groupId });

        foreach (var (key, value) in stated.ToList())
        {
            if (key is "id") continue;
            group[key] = value?.DeepClone();
        }
        group["id"] = groupId;
        group["shapeIds"] ??= new JsonArray();
        return new(root.ToJsonString(), groupId);
    }

    /// <summary>The layer without that group. Its shapes stay on the layer and are drawn where they were
    /// drawn; what goes with the group is the orbit fan.</summary>
    public static GeometryEdit RemoveGroup(string? layoutJson, string layerId, string groupId)
    {
        var root = Root(layoutJson);
        var layers = Layers(root);
        if (LayerAt(layers, layerId) is not { } layer) return GeometryEdit.Missing;

        var groups = Groups(layer);
        var at = IndexOf(groups, groupId);
        if (at < 0) return GeometryEdit.Missing;

        groups.RemoveAt(at);
        return new(root.ToJsonString(), groupId);
    }

    /// <summary>One shape drawn on a layer, listed in the group <paramref name="groupId"/> names.
    ///
    /// <para>The group is where the shape's ground is decided: the orbit fan is read off each mirroring
    /// group's list, so a shape in no group is built once, where it was drawn. A layer that carries groups therefore takes no shape that names none, and a name the layer
    /// does not carry yet opens a group — the id is the caller's own vocabulary, and the alternative is a
    /// mandatory write before every first shape.</para>
    ///
    /// <para>The shape keeps the id it states where that id is free across the whole document, and is minted
    /// <c>{type}-{n}</c> otherwise: ids are the address every other route uses, and two shapes answering to
    /// one leave a patch with no single subject.</para></summary>
    public static GeometryEdit AddShape(string? layoutJson, string layerId, JsonObject shape, string? groupId)
    {
        // A room is drawn in from the intent, so a shape the sketch adds is never one.
        if (shape.ContainsKey("role"))
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the shape added to layer '{layerId}' states `role`, and a room is placed in the game settings",
                Field: "role"));

        var root = Root(layoutJson);
        var layers = Layers(root);
        if (LayerAt(layers, layerId) is not { } layer) return GeometryEdit.Missing;

        var groups = Groups(layer);
        if (groupId is not { Length: > 0 })
        {
            if (groups.Count > 0)
                return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                    $"the shape added to layer '{layerId}' names no `group`, and the layer has {groups.Count} "
                    + $"group{(groups.Count == 1 ? "" : "s")}",
                    Field: "group"));
        }

        var id = FreeId(layers, shape);
        shape = shape.DeepClone().AsObject();
        shape["id"] = id;
        Shapes(layer).Add(shape);

        if (groupId is { Length: > 0 })
        {
            var group = GroupAt(groups, groupId);
            if (group is null) groups.Add(group = new JsonObject { ["id"] = groupId, ["mirrors"] = true });
            if (group["shapeIds"] is not JsonArray listed) group["shapeIds"] = listed = [];
            listed.Add(id);
        }
        return new(root.ToJsonString(), id);
    }

    /// <summary>The shape at <paramref name="shapeId"/> with <paramref name="stated"/> merged onto it —
    /// a stated field replaces what the shape carried and a stated null takes the field off, so the one call
    /// both writes and clears. The two <see cref="Structural"/> fields are refused, and <c>id</c> is the
    /// address and is kept whatever the body says.</summary>
    public static GeometryEdit PatchShape(string? layoutJson, string shapeId, JsonObject stated)
    {
        if (Structural.Where(stated.ContainsKey).ToList() is { Count: > 0 } refused)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the patch of shape '{shapeId}' states "
                + (refused.Count == 1
                    ? $"`{refused[0]}`"
                    : string.Join(", ", refused.Take(refused.Count - 1).Select(field => $"`{field}`"))
                      + $" and `{refused[^1]}`")
                + ", which a patch may not write",
                Field: refused[0], Subjects: [shapeId]));

        var root = Root(layoutJson);
        var layers = Layers(root);
        if (ShapeAt(layers, shapeId) is not { } shape) return GeometryEdit.Missing;

        foreach (var (key, value) in stated.ToList())
        {
            if (key is "id") continue;
            if (value is null) shape.Remove(key);
            else shape[key] = value.DeepClone();
        }
        shape["id"] = shapeId;
        return new(root.ToJsonString(), shapeId);
    }

    /// <summary>An outline redrawn as a coast, or a line redrawn with bends between its two ends.</summary>
    public static GeometryEdit Bend(string? layoutJson, string id, ShapeBend bend, out int held)
    {
        held = 0;
        var root = Root(layoutJson);
        if (PointsAt(root, id, out var outline) is { } refused) return refused;
        return outline.Closed ? BendRing(root, id, outline, bend, out held) : BendLine(root, id, outline, bend);
    }

    private static GeometryEdit BendLine(JsonObject root, string id, EditedOutline outline, ShapeBend bend)
    {
        GeometryEdit Refused(string message, string field) =>
            GeometryEdit.Refused(new Finding(RequestRules.Unreadable, message, Field: field, Subjects: [id]));

        var ofARing = new (string Field, bool Stated)[]
        {
            ("side", bend.Side is not null), ("edges", bend.Edges is not null), ("tension", bend.Tension is not null), ("fan", bend.Fan is not null),
        }.Where(field => field.Stated).Select(field => field.Field).FirstOrDefault();
        if (ofARing is not null) return Refused($"the bend of the line '{id}' states `{ofARing}`, which only a closed outline has", ofARing);
        if (bend.Wander > WanderingLine.MaxWander)
            return Refused($"the bend of the line '{id}' has a `wander` of {bend.Wander} blocks, more than {WanderingLine.MaxWander}", "wander");
        if (bend.Step is < WanderingLine.MinLength or > WanderingLine.MaxLength)
            return Refused($"the bend of the line '{id}' has a `step` of {bend.Step} blocks, not between {WanderingLine.MinLength} and {WanderingLine.MaxLength}", "step");

        if (outline.Points.Any(point => point is JsonArray { Count: > 2 } stated && Floor(point) is null))
            return Refused($"the line '{id}' has a point whose third entry is no number", "floor");

        var before = Ring(outline.Points);
        var stated = outline.Points.Select((point, at) => Floor(point) is { } floor ? [.. before[at], floor] : before[at]).ToList();
        var drawn = WanderingLine.Of(stated, bend.Wander, (int)Math.Round(bend.Step), bend.Seed);
        outline.Points.Clear();
        foreach (var point in drawn) outline.Points.Add(Point([Math.Round(point[0], LineDigits), Math.Round(point[1], LineDigits), .. point[2..]]));
        Reheight(outline.Owner, before, Ring(outline.Points));
        return new(root.ToJsonString(), id);
    }

    private static GeometryEdit BendRing(JsonObject root, string id, EditedOutline outline, ShapeBend bend, out int held)
    {
        held = 0;
        var ring = Ring(outline.Points);
        if (bend.Edges?.Where(edge => edge < 0 || edge >= ring.Count).Select(edge => (int?)edge).FirstOrDefault()
            is { } outside)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the bend of {outline.Noun} '{id}' names edge {outside}, not between 0 and {ring.Count - 1}",
                Field: "edges", Subjects: [id]));
        var named = bend.Edges?.ToHashSet();
        Func<double, double, (double X, double Z)>? sampleAt = null;
        var fold = LayoutText.Symmetry(root);
        if (bend.Fan != false && fold.SelfImage(ring) is { } images)
        {
            sampleAt = fold.Canonical;
            foreach (var lands in images)
                foreach (var edge in bend.Edges ?? []) named!.Add(Fold.ImageEdge(lands, edge));
        }
        if (RingBend.Draw(ring, bend.Wander, bend.Step, bend.Seed, bend.Tension ?? ShapeBend.DefaultTension,
                side: bend.Side ?? BendSide.Out, edges: named, sampleAt: sampleAt) is not { } coast)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the bend of {outline.Noun} '{id}' with a `wander` of {bend.Wander} blocks and a `step` of {bend.Step} blocks "
                + "folds its outline across itself",
                Field: "wander", Subjects: [id]));

        held = coast.Held;
        Reheight(outline.Owner, ring, coast.Ring);
        outline.Points.Clear();
        foreach (var point in coast.Ring) outline.Points.Add(Point(point[0], point[1]));
        outline.Owner["controls"] = new JsonObject(coast.Controls.Select(handle =>
            KeyValuePair.Create(handle.Key.ToString(CultureInfo.InvariantCulture), (JsonNode?)new JsonObject
            {
                ["in"] = new JsonArray(JsonValue.Create(handle.Value.In[0]), JsonValue.Create(handle.Value.In[1])),
                ["out"] = new JsonArray(JsonValue.Create(handle.Value.Out[0]), JsonValue.Create(handle.Value.Out[1])),
            })));
        return new(root.ToJsonString(), id);
    }

    /// <summary>The outline at <paramref name="shapeId"/> with points pulled across its edges
    /// (<see cref="RingPull"/>): each edge named by its index on the outline as it stands, each point a fraction
    /// of the way along its edge — above 0 and below 1 — moved its number of blocks into the ring, or out of it
    /// where the number is negative. An outline the board's symmetry carries onto itself takes every pull at each
    /// image of its edge too, a fraction along a reflected edge counted from its other end, unless
    /// <paramref name="fan"/> is false. Refused, as a point edit is, on a shape with no outline of its own, at an
    /// edge the outline does not have, and where the pulled outline would fold across itself.</summary>
    public static GeometryEdit PullShape(
        string? layoutJson, string shapeId, IReadOnlyDictionary<int, IReadOnlyList<RingPull.Pull>> pulls, bool fan = true)
    {
        var root = Root(layoutJson);
        if (PointsAt(root, shapeId, out var outline) is { } refused) return refused;
        var (shape, vertices) = (outline.Owner, outline.Points);
        if (!outline.Closed)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the edit of the line '{shapeId}' states `pulls`, which only a closed outline has", Field: "pulls", Subjects: [shapeId]));
        foreach (var (edge, along) in pulls)
        {
            if (Range(shapeId, edge, vertices.Count) is { } outOfRange) return outOfRange;
            foreach (var pull in along)
                if (pull.At is not (> 0 and < 1) || !double.IsFinite(pull.In))
                    return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                        $"edge {edge} of {outline.Noun} '{shapeId}' has a pull at "
                        + $"{pull.At.ToString(CultureInfo.InvariantCulture)} by "
                        + $"{pull.In.ToString(CultureInfo.InvariantCulture)}, not a position between 0 and 1 "
                        + "moved by a number of blocks",
                        Field: "pulls", Subjects: [shapeId]));
        }

        var ring = Ring(vertices);
        var placed = pulls.ToDictionary(edge => edge.Key, edge => edge.Value.ToList());
        var fold = LayoutText.Symmetry(root);
        if (fan && fold.SelfImage(ring) is { } images)
            foreach (var lands in images)
                foreach (var (edge, along) in pulls)
                {
                    var image = Fold.ImageEdge(lands, edge);
                    var reversed = lands[(edge + 1) % ring.Count] != (lands[edge] + 1) % ring.Count;
                    if (!placed.TryGetValue(image, out var there)) placed[image] = there = [];
                    foreach (var pull in along)
                    {
                        var landed = reversed ? pull with { At = 1 - pull.At } : pull;
                        if (!there.Any(other => Math.Abs(other.At - landed.At) < 1e-9 && Math.Abs(other.In - landed.In) < 1e-9))
                            there.Add(landed);
                    }
                }

        if (RingPull.Draw(ring, placed.ToDictionary(edge => edge.Key, edge => (IReadOnlyList<RingPull.Pull>)edge.Value))
            is not { } drawn)
            return Folded(shapeId, "points are pulled");

        // Each vertex keeps its handles at its new index, less those of a vertex whose edge took a point.
        var moved = new Dictionary<int, int>();
        var landedAt = 0;
        for (var vertex = 0; vertex < ring.Count; vertex++)
        {
            moved[vertex] = landedAt;
            landedAt += 1 + (placed.TryGetValue(vertex, out var inserted) ? inserted.Count : 0);
        }
        var stale = placed.Where(edge => edge.Value.Count > 0)
            .SelectMany(edge => (int[])[edge.Key, (edge.Key + 1) % ring.Count]).ToHashSet();
        vertices.Clear();
        foreach (var point in drawn) vertices.Add(Point(point[0], point[1]));
        Reheight(shape, ring, drawn);
        if (shape["controls"] is JsonObject controls)
        {
            var kept = new JsonObject();
            foreach (var (key, value) in controls.ToList())
                if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var vertex)
                    && moved.TryGetValue(vertex, out var to) && !stale.Contains(vertex))
                    kept[to.ToString(CultureInfo.InvariantCulture)] = value?.DeepClone();
            if (kept.Count == 0) shape.Remove("controls");
            else shape["controls"] = kept;
        }
        return new(root.ToJsonString(), shapeId);
    }

    /// <summary>The outline or line of <paramref name="shapeId"/> with the point at <paramref name="index"/> moved to <c>(x, z)</c>.</summary>
    public static GeometryEdit MoveVertex(string? layoutJson, string shapeId, int index, double x, double z)
    {
        var root = Root(layoutJson);
        if (PointsAt(root, shapeId, out var outline) is { } refused) return refused;
        if (Range(shapeId, index, outline.Points.Count) is { } outOfRange) return outOfRange;

        var ring = Ring(outline.Points);
        ring[index] = [x, z];
        if (outline.Closed && Polygon.SelfIntersects(ring)) return Folded(shapeId, "a point is moved");

        var moved = Point(x, z).AsArray();
        foreach (var kept in (outline.Points[index] as JsonArray ?? []).Skip(2)) moved.Add(kept?.DeepClone());
        outline.Points[index] = moved;
        Recontrol(outline.Owner, index, outline.Points.Count, shift: null);
        return new(root.ToJsonString(), shapeId);
    }

    /// <summary>The outline at <paramref name="shapeId"/> with one point added after <paramref name="after"/>,
    /// at <c>(x, z)</c> where the caller states a point and at the midpoint of that edge where it does not —
    /// the anchor a hand reaches for when it wants a new corner half way along a wall. A route has no edge
    /// after its last point. The new point's index rides back in <paramref name="index"/>.</summary>
    public static GeometryEdit InsertVertex(
        string? layoutJson, string shapeId, int after, double? x, double? z, out int index)
    {
        index = -1;
        var root = Root(layoutJson);
        if (PointsAt(root, shapeId, out var outline) is { } refused) return refused;
        var vertices = outline.Points;
        if (Range(shapeId, after, outline.Closed ? vertices.Count : vertices.Count - 1) is { } outOfRange) return outOfRange;

        var ring = Ring(vertices);
        var next = ring[(after + 1) % ring.Count];
        var at = index = after + 1;
        double px = x ?? (ring[after][0] + next[0]) / 2, pz = z ?? (ring[after][1] + next[1]) / 2;

        var before = Ring(vertices);
        ring.Insert(at, [px, pz]);
        if (outline.Closed && Polygon.SelfIntersects(ring)) return Folded(shapeId, "a point is added");

        vertices.Insert(at, Point(px, pz));
        Reheight(outline.Owner, before, ring);
        Recontrol(outline.Owner, at, vertices.Count, shift: from => from >= at ? from + 1 : from);
        return new(root.ToJsonString(), shapeId);
    }

    /// <summary>The outline at <paramref name="shapeId"/> without the point at <paramref name="index"/>.
    /// Refused where a ring is down to its last three, since two points draw no ground, and where a route is
    /// down to its last two, since one point goes nowhere.</summary>
    public static GeometryEdit RemoveVertex(string? layoutJson, string shapeId, int index)
    {
        var root = Root(layoutJson);
        if (PointsAt(root, shapeId, out var outline) is { } refused) return refused;
        var vertices = outline.Points;
        if (Range(shapeId, index, vertices.Count) is { } outOfRange) return outOfRange;

        if (vertices.Count <= outline.Least)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"{outline.Noun} '{shapeId}' has {vertices.Count} points, and taking one away leaves fewer than "
                + outline.Least.ToString(CultureInfo.InvariantCulture),
                Field: "index", Subjects: [shapeId]));

        var before = Ring(vertices);
        var ring = Ring(vertices);
        ring.RemoveAt(index);
        if (outline.Closed && Polygon.SelfIntersects(ring)) return Folded(shapeId, "a point is removed");

        vertices.RemoveAt(index);
        Reheight(outline.Owner, before, ring);
        Recontrol(outline.Owner, index % vertices.Count, vertices.Count, shift: from =>
            from == index ? null : from > index ? from - 1 : from);
        return new(root.ToJsonString(), shapeId);
    }

    private static GeometryEdit? PointsAt(JsonObject root, string id, out EditedOutline outline)
    {
        outline = default;
        var layers = Layers(root);
        if (ShapeAt(layers, id) is not null)
        {
            if (Outline(layers, id, out var shape, out var vertices) is { } refused) return refused;
            outline = new(shape, vertices, Closed: !IsLine(shape), "shape");
            return null;
        }

        var prop = (root["dressing"]?["props"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(placed => placed["id"].Word() == id);
        if (prop is null && RuleOutline(root, id) is { } ruled)
            return Pointed(ruled) is { } drawn
                ? Pointed(id, "paint rule", ruled, drawn, ruled["type"].Word() != OutlineKinds.Polyline, "outline.vertices", out outline)
                : GeometryEdit.Missing;
        if (prop is null) return MaskAt(root, id, out outline);

        var kind = prop["kind"].Word();
        if (kind is not (PieceKinds.Fluid or PieceKinds.Flora))
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"prop '{id}' is a {kind ?? "prop"}, which has no outline to edit",
                Field: "kind", Subjects: [id]));

        var closed = LiesInOutline(prop);
        var (owner, member, path) = closed ? (prop["outline"] as JsonObject, "vertices", "outline.vertices") : (prop, "points", "points");
        return Pointed(id, "prop", owner, owner?[member] as JsonArray, closed, path, out outline);
    }

    private static GeometryEdit? MaskAt(JsonObject root, string id, out EditedOutline outline)
    {
        outline = default;
        if (MaskAreas(root, id) is not { } areas) return GeometryEdit.Missing;
        return areas is [{ } area] && Pointed(area) is { } points
            ? Pointed(id, "modifier", area, points, area["type"].Word() != OutlineKinds.Polyline, "mask.areas[0].vertices", out outline)
            : GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the mask of modifier '{id}' is not one line or one polygon",
                Field: "mask.areas", Subjects: [id]));
    }

    private static List<JsonObject?>? MaskAreas(JsonNode? root, string id) =>
        (root?["modifiers"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(modifier => modifier["id"].Word() == id) is { } found
            ? [.. (found["mask"]?["areas"] as JsonArray ?? []).Select(area => area as JsonObject)] : null;

    private static GeometryEdit? Pointed(string id, string noun, JsonObject? owner, JsonArray? points, bool closed, string path, out EditedOutline outline)
    {
        outline = default;
        var least = closed ? 3 : 2;
        if (owner is null || points is null || points.Count < least)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"{noun} '{id}' states fewer than {least} points in `{path}`",
                Field: path, Subjects: [id]));
        outline = new(owner, points, closed, noun);
        return null;
    }

    /// <summary>The layout's list whose entry an edit of the points at <paramref name="id"/> reaches, or null.</summary>
    internal static string? ListOf(JsonObject root, string id) =>
        ShapeAt(Layers(root), id) is not null ? "layers"
        : Holds(root["dressing"]?["props"], id) ? "dressing"
        : Holds(root["paint"], id) ? "paint"
        : Holds(root["modifiers"], id) ? "modifiers" : null;

    private static bool Holds(JsonNode? list, string id) => (list as JsonArray ?? []).Any(entry => entry is JsonObject held && held["id"].Word() == id);

    private static JsonObject? RuleOutline(JsonNode? root, string id) =>
        (root?["paint"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(rule => rule["id"].Word() == id)?["outline"] as JsonObject;

    private static JsonArray? Pointed(JsonObject outline) =>
        outline["type"].Word() is OutlineKinds.Polygon or OutlineKinds.Polyline ? outline["vertices"] as JsonArray : null;

    /// <summary>Whether a placement lies in an <c>outline</c>: a ground cover, a pool or a basin.</summary>
    public static bool LiesInOutline(JsonObject prop) => prop["kind"].Word() == PieceKinds.Flora
        || prop["kind"].Word() == PieceKinds.Fluid && Enum.TryParse<FluidShape>(prop["shape"].Word(), ignoreCase: true, out var form)
           && form is FluidShape.Pool or FluidShape.Basin;

    /// <summary>The points of the placement, paint rule or modifier at <paramref name="id"/>, or null.</summary>
    public static JsonArray? PropPoints(string layoutJson, string id)
    {
        var root = JsonNode.Parse(layoutJson);
        return (root?["dressing"]?["props"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(prop => prop["id"].Word() == id) is { } prop
            ? (LiesInOutline(prop) ? prop["outline"]?["vertices"] : prop["points"]) as JsonArray
            : RuleOutline(root, id) is { } ruled ? Pointed(ruled)
            : MaskAreas(root, id) is [{ } area] ? Pointed(area) : null;
    }

    private readonly record struct EditedOutline(JsonObject Owner, JsonArray Points, bool Closed, string Noun)
    {
        public int Least => Closed ? 3 : 2;
    }

    private static GeometryEdit? Outline(
        JsonArray layers, string shapeId, out JsonObject shape, out JsonArray vertices)
    {
        shape = null!;
        vertices = null!;
        if (ShapeAt(layers, shapeId) is not { } found) return GeometryEdit.Missing;
        shape = found;

        if (found["role"].Word() is { Length: > 0 } role)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"shape '{shapeId}' has the `role` '{role}', which no edit of its outline takes",
                Field: "role", Subjects: [shapeId]));

        var least = IsLine(found) ? 2 : 3;
        if (found["vertices"] is not JsonArray stated || stated.Count < least)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"shape '{shapeId}' states fewer than {least} points in `vertices`",
                Field: "vertices", Subjects: [shapeId]));

        vertices = stated;
        return null;
    }

    private static bool IsLine(JsonObject shape) => shape["type"].Word() == ShapeKinds.Polyline;

    private static GeometryEdit? Range(string shapeId, int index, int count) =>
        index >= 0 && index < count ? null
            : GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the edit of shape '{shapeId}' names index {index}, not between 0 and {count - 1}",
                Field: "index", Subjects: [shapeId]));

    private static GeometryEdit Folded(string shapeId, string cause) =>
        GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
            $"the outline of shape '{shapeId}' folds across itself after {cause}",
            Field: "index", Subjects: [shapeId]));

    private static List<double[]> Ring(JsonArray vertices) =>
        [.. vertices.Select(point => new[] { Number(point?[0]), Number(point?[1]) })];

    private static JsonNode Point(params double[] numbers) => new JsonArray([.. numbers.Select(number => (JsonNode)JsonValue.Create(number))]);

    private static double? Floor(JsonNode? point) =>
        point is JsonArray { Count: > 2 } stated && stated[2] is JsonValue value && value.TryGetValue<double>(out var floor) ? floor : null;

    private const int ExactDigits = 9;
    private const int LineDigits = 2;

    /// <summary>
    /// The shape's stated heights carried from the outline <paramref name="before"/> an edit onto the one
    /// <paramref name="after"/> it: a point that was a vertex keeps its height, and a point the edit added takes
    /// the height the old outline has where it stands, along its nearest edge. So an added point leaves the
    /// surface where it was, and a removed point takes its own height with it. Heights that did not line up with
    /// the outline are left as they stand, for <c>SK22</c> to name.
    /// </summary>
    private static void Reheight(JsonObject shape, IReadOnlyList<double[]> before, IReadOnlyList<double[]> after)
    {
        if (shape["anchor_heights"] is not JsonArray stated || stated.Count != before.Count) return;
        var heights = stated.Select(Number).ToArray();
        var closed = !IsLine(shape);
        var corners = before.Zip(heights, (point, height) => new[] { point[0], point[1], height }).ToList();
        var outline = Shape.Line(closed ? [.. corners, corners[0]] : corners, 0);
        var unclaimed = Enumerable.Range(0, before.Count).ToList();
        var carried = new JsonArray();
        foreach (var point in after)
        {
            var same = unclaimed.FindIndex(at => before[at][0] == point[0] && before[at][1] == point[1]);
            double height;
            if (same >= 0)
            {
                height = heights[unclaimed[same]];
                unclaimed.RemoveAt(same);
            }
            else height = Math.Max(1, Math.Round(Math.Round(outline.HeightAt(point[0], point[1])!.Value, ExactDigits),
                MidpointRounding.AwayFromZero));
            carried.Add(JsonValue.Create(height));
        }
        shape["anchor_heights"] = carried;
    }

    /// <summary>The shape's handle map re-keyed by <paramref name="shift"/> — an index it answers null for
    /// loses its handles — and then cleared at <paramref name="touched"/> and that index's two neighbours in
    /// a ring of <paramref name="count"/>. A handle is an absolute point fitted to a vertex and its two
    /// edges, so a vertex that has moved, arrived or gone leaves all three of them stale.</summary>
    private static void Recontrol(JsonObject shape, int touched, int count, Func<int, int?>? shift)
    {
        if (shape["controls"] is not JsonObject controls || count < 1) return;

        var next = new JsonObject();
        foreach (var (key, value) in controls.ToList())
        {
            if (!int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var at)) continue;
            if ((shift is null ? at : shift(at)) is { } to)
                next[to.ToString(CultureInfo.InvariantCulture)] = value?.DeepClone();
        }
        foreach (var stale in new[] { (touched - 1 + count) % count, touched % count, (touched + 1) % count })
            next.Remove(stale.ToString(CultureInfo.InvariantCulture));

        if (next.Count == 0) shape.Remove("controls");
        else shape["controls"] = next;
    }

    private static double Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<double>(out var at) ? at : 0;

    /// <summary>The layout without that shape, and without it in any group that listed it — a list naming a
    /// shape the layout does not carry is what <c>SK3</c> reports, and rubbing a shape out is no reason to
    /// leave one behind.</summary>
    public static GeometryEdit RemoveShape(string? layoutJson, string shapeId)
    {
        var root = Root(layoutJson);
        var layers = Layers(root);
        var found = false;

        foreach (var layer in layers.OfType<JsonObject>())
        {
            var shapes = Shapes(layer);
            var at = IndexOf(shapes, shapeId);
            if (at >= 0) { shapes.RemoveAt(at); found = true; }

            foreach (var group in Groups(layer).OfType<JsonObject>())
                if (group["shapeIds"] is JsonArray listed)
                    for (var i = listed.Count - 1; i >= 0; i--)
                        if (listed[i].Word() == shapeId) listed.RemoveAt(i);
        }
        return found ? new(root.ToJsonString(), shapeId) : GeometryEdit.Missing;
    }

    // ── reading the tree ───────────────────────────────────────────────────────────

    /// <summary>The stored layout as a tree, empty where none is stored.</summary>
    public static JsonObject Root(string? layoutJson) =>
        string.IsNullOrWhiteSpace(layoutJson) ? [] : JsonNode.Parse(layoutJson) as JsonObject ?? [];

    /// <summary>The outline of the shape at <paramref name="shapeId"/> as it stands, or null where the layout
    /// carries no such polygon.</summary>
    public static List<double[]>? RingOf(string? layoutJson, string shapeId) =>
        ShapeAt(Layers(Root(layoutJson)), shapeId)?["vertices"] is JsonArray stated && stated.Count >= 3
            ? [.. stated.Select(point => new[] { Number(point?[0]), Number(point?[1]) })]
            : null;

    private static JsonArray Layers(JsonObject root)
    {
        if (root["layers"] is not JsonArray layers) root["layers"] = layers = [];
        return layers;
    }

    private static JsonObject Empty() => new() { ["shapes"] = new JsonArray(), ["groups"] = new JsonArray() };

    private static JsonArray Shapes(JsonObject layer)
    {
        if (layer["layout"] is not JsonObject layout) layer["layout"] = layout = Empty();
        if (layout["shapes"] is not JsonArray shapes) layout["shapes"] = shapes = [];
        return shapes;
    }

    private static JsonArray Groups(JsonObject layer)
    {
        if (layer["layout"] is not JsonObject layout) layer["layout"] = layout = Empty();
        if (layout["groups"] is not JsonArray groups) layout["groups"] = groups = [];
        return groups;
    }

    private static bool Is(JsonNode? node, string key, string id) =>
        node is JsonObject entry && entry[key].Word() == id;

    private static int IndexOfLayer(JsonArray layers, string id)
    {
        for (var i = 0; i < layers.Count; i++)
            if (Is(layers[i], "id", id) || ((layers[i] as JsonObject)?["id"].Word() is null && $"layer{i}" == id))
                return i;
        return -1;
    }

    private static JsonObject? LayerAt(JsonArray layers, string id) =>
        IndexOfLayer(layers, id) is var at && at >= 0 ? layers[at] as JsonObject : null;

    private static int IndexOf(JsonArray listed, string id)
    {
        for (var i = 0; i < listed.Count; i++) if (Is(listed[i], "id", id)) return i;
        return -1;
    }

    private static JsonObject? GroupAt(JsonArray groups, string id) =>
        IndexOf(groups, id) is var at && at >= 0 ? groups[at] as JsonObject : null;

    private static JsonObject? ShapeAt(JsonArray layers, string id)
    {
        foreach (var layer in layers.OfType<JsonObject>())
        {
            var shapes = Shapes(layer);
            if (IndexOf(shapes, id) is var at && at >= 0) return shapes[at] as JsonObject;
        }
        return null;
    }

    /// <summary>The id the shape keeps, or the lowest free <c>{type}-{n}</c> where the one it states is
    /// taken or absent. Named for the type so a document read by hand says what each id draws.</summary>
    private static string FreeId(JsonArray layers, JsonObject shape)
    {
        var taken = layers.OfType<JsonObject>()
                          .SelectMany(layer => Shapes(layer).OfType<JsonObject>())
                          .Select(drawn => drawn["id"].Word())
                          .OfType<string>()
                          .ToHashSet(StringComparer.Ordinal);

        if (shape["id"].Word() is { Length: > 0 } stated && !taken.Contains(stated)) return stated;

        var type = shape["type"].Word() is { Length: > 0 } named ? named : "shape";
        var next = 1;
        while (taken.Contains($"{type}-{next}")) next++;
        return $"{type}-{next}";
    }
}

/// <summary>The outcome of one geometry edit: the layout it produced, the id of the part that was edited, and
/// the finding that refused it. <see cref="Layout"/> is null exactly when nothing was edited — with a
/// <see cref="Refusal"/> where the caller has something to fix, and without one where the id named
/// nothing.</summary>
public readonly record struct GeometryEdit(string? Layout, string Id, Finding? Refusal = null)
{
    /// <summary>The id named no layer, group or shape.</summary>
    public static GeometryEdit Missing => new(null, "");

    /// <summary>The edit was refused, and the finding says what to change.</summary>
    public static GeometryEdit Refused(Finding finding) => new(null, "", finding);

    /// <summary>Whether the id named nothing, as against having been refused.</summary>
    public bool IsMissing => Layout is null && Refusal is null;
}
