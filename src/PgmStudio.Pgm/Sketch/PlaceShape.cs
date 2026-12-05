using System.Text.Json.Nodes;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

/// <summary>A place of the map's places taken over as a shape of the layout: the place's own points as the shape's
/// geometry under the place's id, and its heights as the shape's.
/// <para>A place states the course its top block lies in, and a shape states a thickness over its
/// <c>floor</c>, the column spanning <c>[floor, floor + thickness)</c>: so a height is taken over as
/// <c>height + 1 − floor</c>, on a shape stating <c>height_mode: level</c>, whose top is read from its floor and
/// not from the ground under it. An enclosure states no word: its floor is laid by its own stages.</para></summary>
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

        var (shape, refusal) = Of(place, floor ?? 0, radius ?? PlaceAreas.Reach);
        if (refusal is not null) return GeometryEdit.Refused(refusal);

        var layers = SketchLayout.Stack(SketchLayout.Stated(layoutJson ?? "{}"));
        if (layers.Any(layer => layer.Shapes.Any(drawn => drawn.Id == placeId)))
            return GeometryEdit.Refused(new Finding(RequestRules.Taken,
                $"the layout already draws a shape '{placeId}'", Field: "id", Subjects: [placeId]));
        if ((layerId ?? layers.FirstOrDefault()?.Id) is not { } onto || layers.All(layer => layer.Id != onto))
            return GeometryEdit.Refused(new Finding(RequestRules.NoSuchSubject,
                layerId is null ? "the layout has no layer to draw the place on" : $"the layout has no layer '{layerId}'",
                Field: "layer", Subjects: layerId is null ? null : [layerId]));
        return SketchGeometryEdit.AddShape(layoutJson, onto, shape!, groupId);
    }

    /// <summary>The shape <paramref name="place"/> is taken over as, standing on <paramref name="floor"/>: a line
    /// as a <c>polyline</c> of half-width <paramref name="radius"/> with each point's height as its
    /// <c>anchor_heights</c>, a ring as a <c>polygon</c> and a box as a <c>rectangle</c> with the place's
    /// <c>floor</c> as its <c>height</c>. A place stating no height is its outline alone. The kind chooses
    /// the operation: <c>enclose</c> for a room, a hall and a lane, each a polygon whose top is the block over
    /// its <c>floor</c>, and <c>add</c> for a road, a crest, a flat and a place stating none. Refused for a point,
    /// for a painted path, which is never laid, for a stair, which an entry of its enclosure lays, for an
    /// enclosure that is a line or states no <c>floor</c>, and for a height under the floor.</summary>
    public static (JsonObject? Shape, Finding? Refusal) Of(Place place, double floor, double radius)
    {
        Finding Refused(string why, string field) => new(RequestRules.Unreadable, why, Field: field, Subjects: [place.Id]);

        var enclosed = place.Kind is PlaceKinds.Room or PlaceKinds.Hall or PlaceKinds.Lane;
        if (place.Kind is PlaceKinds.Stair)
            return (null, Refused($"the place '{place.Id}' is a stair, and a flight is laid from an entry of the "
                                  + "enclosure it leads into", "kind"));
        if (enclosed && (place.Shape is not (PlaceShapes.Ring or PlaceShapes.Box) || place.Floor is null))
            return (null, Refused($"the place '{place.Id}' is a {place.Kind}, an enclosure, which is taken over from a "
                                  + $"{PlaceShapes.Ring} or a {PlaceShapes.Box} stating its `floor`", "shape"));
        if (place.Kind is PlaceKinds.Path)
            return (null, Refused($"the place '{place.Id}' is a painted path, which is painted onto the ground and "
                                  + "never laid", "kind"));
        if (!double.IsFinite(floor) || floor < 0)
            return (null, Refused($"the `floor` is {floor}, and a shape stands on a floor of 0 or more", "floor"));
        if (!double.IsFinite(radius) || radius <= 0)
            return (null, Refused($"the `radius` is {radius}, and a line is laid more than 0 blocks to each side", "radius"));

        var points = place.Points ?? [];
        var shape = new JsonObject { ["id"] = place.Id, ["operation"] = enclosed ? ShapeOperations.Enclose : ShapeOperations.Add };
        double[]? heights = null;
        switch (place.Shape)
        {
            case PlaceShapes.Line when points.Length >= 2:
                shape["type"] = ShapeKinds.Polyline;
                shape["vertices"] = Vertices(points);
                shape["radius"] = radius;
                if (points.All(point => point.Length >= 3)) heights = [.. points.Select(point => point[2])];
                break;
            case PlaceShapes.Ring when points.Length >= 3:
                shape["type"] = ShapeKinds.Polygon;
                shape["vertices"] = Vertices(points);
                if (place.Floor is { } level) heights = [level];
                break;
            case PlaceShapes.Box when points.Length == 2 && enclosed:
                var (low, high) = ((Math.Min(points[0][0], points[1][0]), Math.Min(points[0][1], points[1][1])),
                                   (Math.Max(points[0][0], points[1][0]), Math.Max(points[0][1], points[1][1])));
                shape["type"] = ShapeKinds.Polygon;
                shape["vertices"] = Vertices([[low.Item1, low.Item2], [high.Item1, low.Item2], [high.Item1, high.Item2], [low.Item1, high.Item2]]);
                heights = [place.Floor!.Value];
                break;
            case PlaceShapes.Box when points.Length == 2:
                shape["type"] = ShapeKinds.Rectangle;
                shape["min_x"] = Math.Min(points[0][0], points[1][0]);
                shape["min_z"] = Math.Min(points[0][1], points[1][1]);
                shape["max_x"] = Math.Max(points[0][0], points[1][0]);
                shape["max_z"] = Math.Max(points[0][1], points[1][1]);
                if (place.Floor is { } stands) heights = [stands];
                break;
            default:
                return (null, Refused($"the place '{place.Id}' is a {place.Shape}, and a shape is taken over from a "
                                      + $"{PlaceShapes.Line}, a {PlaceShapes.Ring} or a {PlaceShapes.Box}", "shape"));
        }
        if (heights is null) return (shape, null);

        if (heights.FirstOrDefault(height => height + 1 - floor < 1, double.NaN) is var under && !double.IsNaN(under))
            return (null, Refused($"the place '{place.Id}' stands at {under}, under the floor {floor} it is taken over on",
                                  "floor"));
        if (!enclosed) shape["height_mode"] = HeightModes.Level;
        shape["floor"] = floor;
        if (place.Shape == PlaceShapes.Line) shape["anchor_heights"] = new JsonArray([.. heights.Select(height => (JsonNode)(height + 1 - floor))]);
        else shape["height"] = heights[0] + 1 - floor;
        return (shape, null);
    }

    private static JsonArray Vertices(double[][] points) =>
        new([.. points.Select(point => (JsonNode)new JsonArray(point[0], point[1]))]);
}
