using PgmStudio.Build.Reading;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors;

/// <summary>A place drawn as a shape of the layout under its own id: its outline is the shape's, its heights thicknesses over the shape's floor.</summary>
public static class PlaceShape
{
    /// <summary>The layout with the place <paramref name="placeId"/> of <paramref name="places"/> added to the
    /// layer <paramref name="layerId"/> (the first of the stack where none is named) in the group
    /// <paramref name="groupId"/>, as <see cref="SketchGeometryEdit.AddShape"/> adds any shape. Missing where the
    /// places hold no such id. Refused where the places are not approved, the place has no shape
    /// (<see cref="Of"/>), the layout already draws a shape under its id, or the layout has no such layer.</summary>
    public static GeometryEdit TakeOver(string? layoutJson, PlacesDocument? places, string placeId,
                                        string? layerId, string? groupId, double? floor, double? radius)
    {
        if ((places?.Places ?? []).FirstOrDefault(listed => listed?.Id == placeId) is not { } place)
            return GeometryEdit.Missing;
        if (places!.Verdict != PlaceVerdicts.Approved)
            return GeometryEdit.Refused(new Finding(RequestRules.Unreadable,
                $"the map's places are {places.Verdict ?? PlaceVerdicts.Proposed}, and a place is taken over as a shape "
                + $"once they are {PlaceVerdicts.Approved}", Field: "verdict", Subjects: [placeId]));

        var (shape, refusal) = Of(place, floor ?? 0, radius);
        if (refusal is not null) return GeometryEdit.Refused(refusal);

        var layers = LayoutText.Layers(layoutJson);
        if (layers.Any(layer => layer.Shapes.Any(drawn => drawn.Id == placeId)))
            return GeometryEdit.Refused(new Finding(RequestRules.Taken,
                $"the layout already draws a shape '{placeId}'", Field: "id", Subjects: [placeId]));
        if ((layerId ?? layers.FirstOrDefault()?.Id) is not { } onto || layers.All(layer => layer.Id != onto))
            return GeometryEdit.Refused(new Finding(RequestRules.NoSuchSubject,
                layerId is null ? "the layout has no layer to draw the place on" : $"the layout has no layer '{layerId}'",
                Field: "layer", Subjects: layerId is null ? null : [layerId]));
        return SketchGeometryEdit.AddShape(layoutJson, onto, shape!, groupId);
    }

    /// <summary>The shape <paramref name="place"/> is drawn as on <paramref name="floor"/>, a line <paramref name="radius"/> wide to each side where stated.</summary>
    public static (JsonObject? Shape, Finding? Refusal) Of(Place place, double floor, double? radius = null)
    {
        Finding Refused(string why, string field) => new(RequestRules.Unreadable, why, Field: field, Subjects: [place.Id]);

        var enclosed = place.Kind is PlaceKinds.Room or PlaceKinds.Hall or PlaceKinds.Lane;
        if (place.Kind is PlaceKinds.Stair)
            return (null, Refused($"the place '{place.Id}' is a stair, and a flight is laid from an entry of the "
                                  + "enclosure it leads into", "kind"));
        var outline = place.Outline;
        if (enclosed && (outline?.Type is not (OutlineKinds.Polygon or OutlineKinds.Rectangle) || place.Floor is null))
            return (null, Refused($"the place '{place.Id}' is a {place.Kind}, an enclosure, which is taken over from a "
                                  + $"{OutlineKinds.Polygon} or a {OutlineKinds.Rectangle} stating its `floor`", "outline"));
        if (enclosed && outline is { Controls.Count: > 0 })
            return (null, Refused($"the place '{place.Id}' is a {place.Kind} with curved edges, and an enclosure's outline "
                                  + "is straight", "outline.controls"));
        if (place.Kind is PlaceKinds.Path)
            return (null, Refused($"the place '{place.Id}' is a painted path, which is painted onto the ground and "
                                  + "never laid", "kind"));
        if (!double.IsFinite(floor) || floor < 0)
            return (null, Refused($"the `floor` is {floor}, and a shape stands on a floor of 0 or more", "floor"));
        if (radius is { } wide && (!double.IsFinite(wide) || wide <= 0))
            return (null, Refused($"the `radius` is {radius}, and a line is laid more than 0 blocks to each side", "radius"));

        if (outline is null or { Type: OutlineKinds.Point } || OutlineReader.ShapeOf(outline) is not { } drawn)
            return (null, Refused($"the place '{place.Id}' is a {outline?.Type}, and a shape is taken over from an outline "
                                  + $"with an area or a {OutlineKinds.Polyline}", "outline"));

        var shape = new JsonObject { ["id"] = place.Id, ["operation"] = enclosed ? ShapeOperations.Enclose : ShapeOperations.Add };
        if (enclosed)
        {
            shape["type"] = ShapeKinds.Polygon;
            shape["vertices"] = Vertices(drawn.Points);
        }
        else
            foreach (var (field, value) in JsonSerializer.SerializeToNode(outline)!.AsObject())
                if (value is not null) shape[field] = value.DeepClone();
        if (!enclosed && outline.Vertices is { } vertices) shape["vertices"] = Vertices(vertices);
        var line = outline.Type == OutlineKinds.Polyline;
        if (line && radius is { } stated) shape["radius"] = stated;

        double[]? heights = line ? outline.Vertices!.All(point => point.Length >= 3) ? [.. outline.Vertices!.Select(point => point[2])] : null
            : place.Floor is { } level ? [level] : null;
        if (heights is null) return (shape, null);

        if (heights.FirstOrDefault(height => height + 1 - floor < 1, double.NaN) is var under && !double.IsNaN(under))
            return (null, Refused($"the place '{place.Id}' stands at {under}, under the floor {floor} it is taken over on",
                                  "floor"));
        if (!enclosed) shape["height_mode"] = HeightModes.Level;
        shape["floor"] = floor;
        if (line) shape["anchor_heights"] = new JsonArray([.. heights.Select(height => (JsonNode)(height + 1 - floor))]);
        else shape["height"] = heights[0] + 1 - floor;
        return (shape, null);
    }

    private static JsonArray Vertices(IReadOnlyList<double[]> points) =>
        new([.. points.Select(point => (JsonNode)new JsonArray(point[0], point[1]))]);
}
