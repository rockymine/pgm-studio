using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Reading;

/// <summary>A layout with what its intent states drawn in for a reader, and taken out for a store.</summary>
public static class ProjectedLayout
{
    private const string Symmetry = "symmetry";

    private static readonly JsonSerializerOptions Sparse = new(SketchLayout.Json)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The layout with the intent's symmetry stated and its rooms drawn into the first layer.</summary>
    /// <param name="layoutJson">A stored layout, or one drawn in before.</param>
    /// <param name="intent">The game settings.</param>
    /// <param name="shellClearance">The clearance of a wool room on an enclosure's layer.</param>
    public static string Of(string layoutJson, MapIntent intent, Func<WoolIntent, int>? shellClearance = null)
    {
        var stored = Stored(layoutJson);
        JsonNode? node;
        try { node = JsonNode.Parse(stored); }
        catch (JsonException) { return stored; }
        if (node is not JsonObject root) return stored;
        if (intent.Symmetry is { } symmetry) root[Symmetry] = JsonSerializer.SerializeToNode(symmetry, Sparse);
        if (root["layers"] is JsonArray { Count: > 0 } layers && layers[0]?["layout"]?["shapes"] is JsonArray shapes)
            foreach (var shape in RoomsIn(root, layers, intent, shellClearance))
                shapes.Add(JsonSerializer.SerializeToNode(shape, Sparse));
        return root.ToJsonString(SketchLayout.Json);
    }

    private static List<SketchShape> RoomsIn(
        JsonObject root, JsonArray layers, MapIntent intent, Func<WoolIntent, int>? shellClearance)
    {
        var rooms = root["rooms"]?.Deserialize<Dictionary<string, RoomGround>>(Sparse);
        var halls = layers.OfType<JsonObject>()
            .SelectMany(layer => layer["layout"]?["shapes"] as JsonArray ?? [])
            .Where(shape => shape?["operation"].Word() == ShapeOperations.Enclose)
            .Select(shape => shape?["id"].Word()).OfType<string>()
            .Select(Enclosure.PartsLayerOf).ToHashSet(StringComparer.Ordinal);
        return [.. RoomsOf(intent, rooms, shellClearance, halls)];
    }

    /// <summary>The layout without what was drawn in, each room's ground kept under its id.</summary>
    public static string Stored(string layoutJson)
    {
        JsonNode? node;
        try { node = JsonNode.Parse(layoutJson); }
        catch (JsonException) { return layoutJson; }
        if (node is not JsonObject root) return layoutJson;
        var symmetric = root.Remove(Symmetry);
        var stated = new List<SketchShape>();
        foreach (var layer in root["layers"] as JsonArray ?? [])
        {
            if (layer?["layout"]?["shapes"] is not JsonArray shapes) continue;
            for (var at = shapes.Count - 1; at >= 0; at--)
            {
                if (shapes[at] is not JsonObject shape || shape["role"] is not JsonValue) continue;
                if (shape.Deserialize<SketchShape>(SketchLayout.Json) is { } read) stated.Insert(0, read);
                shapes.RemoveAt(at);
            }
        }
        if (stated.Count == 0 && !symmetric) return layoutJson;

        var rooms = root["rooms"] as JsonObject ?? new JsonObject();
        foreach (var shape in stated)
        {
            var ground = Ground(shape);
            if (ground.IsEmpty) rooms.Remove(shape.Id);
            else rooms[shape.Id] = JsonSerializer.SerializeToNode(ground, Sparse);
        }
        if (rooms.Count == 0) root.Remove("rooms");
        else if (rooms.Parent is null) root["rooms"] = rooms;
        return root.ToJsonString(SketchLayout.Json);
    }

    /// <summary>The room shapes an intent draws, each with the ground stated for its id.</summary>
    public static IEnumerable<SketchShape> RoomsOf(
        MapIntent intent, IReadOnlyDictionary<string, RoomGround>? rooms, Func<WoolIntent, int>? shellClearance = null,
        IReadOnlySet<string>? halls = null)
    {
        var expanded = PlayIds.Assign(SymmetryExpander.Expand(intent));
        string TeamColor(string team) => expanded.Teams?.FirstOrDefault(t => t.Id == team)?.Color ?? team;

        foreach (var spawn in expanded.Spawns)
            foreach (var shape in Room(spawn.Id, StructuralRoles.Spawn, TeamColor(spawn.Team), spawn.Protection,
                                       spawn.Raised(), rooms))
                yield return shape;

        foreach (var wool in expanded.Wools ?? [])
            foreach (var shape in Room(wool.Id, StructuralRoles.WoolRoom,
                                       wool.Color.Length > 0 ? wool.Color : TeamColor(wool.Owner),
                                       wool.Protection, wool.Raised(), rooms))
            {
                if (shape.Role == StructuralRoles.WoolRoom && wool.Layer is { } layer && halls?.Contains(layer) == true)
                    shape.Clearance = shellClearance?.Invoke(wool) ?? Enclosure.ShellClearance;
                yield return shape;
            }
    }

    private static IEnumerable<SketchShape> Room(
        string id, string role, string color, List<Geom.Rectangle> protection, RoomHouse? house,
        IReadOnlyDictionary<string, RoomGround>? rooms)
    {
        // A region stated as a union has no one rectangle to draw, and the sketch draws rooms as rectangles.
        if (protection.Count != 1) yield break;
        yield return Shape(id, role, color, protection[0], rooms);
        // Each wing is drawn as the building it is; the first, which holds the room, keeps the bare id.
        var wing = 0;
        foreach (var rect in house?.Rects() ?? [])
            yield return Shape(++wing == 1 ? $"{id}-building" : $"{id}-building-{wing}",
                StructuralRoles.Building, color, rect, rooms);
    }

    private static SketchShape Shape(
        string id, string role, string color, Geom.Rectangle rect, IReadOnlyDictionary<string, RoomGround>? rooms)
    {
        var ground = rooms is not null && rooms.TryGetValue(id, out var stated) ? stated : null;
        return new SketchShape
        {
            Id = id, Type = "rectangle", Operation = "add", Role = role, Color = color,
            MinX = rect.MinX, MinZ = rect.MinZ, MaxX = rect.MaxX, MaxZ = rect.MaxZ,
            Floor = ground?.Floor, Height = ground?.Height, AnchorHeights = ground?.AnchorHeights,
            ReliefScope = ground?.ReliefScope, HeightAuthored = ground?.HeightAuthored, Doors = ground?.Doors,
            Theme = ground?.Theme, Material = ground?.Material,
        };
    }

    private static RoomGround Ground(SketchShape shape) => new()
    {
        Floor = shape.Floor, Height = shape.Height, AnchorHeights = shape.AnchorHeights,
        ReliefScope = shape.ReliefScope, HeightAuthored = shape.HeightAuthored, Doors = shape.Doors,
        Theme = shape.Theme, Material = shape.Material,
    };
}
